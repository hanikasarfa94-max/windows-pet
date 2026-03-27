using WindowsPet.Domain.Models;
using static WindowsPet.Engine.SoulModel.SoulModelConfig;

namespace WindowsPet.Engine.SoulModel;

/// <summary>
/// Dialogue generation through the soul's neural network.
///
/// The same model that decides body behavior also generates speech.
/// Dialogue is not a separate chatbot — it IS the soul speaking.
///
/// The soul's current state (trust, comfort, mood, etc.) flows
/// into the transformer and shapes what the creature says.
/// A scared creature speaks differently from a comfortable one.
/// A creature that has been taught Plato will reference Plato.
///
/// Generation is autoregressive: byte by byte (UTF-8),
/// each influenced by everything that came before.
/// Temperature controls creativity vs consistency.
/// </summary>
public class SoulDialogue
{
    private readonly SoulNetwork _model;
    private readonly SoulTokenizer _tokenizer;
    private readonly Random _rng;

    /// <summary>Default temperature for generation (lower = more predictable).</summary>
    public double Temperature { get; set; } = 0.7;

    /// <summary>Maximum tokens to generate per reply.</summary>
    public int MaxReplyLength { get; set; } = 120;

    public SoulDialogue(SoulNetwork model, SoulTokenizer tokenizer, Random? rng = null)
    {
        _model = model;
        _tokenizer = tokenizer;
        _rng = rng ?? new Random();
    }

