using WindowsPet.Domain.Models;
using WindowsPet.Engine.SoulModel;
using static WindowsPet.Engine.SoulModel.SoulModelConfig;

namespace WindowsPet.Engine.Systems;

/// <summary>
/// Sleep / Dream / Consolidation mechanism.
///
/// Sleep is not just animation. Sleep is learning.
///
/// While awake, the creature interacts and gathers episodes.
/// During sleep, the soul consolidates experience:
///   - Replays important episodes as training data
///   - Updates the neural model's weights
///   - Adjusts relationship tendencies
///   - Strengthens/weakens memories based on salience
///   - Integrates taught knowledge
///   - May develop new dialogue patterns
///
/// After sleep, the creature wakes up slightly changed.
/// This is how the soul grows over days and weeks.
///
/// The consolidation process is transparent:
/// the user can see what changed if they check soul state.
/// </summary>
public class SoulConsolidation
{
    private readonly SoulNetwork _model;
    private readonly SoulDialogue _dialogue;
    private readonly SoulTokenizer _tokenizer;
    private readonly Random _rng;

    /// <summary>Whether consolidation is currently running.</summary>
    public bool IsConsolidating { get; private set; }

    /// <summary>Progress of current consolidation (0.0-1.0).</summary>
    public double Progress { get; private set; }

    /// <summary>Steps completed in current consolidation.</summary>
    public int StepsCompleted { get; private set; }

    /// <summary>Total loss from last consolidation.</summary>
    public double LastConsolidationLoss { get; private set; }

    public SoulConsolidation(
        SoulNetwork model,
        SoulDialogue dialogue,
        SoulTokenizer tokenizer,
        Random? rng = null)
    {
        _model = model;
        _dialogue = dialogue;
        _tokenizer = tokenizer;
        _rng = rng ?? new Random();
    }

    /// <summary>
    /// Run a full consolidation cycle (called when the creature sleeps).
    ///
    /// This is the dream. Episodes are replayed, the model trains,
    /// memories consolidate, and the soul shifts slightly.
    ///
    /// Returns a summary of what changed during consolidation.
    /// </summary>
    public ConsolidationResult Consolidate(
        SoulState soul,
        SoulSeed seed,
        List<SoulMemoryEntry> memories,
        List<SoulEpisode> episodes,
        List<KnowledgeEntry>? knowledge = null,
        int maxSteps = -1)
    {
        if (maxSteps < 0) maxSteps = ConsolidationSteps;

        IsConsolidating = true;
        Progress = 0;
        StepsCompleted = 0;

        var result = new ConsolidationResult();
        double totalLoss = 0;
        int lossCount = 0;

        try
        {
            // ── Phase 1: Episode replay training ──────────────────
            var replayEpisodes = SelectReplayEpisodes(episodes, soul);
            int episodeSteps = Math.Min(replayEpisodes.Count, maxSteps * 2 / 3);

            for (int i = 0; i < episodeSteps; i++)
            {
                var ep = replayEpisodes[i];
                double loss = TrainOnEpisode(ep, seed, soul);
                totalLoss += loss;
                lossCount++;

                StepsCompleted++;
                Progress = (double)StepsCompleted / maxSteps;
            }

            // ── Phase 2: Knowledge integration ────────────────────
            if (knowledge != null && knowledge.Count > 0)
            {
                int knowledgeSteps = Math.Min(knowledge.Count, maxSteps / 3);
                var knowledgeSubset = knowledge
                    .OrderBy(_ => _rng.NextDouble())
                    .Take(knowledgeSteps)
                    .ToList();

                foreach (var entry in knowledgeSubset)
                {
                    double loss = TrainOnKnowledge(entry, seed, soul);
                    totalLoss += loss;
                    lossCount++;

                    StepsCompleted++;
                    Progress = (double)StepsCompleted / maxSteps;
                }
            }

            // ── Phase 3: Memory consolidation ─────────────────────
            ConsolidateMemories(memories, soul);

            // ── Phase 4: Relationship tendency drift ──────────────
            DriftRelationshipTendencies(soul, episodes);

            // ── Phase 5: Dialogue style evolution ─────────────────
            // The model itself learns style through training above.
            // Here we just track that consolidation happened.
            soul.ConsolidationCount++;
            soul.LastConsolidatedAt = DateTime.UtcNow;

            LastConsolidationLoss = lossCount > 0 ? totalLoss / lossCount : 0;
            result.AverageLoss = LastConsolidationLoss;
            result.EpisodesReplayed = episodeSteps;
            result.StepsCompleted = StepsCompleted;
            result.Success = true;
        }
        finally
        {
            IsConsolidating = false;
            Progress = 1.0;
        }

        return result;
    }

