using System.Runtime.CompilerServices;
using WindowsPet.Domain.Models;
using WindowsPet.Engine.SoulModel;
using static WindowsPet.Engine.SoulModel.SoulModelConfig;

namespace WindowsPet.Engine.Systems;

/// <summary>
/// The soul's training system — real gradient-based learning.
///
/// This is no longer "just weighted reinforcement."
/// This is a real neural network trainer with:
///   - Forward pass through the transformer
///   - Loss computation (cross-entropy + MSE)
///   - Backward pass (automatic differentiation via chain rule)
///   - Adam optimizer (the blessed optimizer)
///   - Gradient clipping for stability
///
/// Every user interaction becomes training data.
/// Raising the creature IS the training process.
///
/// The trainer also preserves the original rule-based learning
/// as a complementary signal — the neural model and the rule weights
/// work together, with the neural model becoming primary over time.
/// </summary>
public static class SoulTrainer
{
    // ── Rule-based learning rates (preserved from v0.3) ──────
    private const double ActionLR = 0.05;
    private const double ResponseLR = 0.03;
    private const double BodyUsageLR = 0.02;

    // ── Adam optimizer buffers (keyed by tensor hashcode) ─────
    private static readonly Dictionary<int, double[]> _adamM = new();
    private static readonly Dictionary<int, double[]> _adamV = new();

    // ── Immediate micro-training (called after each interaction) ──

    /// <summary>
    /// Train on a single episode: both rule-based and neural.
    /// This provides immediate learning from the interaction.
    /// </summary>
    public static void TrainOnEpisode(
        SoulState soul,
        SoulSeed seed,
        SoulEpisode episode,
        SoulNetwork? model = null,
        SoulDialogue? dialogue = null,
        SoulTokenizer? tokenizer = null)
    {
        // 1. Rule-based training (fast, complementary)
        TrainRuleBased(soul, seed, episode);

        // 2. Neural model training (real gradients)
        if (model != null && dialogue != null && tokenizer != null && soul.UseNeuralModel)
        {
            try
            {
                TrainNeural(soul, seed, episode, model, dialogue, tokenizer);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[SoulTrainer] Neural training failed: {ex.Message}\n{ex.StackTrace}");
            }
        }

        episode.Trained = true;
        soul.LastTrainedAt = DateTime.UtcNow;
    }

    // ── Neural model training ─────────────────────────────────