    /// <summary>
    /// Generate a dialogue reply given user input and soul state.
    /// Returns empty string on failure (never throws).
    /// </summary>
    public string GenerateReply(string? userInput, double[]? soulStateVec)
    {
        try
        {
            if (soulStateVec == null || soulStateVec.Length < StateDim)
                soulStateVec = new double[StateDim];

            var prefix = _tokenizer.PrepareInferencePrefix(userInput ?? "");

            if (prefix.Length == 0)
                return string.Empty;

            _model.ResetCache();

            Tensor hidden = null!;
            for (int pos = 0; pos < prefix.Length; pos++)
            {
                hidden = _model.ForwardToken(prefix[pos], pos, soulStateVec, useCache: true);
            }

            if (hidden == null)
                return string.Empty;

            var generatedTokens = new List<int>();

            for (int step = 0; step < MaxReplyLength; step++)
            {
                var logits = _model.GetDialogueLogits(hidden);

                // Check for NaN in logits — abort if model is broken
                if (ContainsNaN(logits.Data))
                {
                    System.Diagnostics.Debug.WriteLine("[Soul] NaN detected in dialogue logits, aborting generation");
                    break;
                }

                if (Temperature > 0 && Temperature != 1.0)
                {
                    for (int i = 0; i < logits.Length; i++)
                        logits.Data[i] /= Temperature;
                }

                var probs = Ops.Softmax(logits);
                int nextToken = SampleFromDistribution(probs.Data);

                if (nextToken == EOS || nextToken == PAD || nextToken == BOS)
                    break;

                // Skip other special tokens in generated output
                if (nextToken == SEP || nextToken == STATE)
                    continue;

                generatedTokens.Add(nextToken);

                int nextPos = prefix.Length + step;
                if (nextPos >= BlockSize - 1) break;

                hidden = _model.ForwardToken(nextToken, nextPos, null, useCache: true);
            }

            var result = _tokenizer.Decode(generatedTokens.ToArray());
            return result ?? string.Empty;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Soul] GenerateReply failed: {ex.Message}");
            return string.Empty;
        }
    }

    /// <summary>
    /// Generate a short expression (1-3 words) for utterance bubbles.
    /// Uses lower temperature for more consistent short responses.
    /// </summary>
    public string? GenerateExpression(string? context, double[]? soulStateVec)
    {
        double savedTemp = Temperature;
        int savedMaxLen = MaxReplyLength;

        Temperature = 0.5;
        MaxReplyLength = 30;

        try
        {
            string reply = GenerateReply(context, soulStateVec);
            return string.IsNullOrWhiteSpace(reply) ? null : reply.Trim();
        }
        finally
        {
            Temperature = savedTemp;
            MaxReplyLength = savedMaxLen;
        }
    }

    /// <summary>
    /// Compute dialogue loss for a training sequence.
    /// Returns zero-loss tensor on invalid input (never throws).
    /// </summary>
    public Tensor ComputeDialogueLoss(SoulForwardResult forward)
    {
        try
        {
            if (forward?.Tokens == null || forward.Tokens.Length == 0 ||
                forward.Hiddens == null || forward.Hiddens.Count == 0)
                return ZeroLoss();

            // Find the SEP position
            int sepPos = -1;
            for (int i = 0; i < forward.Tokens.Length; i++)
            {
                if (forward.Tokens[i] == SEP)
                {
                    sepPos = i;
                    break;
                }
            }

            if (sepPos < 0 || sepPos >= forward.Tokens.Length - 2)
                return ZeroLoss();

            // Ensure hiddens array is long enough
            if (forward.Hiddens.Count < forward.Tokens.Length)
                return ZeroLoss();

            var losses = new List<Tensor>();
            for (int pos = sepPos; pos < forward.Tokens.Length - 1; pos++)
            {
                int target = forward.Tokens[pos + 1];
                // Validate target is in vocab range
                if (target < 0 || target >= VocabSize) continue;

                var logits = _model.GetDialogueLogits(forward.Hiddens[pos]);
                var probs = Ops.Softmax(logits);
                var loss = Ops.CrossEntropy(probs, target);

                // Skip if loss is NaN
                if (!double.IsNaN(loss.Data[0]) && !double.IsInfinity(loss.Data[0]))
                    losses.Add(loss);
            }

            if (losses.Count == 0)
                return ZeroLoss();

            var totalLoss = losses[0];
            for (int i = 1; i < losses.Count; i++)
                totalLoss = Ops.Add(totalLoss, losses[i]);

            return Ops.Scale(totalLoss, 1.0 / losses.Count);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Soul] ComputeDialogueLoss failed: {ex.Message}");
            return ZeroLoss();
        }
    }

    /// <summary>
    /// Build the soul state vector from current soul and body state.
    /// All values are clamped to [-1, 1] to prevent NaN propagation.
    /// </summary>
    public static double[] BuildStateVector(SoulState soul, SoulSeed seed, PetState body)
    {
        var vec = new double[StateDim];

        vec[0] = Clamp01(soul.Trust);
        vec[1] = Clamp01(soul.Attachment);
        vec[2] = Clamp01(soul.Comfort);
        vec[3] = Clamp01(soul.Tension);
        vec[4] = Clamp01(soul.Willingness);
        vec[5] = Math.Clamp(soul.EmotionalValence, -1.0, 1.0);

        vec[6] = Clamp01(body.Hunger);
        vec[7] = Clamp01(body.Energy);
        vec[8] = Clamp01(body.Mood);
        vec[9] = Clamp01(body.Boredom);
        vec[10] = Clamp01(body.Arousal);
        vec[11] = body.IsInNest ? 1.0 : 0.0;

        vec[12] = Clamp01(seed.ApproachTendency);
        vec[13] = Clamp01(seed.Nervousness);
        vec[14] = Clamp01(seed.Curiosity);
        vec[15] = Clamp01(seed.BondingSpeed);
        vec[16] = Clamp01(seed.Expressiveness);
        vec[17] = Clamp01(seed.Resilience);
        vec[18] = Clamp01(seed.NestAffinity);

        vec[19] = Clamp01(soul.DirectApproach);
        vec[20] = Clamp01(soul.RoamPreference);
        vec[21] = Clamp01(soul.FollowPreference);
        vec[22] = Clamp01(soul.MotionPreference);
        vec[23] = Clamp01(soul.NestReturnSpeed);
        vec[24] = Clamp01(soul.Repairability);

        vec[25] = Math.Min(1.0, Math.Max(0, (DateTime.UtcNow - body.LastInteraction).TotalSeconds) / 300.0);
        vec[26] = DateTime.Now.Hour / 24.0;

        int total = soul.TotalPositiveEvents + soul.TotalNegativeEvents;
        vec[27] = total > 0 ? (double)soul.TotalPositiveEvents / total : 0.5;
        vec[28] = Math.Clamp(soul.EmotionalValence, -1.0, 1.0);
        vec[29] = 0.0;

        // Final NaN sweep
        for (int i = 0; i < StateDim; i++)
            if (double.IsNaN(vec[i]) || double.IsInfinity(vec[i]))
                vec[i] = 0.0;

        return vec;
    }

    /// <summary>
    /// Build a state vector from an episode snapshot (for training).
    /// </summary>
    public static double[] BuildStateVectorFromEpisode(SoulEpisode ep, SoulSeed seed)
    {
        var vec = new double[StateDim];

        vec[0] = ep.TrustBefore;
        vec[1] = ep.AttachmentBefore;
        vec[2] = ep.ComfortBefore;
        vec[3] = ep.TensionBefore;
        vec[4] = 0.5;
        vec[5] = ep.ValenceDelta;
        vec[6] = ep.HungerBefore;
        vec[7] = ep.EnergyBefore;
        vec[8] = ep.MoodBefore;
        vec[9] = 0.5;
        vec[10] = ep.ArousalBefore;
        vec[11] = ep.WasInNest ? 1.0 : 0.0;

        vec[12] = seed.ApproachTendency;
        vec[13] = seed.Nervousness;
        vec[14] = seed.Curiosity;
        vec[15] = seed.BondingSpeed;
        vec[16] = seed.Expressiveness;
        vec[17] = seed.Resilience;
        vec[18] = seed.NestAffinity;

        for (int i = 19; i < StateDim; i++)
            vec[i] = 0.5;

        vec[25] = Math.Min(1.0, Math.Max(0, ep.SecondsSinceLastInteraction) / 300.0);

        // NaN sweep
        for (int i = 0; i < StateDim; i++)
            if (double.IsNaN(vec[i]) || double.IsInfinity(vec[i]))
                vec[i] = 0.0;

        return vec;
    }

    // ── Helpers ─────────────────────────────────────────────

    private static Tensor ZeroLoss() => new(new[] { 0.0 }, 1, 1);

    private static double Clamp01(double v)
        => double.IsNaN(v) || double.IsInfinity(v) ? 0.0 : Math.Clamp(v, 0.0, 1.0);

    private static bool ContainsNaN(double[] data)
    {
        for (int i = 0; i < data.Length; i++)
            if (double.IsNaN(data[i])) return true;
        return false;
    }

    private int SampleFromDistribution(double[] probs)
    {
        double r = _rng.NextDouble();
        double cumulative = 0;
        for (int i = 0; i < probs.Length; i++)
        {
            cumulative += probs[i];
            if (r <= cumulative)
                return i;
        }
        return probs.Length - 1;
    }
}