    /// <summary>
    /// Run a single consolidation step (for incremental consolidation
    /// during sleep ticks rather than all at once).
    /// Returns the loss for this step, or -1 if nothing to do.
    /// </summary>
    public double ConsolidateStep(
        SoulState soul,
        SoulSeed seed,
        List<SoulEpisode> episodes,
        List<KnowledgeEntry>? knowledge = null)
    {
        try
        {
            bool useKnowledge = knowledge != null && knowledge.Count > 0 && _rng.NextDouble() < 0.3;

            if (useKnowledge)
            {
                var entry = knowledge![_rng.Next(knowledge.Count)];
                return TrainOnKnowledge(entry, seed, soul);
            }

            if (episodes.Count == 0)
                return -1;

            var ep = SampleEpisode(episodes);
            return TrainOnEpisode(ep, seed, soul);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SoulConsolidation] ConsolidateStep failed: {ex.Message}");
            return -1;
        }
    }

    // ── Training helpers ──────────────────────────────────────

    private double TrainOnEpisode(SoulEpisode ep, SoulSeed seed, SoulState soul)
    {
        _model.ZeroGrad();

        var stateVec = SoulDialogue.BuildStateVectorFromEpisode(ep, seed);

        string context = ep.UserAction ?? "";
        if (!string.IsNullOrEmpty(ep.UserText))
            context += " " + ep.UserText;

        string response = ep.ExpressionOutput ?? ep.SoulReaction ?? "";

        var tokens = _tokenizer.PrepareDialogueSequence(context, response);
        if (tokens.Length < 4) return 0;

        var forward = _model.ForwardSequence(tokens, stateVec);
        if (forward.Hiddens.Count == 0) return 0;

        // Dialogue loss (next-token prediction)
        var dialogueLoss = _dialogue.ComputeDialogueLoss(forward);

        // Body intent loss (at the last hidden state)
        var lastHidden = forward.Hiddens[^1];
        var intentLogits = _model.GetBodyIntentLogits(lastHidden);
        var intentProbs = Ops.Softmax(intentLogits);
        int targetIntent = IntentToIndex(ep.SoulReaction);
        var intentLoss = Ops.CrossEntropy(intentProbs, targetIntent);

        // Relationship loss (predict the actual deltas that occurred)
        var relationPred = _model.GetRelationDeltas(lastHidden);
        var relationTarget = new[]
        {
            ep.TrustDelta * 10.0,       // scale up small deltas for learning
            ep.AttachmentDelta * 10.0,
            ep.ComfortDelta * 10.0,
            ep.TensionDelta * 10.0,
            0.0,  // willingness delta (not tracked in episode)
            0.0,  // repairability delta
        };
        var relationLoss = Ops.MSELoss(relationPred, relationTarget);

        // Combined loss
        var totalLoss = Ops.Add(
            Ops.Scale(dialogueLoss, 1.0),
            Ops.Add(
                Ops.Scale(intentLoss, 0.5),
                Ops.Scale(relationLoss, 0.3)
            )
        );

        totalLoss.Backward();

        // Adam update
        SoulTrainer.AdamStep(_model.Parameters(), soul);

        return totalLoss.Data[0];
    }

    private double TrainOnKnowledge(KnowledgeEntry entry, SoulSeed seed, SoulState soul)
    {
        _model.ZeroGrad();

        // Use a neutral state vector for knowledge training
        var stateVec = new double[StateDim];
        // Fill with current soul state as context
        stateVec[0] = soul.Trust;
        stateVec[1] = soul.Attachment;
        stateVec[2] = soul.Comfort;
        for (int i = 12; i < 19; i++) stateVec[i] = 0.5; // neutral seed
        stateVec[12] = seed.ApproachTendency;
        stateVec[13] = seed.Nervousness;
        stateVec[14] = seed.Curiosity;
        stateVec[15] = seed.BondingSpeed;
        stateVec[16] = seed.Expressiveness;
        stateVec[17] = seed.Resilience;
        stateVec[18] = seed.NestAffinity;

        if (string.IsNullOrEmpty(entry.Question) && string.IsNullOrEmpty(entry.Answer))
            return 0;

        var tokens = _tokenizer.PrepareDialogueSequence(entry.Question, entry.Answer);
        if (tokens.Length < 4) return 0;

        var forward = _model.ForwardSequence(tokens, stateVec);
        if (forward.Hiddens.Count == 0) return 0;

        var loss = _dialogue.ComputeDialogueLoss(forward);
        loss.Backward();

        SoulTrainer.AdamStep(_model.Parameters(), soul);

        double lossVal = loss.Data[0];
        return double.IsNaN(lossVal) || double.IsInfinity(lossVal) ? 0 : lossVal;
    }

    // ── Episode selection ─────────────────────────────────────

    private List<SoulEpisode> SelectReplayEpisodes(List<SoulEpisode> episodes, SoulState soul)
    {
        if (episodes.Count == 0) return new List<SoulEpisode>();

        int replayCount = Math.Max(1, (int)(episodes.Count * ReplayFraction));
        replayCount = Math.Min(replayCount, ConsolidationSteps);

        // Weight episodes by importance:
        // - High absolute valence = emotionally significant
        // - Recent episodes weighted more
        // - Episodes with user text (dialogue) weighted more
        var weighted = episodes
            .Select((ep, idx) =>
            {
                double importance = Math.Abs(ep.ValenceDelta) * 0.4;
                double recency = 1.0 / (1.0 + (DateTime.UtcNow - ep.Timestamp).TotalHours);
                double hasText = string.IsNullOrEmpty(ep.UserText) ? 0.5 : 1.0;
                double score = importance + recency * 0.3 + hasText * 0.3 + _rng.NextDouble() * 0.2;
                return (ep, score);
            })
            .OrderByDescending(x => x.score)
            .Take(replayCount)
            .Select(x => x.ep)
            .ToList();

        // Shuffle for training diversity
        for (int i = weighted.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            (weighted[i], weighted[j]) = (weighted[j], weighted[i]);
        }

        return weighted;
    }

    private SoulEpisode SampleEpisode(List<SoulEpisode> episodes)
    {
        // Weighted sampling: recent and emotional episodes more likely
        double totalWeight = 0;
        var weights = new double[episodes.Count];

        for (int i = 0; i < episodes.Count; i++)
        {
            double recency = 1.0 / (1.0 + (DateTime.UtcNow - episodes[i].Timestamp).TotalHours * 0.1);
            double importance = 0.3 + Math.Abs(episodes[i].ValenceDelta) * 0.7;
            weights[i] = recency * importance;
            totalWeight += weights[i];
        }

        double r = _rng.NextDouble() * totalWeight;
        double cumulative = 0;
        for (int i = 0; i < episodes.Count; i++)
        {
            cumulative += weights[i];
            if (r <= cumulative)
                return episodes[i];
        }

        return episodes[^1];
    }

    // ── Memory consolidation ──────────────────────────────────

    private void ConsolidateMemories(List<SoulMemoryEntry> memories, SoulState soul)
    {
        foreach (var mem in memories)
        {
            double age = (DateTime.UtcNow - mem.Timestamp).TotalHours;

            // Decay salience of old unreinforced memories
            if (mem.ReinforceCount <= 1 && age > 24)
            {
                mem.Salience *= 0.95;
            }

            // Strengthen frequently reinforced memories
            if (mem.ReinforceCount >= 3)
            {
                mem.Salience = Math.Min(1.0, mem.Salience + 0.02);
            }

            // Very old low-salience memories fade further
            if (mem.Salience < 0.15 && age > 72)
            {
                mem.Salience *= 0.9;
            }
        }

        // Remove completely faded memories
        memories.RemoveAll(m => m.Salience < 0.02);
    }

    // ── Relationship tendency drift ───────────────────────────

    private void DriftRelationshipTendencies(SoulState soul, List<SoulEpisode> episodes)
    {
        if (episodes.Count < 5) return;

        // Look at recent episodes to drift preferences
        var recent = episodes.Skip(Math.Max(0, episodes.Count - 30)).ToList();

        double avgValence = recent.Average(e => e.ValenceDelta);
        double avgTrustDelta = recent.Average(e => e.TrustDelta);

        // If recent experience is overall positive, gently increase openness
        if (avgValence > 0.1)
        {
            soul.Willingness = Math.Clamp(soul.Willingness + 0.01, 0.0, 1.0);
            soul.DirectApproach = Math.Clamp(soul.DirectApproach + 0.005, 0.0, 1.0);
        }
        else if (avgValence < -0.1)
        {
            soul.Willingness = Math.Clamp(soul.Willingness - 0.01, 0.0, 1.0);
            soul.NestReturnSpeed = Math.Clamp(soul.NestReturnSpeed + 0.005, 0.0, 1.0);
        }

        // If trust is consistently growing, increase follow preference
        if (avgTrustDelta > 0.005)
        {
            soul.FollowPreference = Math.Clamp(soul.FollowPreference + 0.01, 0.0, 1.0);
        }
    }
}

/// <summary>Result of a consolidation cycle.</summary>
public class ConsolidationResult
{
    public bool Success { get; set; }
    public int EpisodesReplayed { get; set; }
    public int StepsCompleted { get; set; }
    public double AverageLoss { get; set; }
}