    private static void TrainNeural(
        SoulState soul,
        SoulSeed seed,
        SoulEpisode episode,
        SoulNetwork model,
        SoulDialogue dialogue,
        SoulTokenizer tokenizer)
    {
        model.ZeroGrad();

        var stateVec = SoulDialogue.BuildStateVectorFromEpisode(episode, seed);

        // Build training sequence
        string context = episode.UserAction ?? "";
        if (!string.IsNullOrEmpty(episode.UserText))
            context += " " + episode.UserText;

        // Use target reply if corrected, otherwise use the actual reply
        string response = episode.TargetReply ?? episode.DialogueReply ?? episode.ExpressionOutput ?? episode.SoulReaction ?? "";

        var tokens = tokenizer.PrepareDialogueSequence(context, response);

        System.Diagnostics.Debug.WriteLine(
            $"[SoulTrainer] Training: context={context.Length}chars, response={response.Length}chars, tokens={tokens.Length}");

        if (tokens.Length < 4) return; // too short to train on

        var forward = model.ForwardSequence(tokens, stateVec);

        // ── Compute losses ────────────────────────────────────

        // Dialogue loss (next-token prediction)
        var dialogueLoss = dialogue.ComputeDialogueLoss(forward);

        // Body intent loss
        var lastHidden = forward.Hiddens[^1];
        var intentLogits = model.GetBodyIntentLogits(lastHidden);
        var intentProbs = Ops.Softmax(intentLogits);
        int targetIntent = IntentToIndex(episode.SoulReaction);
        var intentLoss = Ops.CrossEntropy(intentProbs, targetIntent);

        // Relationship loss
        var relationPred = model.GetRelationDeltas(lastHidden);
        var relationTarget = new[]
        {
            episode.TrustDelta * 10.0,
            episode.AttachmentDelta * 10.0,
            episode.ComfortDelta * 10.0,
            episode.TensionDelta * 10.0,
            0.0, 0.0,
        };
        var relationLoss = Ops.MSELoss(relationPred, relationTarget);

        // Weight the losses
        double dialogueWeight = 1.0;
        double intentWeight = 0.5;
        double relationWeight = 0.3;

        // If this is a teaching correction, weight dialogue much higher
        if (episode.TargetReply != null)
        {
            dialogueWeight = 3.0;
            intentWeight = 0.1;
            relationWeight = 0.1;
        }

        // If user approved this reply, reinforce it more
        if (episode.UserApproved)
        {
            dialogueWeight *= 1.5;
        }

        var totalLoss = Ops.Add(
            Ops.Scale(dialogueLoss, dialogueWeight),
            Ops.Add(
                Ops.Scale(intentLoss, intentWeight),
                Ops.Scale(relationLoss, relationWeight)
            )
        );

        // ── Backward + Update ─────────────────────────────────
        totalLoss.Backward();

        // Gradient clipping
        ClipGradients(model.Parameters(), MaxGradNorm);

        // Adam optimizer step
        AdamStep(model.Parameters(), soul);

        // Track loss — guard against NaN/Inf
        double loss = totalLoss.Data[0];
        if (double.IsNaN(loss) || double.IsInfinity(loss))
        {
            System.Diagnostics.Debug.WriteLine(
                $"[SoulTrainer] NaN/Inf loss detected (loss={loss}), skipping parameter update tracking");
            return;
        }

        soul.AverageTrainLoss = soul.AverageTrainLoss * 0.95 + loss * 0.05;
        soul.TotalModelTrainSteps++;

        System.Diagnostics.Debug.WriteLine(
            $"[SoulTrainer] Step {soul.TotalModelTrainSteps}: loss={loss:F4}, avgLoss={soul.AverageTrainLoss:F4}");

        episode.ModelTrained = true;
    }

    // ── Adam optimizer ────────────────────────────────────────

    /// <summary>
    /// One step of Adam optimizer on all parameters.
    /// The blessed optimizer. May your loss be low.
    /// </summary>
    public static void AdamStep(List<Tensor> parameters, SoulState soul)
    {
        soul.AdamStep++;
        double lr = DefaultLR * (1.0 - Math.Min(soul.TotalModelTrainSteps, 10000) / 20000.0);
        lr = Math.Max(lr, DefaultLR * 0.1); // don't decay below 10% of initial

        foreach (var param in parameters)
        {
            int key = RuntimeHelpers.GetHashCode(param);

            if (!_adamM.TryGetValue(key, out var m))
            {
                m = new double[param.Length];
                _adamM[key] = m;
            }
            if (!_adamV.TryGetValue(key, out var v))
            {
                v = new double[param.Length];
                _adamV[key] = v;
            }

            // Handle buffer size mismatch (e.g., after vocab size change)
            if (m.Length != param.Length)
            {
                m = new double[param.Length];
                _adamM[key] = m;
            }
            if (v.Length != param.Length)
            {
                v = new double[param.Length];
                _adamV[key] = v;
            }

            int step = Math.Max(1, soul.AdamStep);
            for (int i = 0; i < param.Length; i++)
            {
                double g = param.Grad[i];
                // Skip NaN/Inf gradients
                if (double.IsNaN(g) || double.IsInfinity(g)) continue;

                m[i] = Beta1 * m[i] + (1 - Beta1) * g;
                v[i] = Beta2 * v[i] + (1 - Beta2) * g * g;

                double mHat = m[i] / (1 - Math.Pow(Beta1, step));
                double vHat = v[i] / (1 - Math.Pow(Beta2, step));

                double update = lr * mHat / (Math.Sqrt(vHat) + AdamEps);
                if (!double.IsNaN(update) && !double.IsInfinity(update))
                    param.Data[i] -= update;
            }
        }
    }

    /// <summary>
    /// Save Adam optimizer state for persistence across sessions.
    /// </summary>
    public static Dictionary<int, (double[] m, double[] v)> SaveAdamState()
    {
        var state = new Dictionary<int, (double[] m, double[] v)>();
        foreach (var kvp in _adamM)
        {
            if (_adamV.TryGetValue(kvp.Key, out var v))
                state[kvp.Key] = ((double[])kvp.Value.Clone(), (double[])v.Clone());
        }
        return state;
    }

    /// <summary>
    /// Restore Adam optimizer state from persistence.
    /// </summary>
    public static void LoadAdamState(Dictionary<int, (double[] m, double[] v)> state)
    {
        _adamM.Clear();
        _adamV.Clear();
        foreach (var kvp in state)
        {
            _adamM[kvp.Key] = kvp.Value.m;
            _adamV[kvp.Key] = kvp.Value.v;
        }
    }

    // ── Gradient clipping ─────────────────────────────────────

    private static void ClipGradients(List<Tensor> parameters, double maxNorm)
    {
        double totalNorm = 0;
        bool hasNaN = false;
        foreach (var p in parameters)
            for (int i = 0; i < p.Length; i++)
            {
                double g = p.Grad[i];
                if (double.IsNaN(g) || double.IsInfinity(g))
                {
                    p.Grad[i] = 0; // zero out bad gradients
                    hasNaN = true;
                }
                else
                {
                    totalNorm += g * g;
                }
            }

        if (hasNaN)
            System.Diagnostics.Debug.WriteLine("[SoulTrainer] NaN/Inf gradients zeroed out during clipping");

        totalNorm = Math.Sqrt(totalNorm);

        if (totalNorm > maxNorm)
        {
            double scale = maxNorm / (totalNorm + 1e-6);
            foreach (var p in parameters)
                for (int i = 0; i < p.Length; i++)
                    p.Grad[i] *= scale;
        }
    }

    // ── Batch training ────────────────────────────────────────

    /// <summary>
    /// Train on a batch of recent episodes (both rule-based and neural).
    /// </summary>
    public static int TrainBatch(
        SoulState soul,
        SoulSeed seed,
        List<SoulEpisode> episodes,
        SoulNetwork? model = null,
        SoulDialogue? dialogue = null,
        SoulTokenizer? tokenizer = null,
        int maxBatch = 20)
    {
        var untrained = episodes.Where(e => !e.Trained || !e.ModelTrained).Take(maxBatch).ToList();
        if (untrained.Count == 0) return 0;

        foreach (var episode in untrained)
        {
            TrainOnEpisode(soul, seed, episode, model, dialogue, tokenizer);
        }

        // After batch: compute aggregate stats and adjust global tendencies
        AdjustGlobalTendencies(soul, seed, episodes);

        return untrained.Count;
    }

    // ══════════════════════════════════════════════════════════
    // Rule-based training (preserved from v0.3, complementary)
    // ══════════════════════════════════════════════════════════

    private static void TrainRuleBased(SoulState soul, SoulSeed seed, SoulEpisode episode)
    {
        // 1. Update action-valence weights
        string context = DeriveContextFromEpisode(episode);
        string actionKey = $"{episode.UserAction}:{context}";

        double currentActionWeight = soul.ActionWeights.GetValueOrDefault(actionKey, 0.0);
        double actionTarget = episode.ValenceDelta;
        double newActionWeight = currentActionWeight + ActionLR * (actionTarget - currentActionWeight);
        soul.ActionWeights[actionKey] = Math.Clamp(newActionWeight, -1.0, 1.0);

        // 2. Update response preference weights
        string responseKey = $"{episode.UserAction}:{episode.SoulReaction}";
        double currentResponseWeight = soul.ResponseWeights.GetValueOrDefault(responseKey, 0.0);

        double outcomeSignal = episode.TrustDelta * 2.0 + episode.ComfortDelta +
                               episode.AttachmentDelta - episode.TensionDelta;
        double newResponseWeight = currentResponseWeight + ResponseLR * outcomeSignal;
        soul.ResponseWeights[responseKey] = Math.Clamp(newResponseWeight, -1.0, 1.0);

        // 3. Update body-usage preferences
        UpdateBodyUsagePreferences(soul, seed, episode);
    }

    private static void UpdateBodyUsagePreferences(SoulState soul, SoulSeed seed, SoulEpisode episode)
    {
        double outcomePositive = episode.TrustDelta + episode.ComfortDelta + episode.AttachmentDelta;
        bool wasGood = outcomePositive > 0;

        switch (episode.SoulReaction)
        {
            case "approach":
                if (wasGood) soul.DirectApproach = Math.Clamp(soul.DirectApproach + BodyUsageLR, 0.0, 1.0);
                else soul.DirectApproach = Math.Clamp(soul.DirectApproach - BodyUsageLR, 0.0, 1.0);
                break;
            case "retreat":
            case "seekComfort":
                if (episode.UserAction == "scare")
                    soul.NestReturnSpeed = Math.Clamp(soul.NestReturnSpeed + BodyUsageLR, 0.0, 1.0);
                break;
            case "followBriefly":
                if (wasGood) soul.FollowPreference = Math.Clamp(soul.FollowPreference + BodyUsageLR, 0.0, 1.0);
                break;
            case "express":
            case "respondSoftly":
                if (wasGood) soul.MotionPreference = Math.Clamp(soul.MotionPreference - BodyUsageLR * 0.5, 0.0, 1.0);
                break;
        }

        if (episode.CurrentGoalBefore is "Explore" or "Wander" && wasGood)
            soul.RoamPreference = Math.Clamp(soul.RoamPreference + BodyUsageLR * 0.5, 0.0, 1.0);

        if (episode.WasInNest && wasGood)
        {
            soul.NestReturnSpeed = Math.Clamp(soul.NestReturnSpeed + BodyUsageLR * 0.3, 0.0, 1.0);
            soul.RoamPreference = Math.Clamp(soul.RoamPreference - BodyUsageLR * 0.3, 0.0, 1.0);
        }
    }

    private static void AdjustGlobalTendencies(SoulState soul, SoulSeed seed, List<SoulEpisode> allEpisodes)
    {
        if (allEpisodes.Count < 10) return;

        var recent = allEpisodes.Skip(Math.Max(0, allEpisodes.Count - 50)).ToList();
        int positive = recent.Count(e => e.ValenceDelta > 0.1);
        int negative = recent.Count(e => e.ValenceDelta < -0.1);
        double totalEvents = positive + negative;
        if (totalEvents < 5) return;

        double positiveRatio = positive / totalEvents;

        if (positiveRatio > 0.7)
        {
            soul.Willingness = Math.Clamp(soul.Willingness + 0.005, 0.0, 1.0);
            soul.DirectApproach = Math.Clamp(soul.DirectApproach + 0.003, 0.0, 1.0);
        }
        else if (positiveRatio < 0.3)
        {
            soul.Willingness = Math.Clamp(soul.Willingness - 0.005, 0.0, 1.0);
            soul.NestReturnSpeed = Math.Clamp(soul.NestReturnSpeed + 0.003, 0.0, 1.0);
        }

        int scares = recent.Count(e => e.UserAction == "scare");
        if (scares > 5)
            soul.Repairability = Math.Clamp(soul.Repairability - 0.01, 0.1, 1.0);
    }

    private static string DeriveContextFromEpisode(SoulEpisode episode)
    {
        if (episode.WasInNest) return "nested";
        if (episode.HungerBefore > 0.7) return "hungry";
        if (episode.EnergyBefore < 0.3) return "tired";
        if (episode.CurrentMoodBefore == "Playful") return "playful";
        if (episode.CurrentMoodBefore == "Sad") return "sad";
        if (episode.CurrentMoodBefore == "Anxious") return "anxious";
        return "calm";
    }
}
