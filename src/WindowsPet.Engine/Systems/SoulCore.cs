using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using WindowsPet.Engine.SoulModel;
using static WindowsPet.Engine.SoulModel.SoulModelConfig;

namespace WindowsPet.Engine.Systems;

/// <summary>
/// The Soul Core — the real creature.
///
/// This is not "a cat with AI features."
/// This is "a local digital soul that currently inhabits a cat body."
///
/// The soul unifies:
///   1. Dialogue — the same soul that moves the body also speaks
///   2. Body inhabitation — abstract intents, not animation frames
///   3. Memory formation — what to remember, how important it is
///   4. Relationship change — trust, attachment, comfort, tension
///   5. Preference formation — how the soul likes to use its body
///   6. Learning from teaching — knowledge, corrections, style
///
/// The soul contains a real trainable neural network (SoulNetwork)
/// with multiple output heads sharing a common transformer backbone.
/// Every interaction trains the model. Sleep consolidates learning.
/// The user raising the creature IS the training process.
///
/// The rule-based system from v0.3 is preserved as a complementary
/// signal and initialization — it provides stable behavior while
/// the neural model is still learning.
/// </summary>
public class SoulCore
{
    private readonly SoulSeed _seed;
    private readonly SoulState _soul;
    private readonly List<SoulMemoryEntry> _memories;
    private readonly List<SoulEpisode> _episodes;
    private readonly Random _rng = new();
    private SoulIntent? _currentIntent;
    private double _intentAge;

    // ── Neural model components ───────────────────────────────
    private SoulNetwork? _model;
    private SoulDialogue? _dialogue;
    private SoulTokenizer? _tokenizer;
    private SoulConsolidation? _consolidation;
    private List<KnowledgeEntry>? _knowledge;

    // ── Constants ─────────────────────────────────────────────
    private const double IntentReevalInterval = 5.0;
    private const int MaxMemories = 200;
    private const int MaxEpisodes = 1000;

    // ── Minimum episodes before neural model influences decisions ──
    private const int NeuralModelWarmup = 20;

    // ── Public accessors ──────────────────────────────────────
    public SoulState State => _soul;
    public SoulSeed Seed => _seed;
    public List<SoulMemoryEntry> Memories => _memories;
    public List<SoulEpisode> Episodes => _episodes;
    public SoulIntent? CurrentIntent => _currentIntent;
    public SoulNetwork? Model => _model;
    public SoulDialogue? Dialogue => _dialogue;
    public SoulTokenizer? Tokenizer => _tokenizer;
    public SoulConsolidation? Consolidation => _consolidation;
    public List<KnowledgeEntry>? Knowledge => _knowledge;

    /// <summary>Whether the neural model is warmed up enough to influence decisions.</summary>
    public bool IsModelWarmedUp => _soul.TotalModelTrainSteps >= NeuralModelWarmup;

    public SoulCore(
        SoulSeed seed,
        SoulState soul,
        List<SoulMemoryEntry> memories,
        List<SoulEpisode> episodes)
    {
        _seed = seed;
        _soul = soul;
        _memories = memories;
        _episodes = episodes;
    }

    /// <summary>
    /// Attach the neural model to the soul.
    /// Call after construction, before processing interactions.
    /// </summary>
    public void AttachModel(
        SoulNetwork model,
        SoulTokenizer tokenizer,
        List<KnowledgeEntry>? knowledge = null)
    {
        _model = model;
        _tokenizer = tokenizer;
        _dialogue = new SoulDialogue(model, tokenizer, _rng);
        _consolidation = new SoulConsolidation(model, _dialogue, tokenizer, _rng);
        _knowledge = knowledge ?? new List<KnowledgeEntry>();
    }

    // ════════════════════════════════════════════════════════════
    // Tick — called every engine tick
    // ════════════════════════════════════════════════════════════

    public void Tick(PetState bodyState, double deltaSeconds)
    {
        _intentAge += deltaSeconds;

        // Passive tension decay (resilience-based)
        double tensionDecay = 0.002 * (0.5 + _seed.Resilience * 0.5) * deltaSeconds;
        _soul.Tension = Math.Clamp(_soul.Tension - tensionDecay, 0.0, 1.0);

        // Passive emotional valence drift toward neutral
        double valenceDrift = 0.001 * deltaSeconds;
        if (_soul.EmotionalValence > 0)
            _soul.EmotionalValence = Math.Max(0, _soul.EmotionalValence - valenceDrift);
        else
            _soul.EmotionalValence = Math.Min(0, _soul.EmotionalValence + valenceDrift);

        // Passive memory salience decay
        if (_rng.NextDouble() < 0.001 * deltaSeconds)
            DecayMemorySalience();

        // Re-evaluate intent if stale
        if (_currentIntent == null || _intentAge > IntentReevalInterval)
        {
            _currentIntent = GeneratePassiveIntent(bodyState);
            _intentAge = 0;
        }
    }

    // ════════════════════════════════════════════════════════════
    // Process interaction — the main entry point
    // ════════════════════════════════════════════════════════════

    public SoulIntent ProcessInteraction(
        string userAction,
        PetState bodyState,
        string? userText = null)
    {
        // 1. Snapshot state before
        double trustBefore = _soul.Trust;
        double attachBefore = _soul.Attachment;
        double comfortBefore = _soul.Comfort;
        double tensionBefore = _soul.Tension;

        // 2. Interpret the action (rule-based)
        var interpretation = InterpretAction(userAction, bodyState);

        // 3. Update soul relationship state (rule-based)
        ApplyRelationshipUpdate(interpretation);

        // 4. Form memory
        var memory = FormMemory(userAction, interpretation, bodyState);

        // 5. Neural model: memory decision
        if (_model != null && IsModelWarmedUp)
        {
            var stateVec = SoulDialogue.BuildStateVector(_soul, _seed, bodyState);
            var prefix = _tokenizer!.PrepareInferencePrefix(userAction + (userText != null ? " " + userText : ""));
            _model.ResetCache();
            Tensor hidden = null!;
            for (int i = 0; i < prefix.Length; i++)
                hidden = _model.ForwardToken(prefix[i], i, stateVec, useCache: true);

            // Memory head: should remember? salience? valence?
            var memDecision = _model.GetMemoryDecisions(hidden);
            memory.Salience = Math.Clamp(
                memory.Salience * 0.6 + memDecision.Data[1] * 0.4, // blend rule + model
                0.1, 1.0);
        }

        AddMemory(memory);

        // 6. Handle user text (phrase learning)
        if (!string.IsNullOrWhiteSpace(userText))
            LearnPhrase(userText.Trim());

        // 7. Generate intent (blended: rule-based + neural)
        var intent = GenerateIntent(userAction, interpretation, bodyState);
        _currentIntent = intent;
        _intentAge = 0;

        // 8. Record episode
        var episode = new SoulEpisode
        {
            UserAction = userAction,
            UserText = userText,
            HungerBefore = bodyState.Hunger,
            EnergyBefore = bodyState.Energy,
            MoodBefore = bodyState.Mood,
            TrustBefore = trustBefore,
            AttachmentBefore = attachBefore,
            ComfortBefore = comfortBefore,
            ArousalBefore = bodyState.Arousal,
            TensionBefore = tensionBefore,
            WasInNest = bodyState.IsInNest,
            CurrentGoalBefore = bodyState.CurrentGoal.ToString(),
            CurrentMoodBefore = bodyState.CurrentMood.ToString(),
            SecondsSinceLastInteraction = (DateTime.UtcNow - bodyState.LastInteraction).TotalSeconds,
            SoulReaction = intent.Type,
            ExpressionOutput = intent.Expression,
            IntendedBodyIntent = intent.Type,
            IntentIntensity = intent.Intensity,
            TrustDelta = _soul.Trust - trustBefore,
            AttachmentDelta = _soul.Attachment - attachBefore,
            ComfortDelta = _soul.Comfort - comfortBefore,
            TensionDelta = _soul.Tension - tensionBefore,
            ValenceDelta = interpretation.Valence,
            ShouldRemember = true,
            PredictedSalience = memory.Salience,
        };
        AddEpisode(episode);

        // 9. Immediate training (rule-based + neural)
        SoulTrainer.TrainOnEpisode(_soul, _seed, episode, _model, _dialogue, _tokenizer);

        _soul.TotalEpisodes++;
        if (interpretation.Valence > 0) _soul.TotalPositiveEvents++;
        if (interpretation.Valence < 0) _soul.TotalNegativeEvents++;

        return intent;
    }

    // ════════════════════════════════════════════════════════════
    // Dialogue — the soul speaks
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Generate a dialogue reply to user text.
    /// The soul's state shapes the response.
    /// </summary>
    public string GenerateDialogueReply(string userText, PetState bodyState)
    {
        // ── Layer 1: Neural generation (if model is warmed up enough) ──
        if (_dialogue != null && _model != null && IsModelWarmedUp)
        {
            var stateVec = SoulDialogue.BuildStateVector(_soul, _seed, bodyState);
            try
            {
                string reply = _dialogue.GenerateReply(userText, stateVec);
                if (!string.IsNullOrWhiteSpace(reply) && reply.Trim().Length >= 2)
                {
                    System.Diagnostics.Debug.WriteLine($"[Soul] Neural reply: {reply.Trim()}");
                    return reply.Trim();
                }
            }
            catch
            {
                // Neural generation failed — try next layer
            }
        }

        // ── Layer 2: Knowledge retrieval (find best matching taught answer) ──
        if (_knowledge != null && _knowledge.Count > 0 && !string.IsNullOrWhiteSpace(userText))
        {
            var match = FindBestKnowledgeMatch(userText);
            if (match != null)
            {
                System.Diagnostics.Debug.WriteLine($"[Soul] Knowledge match: Q=\"{match.Question}\" → A=\"{match.Answer}\"");
                return match.Answer;
            }
        }

        // ── Layer 3: Episode memory (remember what was said before) ──
        if (_episodes.Count > 0 && !string.IsNullOrWhiteSpace(userText))
        {
            var remembered = FindRelevantEpisodeReply(userText);
            if (remembered != null)
            {
                System.Diagnostics.Debug.WriteLine($"[Soul] Episode recall: {remembered}");
                return remembered;
            }
        }

        // ── Layer 4: Body-based fallback (miu~ based on mood) ──
        return GenerateBodyReply(bodyState);
    }

    /// <summary>
    /// Find the best matching knowledge entry for the user's input.
    /// Uses token overlap scoring — simple but effective for a taught knowledge base.
    /// Returns null if no good match found.
    /// </summary>
    private KnowledgeEntry? FindBestKnowledgeMatch(string userText)
    {
        if (_knowledge == null || _knowledge.Count == 0) return null;

        var inputWords = TokenizeForMatching(userText);
        if (inputWords.Count == 0) return null;

        KnowledgeEntry? best = null;
        double bestScore = 0;

        foreach (var entry in _knowledge)
        {
            if (string.IsNullOrEmpty(entry.Question) || string.IsNullOrEmpty(entry.Answer))
                continue;

            var questionWords = TokenizeForMatching(entry.Question);
            if (questionWords.Count == 0) continue;

            // Compute Jaccard-like similarity + exact substring bonus
            int overlap = inputWords.Count(w => questionWords.Contains(w));
            double jaccard = (double)overlap / (inputWords.Count + questionWords.Count - overlap);

            // Bonus for exact substring containment
            bool inputContainsQuestion = userText.Contains(entry.Question, StringComparison.OrdinalIgnoreCase);
            bool questionContainsInput = entry.Question.Contains(userText, StringComparison.OrdinalIgnoreCase);
            if (inputContainsQuestion || questionContainsInput)
                jaccard += 0.4;

            if (jaccard > bestScore)
            {
                bestScore = jaccard;
                best = entry;
            }
        }

        // Require a minimum match quality
        double threshold = 0.25;
        return bestScore >= threshold ? best : null;
    }

    /// <summary>
    /// Search past dialogue episodes for a relevant reply to reuse.
    /// Returns null if nothing relevant found.
    /// </summary>
    private string? FindRelevantEpisodeReply(string userText)
    {
        var inputWords = TokenizeForMatching(userText);
        if (inputWords.Count == 0) return null;

        string? bestReply = null;
        double bestScore = 0;

        // Search recent episodes that had dialogue
        var dialogueEpisodes = _episodes
            .Where(e => !string.IsNullOrEmpty(e.UserText) &&
                       (!string.IsNullOrEmpty(e.TargetReply) || !string.IsNullOrEmpty(e.DialogueReply)))
            .TakeLast(100);

        foreach (var ep in dialogueEpisodes)
        {
            var epWords = TokenizeForMatching(ep.UserText!);
            if (epWords.Count == 0) continue;

            int overlap = inputWords.Count(w => epWords.Contains(w));
            double jaccard = (double)overlap / (inputWords.Count + epWords.Count - overlap);

            // Prefer corrected replies (TargetReply) over auto-generated ones
            if (jaccard > bestScore && jaccard >= 0.35)
            {
                bestScore = jaccard;
                bestReply = ep.TargetReply ?? ep.DialogueReply;
            }
        }

        return bestReply;
    }

    /// <summary>
    /// Tokenize a string into lowercase words for matching.
    /// Works for any language — splits on whitespace and punctuation.
    /// For CJK text, each character becomes its own token.
    /// </summary>
    private static HashSet<string> TokenizeForMatching(string text)
    {
        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sb = new System.Text.StringBuilder();

        foreach (char c in text)
        {
            // CJK characters: each is its own "word"
            if (c >= 0x4E00 && c <= 0x9FFF ||  // CJK Unified
                c >= 0x3400 && c <= 0x4DBF ||  // CJK Extension A
                c >= 0xF900 && c <= 0xFAFF)    // CJK Compatibility
            {
                // Flush current word buffer
                if (sb.Length > 0)
                {
                    words.Add(sb.ToString().ToLowerInvariant());
                    sb.Clear();
                }
                words.Add(c.ToString());
            }
            else if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
            }
            else
            {
                // Whitespace/punctuation → flush word
                if (sb.Length > 0)
                {
                    words.Add(sb.ToString().ToLowerInvariant());
                    sb.Clear();
                }
            }
        }

        if (sb.Length > 0)
            words.Add(sb.ToString().ToLowerInvariant());

        return words;
    }

    private string GenerateBodyReply(PetState bodyState)
    {
        var mood = bodyState.CurrentMood;

        // Try learned expressions first
        if (_soul.LearnedExpressions.TryGetValue("talk", out var learned) && learned.Count > 0)
        {
            if (_rng.NextDouble() < 0.5)
                return learned[_rng.Next(learned.Count)];
        }

        // Mood-based cat sounds
        string[] lines = mood switch
        {
            MoodType.Happy => new[] { "miu~!", "miu miu!", "*purr purr*" },
            MoodType.Sad => new[] { "miu...", "...", "mm..." },
            MoodType.Hungry => new[] { "miu! miu!", "miuuu..." },
            MoodType.Sleepy => new[] { "mi...u...", "zzz..miu" },
            MoodType.Playful => new[] { "miu miu~!", "miu!" },
            MoodType.Lonely => new[] { "...miu?", "miu~" },
            MoodType.Anxious => new[] { "mi..miu?", "*fidget*" },
            _ => new[] { "miu~", "mrrp!", "miu" }
        };

        return lines[_rng.Next(lines.Length)];
    }

    // ════════════════════════════════════════════════════════════
    // Teaching — the user shapes the soul
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Teach the soul a question-answer pair directly.
    /// This becomes training data for the neural model.
    /// </summary>
    public void TeachKnowledge(string question, string answer, string? styleHint = null, string? topic = null)
    {
        if (string.IsNullOrWhiteSpace(question) && string.IsNullOrWhiteSpace(answer))
        {
            System.Diagnostics.Debug.WriteLine("[Soul] TeachKnowledge: empty question and answer, skipping");
            return;
        }

        var entry = new KnowledgeEntry
        {
            Question = question ?? "",
            Answer = answer ?? "",
            StyleHint = styleHint,
            Source = "direct",
            Topic = topic,
        };

        _knowledge ??= new List<KnowledgeEntry>();
        _knowledge.Add(entry);

        // Immediately train on this knowledge
        try
        {
            if (_model != null && _tokenizer != null)
            {
                var tokens = _tokenizer.PrepareDialogueSequence(question, answer);
                System.Diagnostics.Debug.WriteLine(
                    $"[Soul] TeachKnowledge: q={question?.Length ?? 0}chars, a={answer?.Length ?? 0}chars, tokens={tokens.Length}");

                if (tokens.Length >= 4)
                {
                    _model.ZeroGrad();
                    var stateVec = new double[StateDim];
                    stateVec[0] = _soul.Trust;
                    stateVec[1] = _soul.Attachment;
                    stateVec[2] = _soul.Comfort;
                    for (int i = 12; i < 19; i++) stateVec[i] = 0.5;

                    var forward = _model.ForwardSequence(tokens, stateVec);
                    var loss = _dialogue!.ComputeDialogueLoss(forward);
                    loss.Backward();
                    SoulTrainer.AdamStep(_model.Parameters(), _soul);
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("[Soul] TeachKnowledge: sequence too short to train");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Soul] TeachKnowledge training failed: {ex.Message}\n{ex.StackTrace}");
        }
    }

    /// <summary>
    /// Correct a reply: provide the question, current reply, and target reply.
    /// The soul learns to give the target reply instead.
    /// </summary>
    public void TeachReplyCorrection(string question, string currentReply, string targetReply, string? styleHint = null)
    {
        if (string.IsNullOrWhiteSpace(targetReply))
        {
            System.Diagnostics.Debug.WriteLine("[Soul] TeachReplyCorrection: empty target reply, skipping");
            return;
        }

        try
        {
            TeachKnowledge(question, targetReply, styleHint);

            var episode = new SoulEpisode
            {
                UserAction = "talk",
                UserText = question ?? "",
                DialogueReply = currentReply ?? "",
                TargetReply = targetReply,
                StyleHint = styleHint,
                TrustBefore = _soul.Trust,
                AttachmentBefore = _soul.Attachment,
                ComfortBefore = _soul.Comfort,
                TensionBefore = _soul.Tension,
                SoulReaction = "respondSoftly",
                ValenceDelta = 0.1,
                TrustDelta = 0.01,
            };
            AddEpisode(episode);

            if (_model != null && _tokenizer != null && _dialogue != null)
                SoulTrainer.TrainOnEpisode(_soul, _seed, episode, _model, _dialogue, _tokenizer);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Soul] TeachReplyCorrection failed: {ex.Message}\n{ex.StackTrace}");
        }
    }

    /// <summary>
    /// Mark a reply as good — reinforces this response pattern.
    /// </summary>
    public void ApproveReply(string question, string reply)
    {
        try
        {
            var episode = new SoulEpisode
            {
                UserAction = "talk",
                UserText = question ?? "",
                DialogueReply = reply ?? "",
                UserApproved = true,
                TrustBefore = _soul.Trust,
                AttachmentBefore = _soul.Attachment,
                ComfortBefore = _soul.Comfort,
                TensionBefore = _soul.Tension,
                SoulReaction = "respondSoftly",
                ValenceDelta = 0.3,
                TrustDelta = 0.02,
                AttachmentDelta = 0.01,
            };
            AddEpisode(episode);

            if (_model != null && _tokenizer != null && _dialogue != null)
                SoulTrainer.TrainOnEpisode(_soul, _seed, episode, _model, _dialogue, _tokenizer);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Soul] ApproveReply failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Import knowledge from text content (plain text or markdown).
    /// Parses into question-answer pairs or statement chunks.
    /// </summary>
    public int ImportKnowledge(string content, string? topic = null)
    {
        if (string.IsNullOrWhiteSpace(content))
            return 0;

        var entries = ParseKnowledgeFromText(content, topic);
        _knowledge ??= new List<KnowledgeEntry>();
        _knowledge.AddRange(entries);

        System.Diagnostics.Debug.WriteLine($"[Soul] ImportKnowledge: parsed {entries.Count} entries from {content.Length} chars");

        // Train on a few entries immediately
        int trainCount = Math.Min(entries.Count, 5);
        for (int i = 0; i < trainCount; i++)
        {
            try
            {
                if (_model != null && _tokenizer != null)
                {
                    var tokens = _tokenizer.PrepareDialogueSequence(entries[i].Question, entries[i].Answer);
                    if (tokens.Length >= 4)
                    {
                        _model.ZeroGrad();
                        var stateVec = new double[StateDim];
                        stateVec[0] = _soul.Trust;
                        var forward = _model.ForwardSequence(tokens, stateVec);
                        var loss = _dialogue!.ComputeDialogueLoss(forward);
                        loss.Backward();
                        SoulTrainer.AdamStep(_model.Parameters(), _soul);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Soul] ImportKnowledge training on entry {i} failed: {ex.Message}");
            }
        }

        return entries.Count;
    }

    private List<KnowledgeEntry> ParseKnowledgeFromText(string content, string? topic)
    {
        var entries = new List<KnowledgeEntry>();
        var lines = content.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;

            // Try to detect Q&A format: "Q: ... A: ..."
            if (line.StartsWith("Q:", StringComparison.OrdinalIgnoreCase) && i + 1 < lines.Length)
            {
                string q = line[2..].Trim();
                string a = lines[i + 1].TrimStart();
                if (a.StartsWith("A:", StringComparison.OrdinalIgnoreCase))
                    a = a[2..].Trim();

                entries.Add(new KnowledgeEntry
                {
                    Question = q,
                    Answer = a,
                    Source = "import",
                    Topic = topic,
                });
                i++; // skip the answer line
                continue;
            }

            // Otherwise, treat each paragraph/line as a statement
            // Create "what do you know about X?" → statement pairs
            if (line.Length > 10 && line.Length < 300)
            {
                // Use the first few words as the topic prompt
                var words = line.Split(' ');
                string prompt = string.Join(' ', words.Take(Math.Min(5, words.Length)));
                if (prompt.Length > 3)
                {
                    entries.Add(new KnowledgeEntry
                    {
                        Question = $"tell me about {prompt}",
                        Answer = line,
                        Source = "import",
                        Topic = topic,
                    });
                }
            }
        }

        return entries;
    }

    // ════════════════════════════════════════════════════════════
    // Sleep/Dream consolidation
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Run consolidation during sleep. Call when the creature sleeps.
    /// Returns the consolidation result.
    /// </summary>
    public ConsolidationResult? RunConsolidation()
    {
        if (_consolidation == null) return null;
        return _consolidation.Consolidate(_soul, _seed, _memories, _episodes, _knowledge);
    }

    /// <summary>
    /// Run a single consolidation step (for incremental during sleep ticks).
    /// </summary>
    public double RunConsolidationStep()
    {
        if (_consolidation == null) return -1;
        return _consolidation.ConsolidateStep(_soul, _seed, _episodes, _knowledge);
    }

    // ════════════════════════════════════════════════════════════
    // Intent generation — blended rule-based + neural
    // ════════════════════════════════════════════════════════════

    private SoulIntent GenerateIntent(string action, ActionInterpretation interp, PetState bodyState)
    {
        // Rule-based intent (always computed for stability)
        var ruleIntent = GenerateReactiveIntent(action, interp, bodyState);

        // If neural model is warmed up, blend with model prediction
        if (_model != null && IsModelWarmedUp && _soul.UseNeuralModel)
        {
            try
            {
                var stateVec = SoulDialogue.BuildStateVector(_soul, _seed, bodyState);
                var prefix = _tokenizer!.PrepareInferencePrefix(action);
                _model.ResetCache();
                Tensor hidden = null!;
                for (int i = 0; i < prefix.Length; i++)
                    hidden = _model.ForwardToken(prefix[i], i, stateVec, useCache: true);

                var intentLogits = _model.GetBodyIntentLogits(hidden);
                var intentProbs = Ops.Softmax(intentLogits);

                // Find the model's preferred intent
                int bestIdx = 0;
                for (int i = 1; i < NumIntents; i++)
                    if (intentProbs.Data[i] > intentProbs.Data[bestIdx])
                        bestIdx = i;

                string modelIntent = IndexToIntent(bestIdx);
                double modelConfidence = intentProbs.Data[bestIdx];

                // Blend: use model intent if confident enough, otherwise rule-based
                double blendThreshold = 0.3;
                if (modelConfidence > blendThreshold && _soul.TotalModelTrainSteps > NeuralModelWarmup * 2)
                {
                    ruleIntent.Type = modelIntent;
                }

                // Also get relationship deltas from model
                var relationDeltas = _model.GetRelationDeltas(hidden);
                // Gently blend model's relationship predictions with rule-based
                double modelWeight = Math.Min(0.3, _soul.TotalModelTrainSteps / 1000.0);
                _soul.Trust = Math.Clamp(_soul.Trust + relationDeltas.Data[0] * 0.1 * modelWeight, 0.0, 1.0);
                _soul.Attachment = Math.Clamp(_soul.Attachment + relationDeltas.Data[1] * 0.1 * modelWeight, 0.0, 1.0);
            }
            catch
            {
                // Neural model failed — use rule-based only
            }
        }

        // Try to generate a dialogue expression
        string? expression = ruleIntent.Expression;
        if (expression == null && _dialogue != null && IsModelWarmedUp)
        {
            expression = _dialogue.GenerateExpression(action, SoulDialogue.BuildStateVector(_soul, _seed, bodyState));
        }
        if (expression == null)
            expression = TryGenerateExpression(action, interp, bodyState);

        ruleIntent.Expression = expression;
        return ruleIntent;
    }

    // ════════════════════════════════════════════════════════════
    // Rule-based intent generation (preserved from v0.3)
    // ════════════════════════════════════════════════════════════

    private SoulIntent GenerateReactiveIntent(
        string action, ActionInterpretation interp, PetState bodyState)
    {
        string[] possibleResponses = { "approach", "retreat", "stay", "seekComfort", "observe", "express", "respondSoftly" };
        var responseScores = new Dictionary<string, double>();

        foreach (var resp in possibleResponses)
        {
            string key = $"{action}:{resp}";
            double learned = _soul.ResponseWeights.GetValueOrDefault(key, 0.0);
            responseScores[resp] = learned;
        }

        if (!interp.IsSafe)
        {
            responseScores["retreat"] += 0.5 + _seed.Nervousness * 0.3;
            responseScores["seekComfort"] += 0.3 + _seed.NestAffinity * 0.3;
            if (_soul.Trust > 0.5)
            {
                responseScores["retreat"] -= 0.2;
                responseScores["stay"] += 0.2;
            }
        }
        else
        {
            responseScores["approach"] += _seed.ApproachTendency * 0.3 + _soul.Trust * 0.2;
            responseScores["stay"] += 0.2;
            responseScores["express"] += _seed.Expressiveness * 0.3;

            if (action is "feed" or "pet")
            {
                responseScores["approach"] += 0.2;
                responseScores["respondSoftly"] += 0.3;
            }
            if (action == "play")
            {
                responseScores["approach"] += 0.3;
                responseScores["express"] += 0.2;
            }
            if (action == "call")
            {
                responseScores["approach"] += _soul.Attachment * 0.4;
                responseScores["observe"] += (1.0 - _soul.Attachment) * 0.2;
            }
        }

        foreach (var key in responseScores.Keys.ToList())
        {
            if (key is not "retreat" and not "seekComfort")
                responseScores[key] *= (0.5 + _soul.Willingness * 0.5);
        }

        foreach (var key in responseScores.Keys.ToList())
            responseScores[key] += (_rng.NextDouble() - 0.5) * 0.1;

        string bestResponse = responseScores.OrderByDescending(kv => kv.Value).First().Key;

        return new SoulIntent
        {
            Type = bestResponse,
            Intensity = Math.Clamp(Math.Abs(interp.Valence) * 0.5 + _soul.Willingness * 0.3 + 0.2, 0.1, 1.0),
            DurationHint = 3.0 + _rng.NextDouble() * 5.0,
            EmotionalTone = interp.Valence,
        };
    }

    private SoulIntent GeneratePassiveIntent(PetState bodyState)
    {
        double nestPull = _seed.NestAffinity * 0.3 + (1.0 - _soul.Comfort) * 0.3;
        double roamPull = _soul.RoamPreference * 0.3 + _seed.Curiosity * 0.2;
        double sociaPull = _soul.Attachment * 0.3;

        if (_soul.Tension > 0.5)
            return new SoulIntent
            {
                Type = "seekComfort", Intensity = _soul.Tension * 0.6,
                DurationHint = 5.0 + _rng.NextDouble() * 10.0,
                EmotionalTone = -_soul.Tension * 0.5,
            };

        if (bodyState.IsInNest && _soul.Comfort > 0.6)
            return new SoulIntent
            {
                Type = "stay", Intensity = 0.3,
                DurationHint = 5.0 + _rng.NextDouble() * 10.0,
                EmotionalTone = _soul.Comfort * 0.3,
            };

        if (nestPull > roamPull && nestPull > sociaPull && !bodyState.IsInNest)
            return new SoulIntent
            {
                Type = "seekComfort", Intensity = nestPull,
                DurationHint = 8.0, EmotionalTone = 0.0,
            };

        if (sociaPull > roamPull)
            return new SoulIntent
            {
                Type = "approach", Intensity = sociaPull * 0.5,
                DurationHint = 5.0, EmotionalTone = 0.1,
            };

        return new SoulIntent
        {
            Type = "idle", Intensity = 0.2,
            DurationHint = 5.0 + _rng.NextDouble() * 5.0,
            EmotionalTone = _soul.EmotionalValence * 0.3,
        };
    }

    // ════════════════════════════════════════════════════════════
    // Action interpretation (preserved from v0.3)
    // ════════════════════════════════════════════════════════════

    private ActionInterpretation InterpretAction(string action, PetState bodyState)
    {
        string context = DeriveContext(bodyState);
        string key = $"{action}:{context}";
        double learnedValence = _soul.ActionWeights.GetValueOrDefault(key, 0.0);

        return action switch
        {
            "feed" => new ActionInterpretation
            {
                Valence = 0.5 + learnedValence * 0.2, TrustChange = 0.02,
                AttachmentChange = 0.03, ComfortChange = 0.05, TensionChange = -0.02, IsSafe = true,
            },
            "pet" => InterpretPet(bodyState, learnedValence),
            "play" => new ActionInterpretation
            {
                Valence = 0.5 + learnedValence * 0.2, TrustChange = 0.02,
                AttachmentChange = 0.04, TensionChange = -0.03, IsSafe = true,
            },
            "call" => new ActionInterpretation
            {
                Valence = 0.3 + learnedValence * 0.2, TrustChange = 0.01,
                AttachmentChange = 0.03, IsSafe = true,
            },
            "talk" => new ActionInterpretation
            {
                Valence = 0.2 + learnedValence * 0.2, TrustChange = 0.01,
                AttachmentChange = 0.02, ComfortChange = 0.02, TensionChange = -0.01, IsSafe = true,
            },
            "scare" => new ActionInterpretation
            {
                Valence = -0.5 + learnedValence * 0.1,
                TrustChange = -0.04 * (1.0 + _seed.Nervousness),
                AttachmentChange = -0.02, ComfortChange = -0.1, TensionChange = 0.15, IsSafe = false,
            },
            "return" => new ActionInterpretation
            {
                Valence = 0.2 + learnedValence * 0.1, TrustChange = 0.01,
                AttachmentChange = 0.01, ComfortChange = 0.1, TensionChange = -0.05, IsSafe = true,
            },
            "memo" => new ActionInterpretation
            {
                Valence = 0.2, TrustChange = 0.01, AttachmentChange = 0.02,
                ComfortChange = 0.02, IsSafe = true,
            },
            "drag" => new ActionInterpretation
            {
                Valence = -0.05 + learnedValence * 0.1, TrustChange = -0.005,
                AttachmentChange = 0.01, ComfortChange = -0.03, TensionChange = 0.03,
                IsSafe = _soul.Trust > 0.3,
            },
            _ => new ActionInterpretation { Valence = 0.0, IsSafe = true }
        };
    }

    private ActionInterpretation InterpretPet(PetState bodyState, double learnedValence)
    {
        if (_soul.Trust < 0.15 || (_soul.Tension > 0.7 && _soul.Trust < 0.3))
            return new ActionInterpretation
            {
                Valence = -0.2 + learnedValence * 0.1, TrustChange = -0.01,
                ComfortChange = -0.05, TensionChange = 0.1, IsSafe = false,
            };

        double trustBonus = _soul.Trust * 0.3;
        return new ActionInterpretation
        {
            Valence = 0.6 + trustBonus + learnedValence * 0.2,
            TrustChange = 0.03 * _seed.BondingSpeed * 2.0,
            AttachmentChange = 0.05 * _seed.BondingSpeed * 2.0,
            ComfortChange = 0.1, TensionChange = -0.05, IsSafe = true,
        };
    }

    // ════════════════════════════════════════════════════════════
    // Relationship, memory, expression (preserved from v0.3)
    // ════════════════════════════════════════════════════════════

    private void ApplyRelationshipUpdate(ActionInterpretation interp)
    {
        _soul.Trust = Math.Clamp(_soul.Trust + interp.TrustChange, 0.0, 1.0);
        _soul.Attachment = Math.Clamp(_soul.Attachment + interp.AttachmentChange, 0.0, 1.0);
        _soul.Comfort = Math.Clamp(_soul.Comfort + interp.ComfortChange, 0.0, 1.0);
        _soul.Tension = Math.Clamp(_soul.Tension + interp.TensionChange, 0.0, 1.0);

        double targetWillingness = (_soul.Trust * 0.4 + _soul.Attachment * 0.3 +
                                     _soul.Comfort * 0.2 + (1.0 - _soul.Tension) * 0.1);
        _soul.Willingness += (targetWillingness - _soul.Willingness) * 0.1;
        _soul.Willingness = Math.Clamp(_soul.Willingness, 0.0, 1.0);

        if (!interp.IsSafe)
            _soul.Repairability = Math.Clamp(_soul.Repairability - 0.02, 0.1, 1.0);
        else if (interp.Valence > 0.3)
            _soul.Repairability = Math.Clamp(_soul.Repairability + 0.005, 0.1, 1.0);

        double alpha = 0.2;
        _soul.EmotionalValence = _soul.EmotionalValence * (1.0 - alpha) + interp.Valence * alpha;
        _soul.EmotionalValence = Math.Clamp(_soul.EmotionalValence, -1.0, 1.0);
    }

    private SoulMemoryEntry FormMemory(string action, ActionInterpretation interp, PetState bodyState)
    {
        double salience = Math.Abs(interp.Valence) * 0.6 + 0.2;
        if (!interp.IsSafe) salience = Math.Max(salience, 0.7);

        string location = bodyState.IsInNest ? "at nest" : "outside";
        string feeling = interp.Valence > 0.3 ? "felt warm" :
                        interp.Valence < -0.2 ? "felt uneasy" : "felt neutral";

        return new SoulMemoryEntry
        {
            Category = "interaction", Tag = action,
            Summary = $"{action} {location}, {feeling}",
            Valence = interp.Valence,
            Salience = Math.Clamp(salience, 0.1, 1.0),
            TrustAtTime = _soul.Trust, AttachmentAtTime = _soul.Attachment,
        };
    }

    private void AddMemory(SoulMemoryEntry memory)
    {
        var existing = _memories.FindLast(m =>
            m.Tag == memory.Tag && (DateTime.UtcNow - m.Timestamp).TotalMinutes < 5);

        if (existing != null)
        {
            existing.ReinforceCount++;
            existing.Salience = Math.Min(1.0, existing.Salience + 0.1);
            existing.Valence = (existing.Valence + memory.Valence) / 2.0;
            existing.Timestamp = DateTime.UtcNow;
        }
        else
        {
            _memories.Add(memory);
            while (_memories.Count > MaxMemories)
            {
                int lowestIdx = 0;
                for (int i = 1; i < _memories.Count; i++)
                    if (_memories[i].Salience < _memories[lowestIdx].Salience) lowestIdx = i;
                _memories.RemoveAt(lowestIdx);
            }
        }
    }

    private void AddEpisode(SoulEpisode episode)
    {
        _episodes.Add(episode);
        while (_episodes.Count > MaxEpisodes)
            _episodes.RemoveAt(0);
    }

    private string? TryGenerateExpression(string action, ActionInterpretation interp, PetState bodyState)
    {
        double expressChance = _seed.Expressiveness * 0.5 + _soul.Willingness * 0.3;
        if (_rng.NextDouble() > expressChance) return null;

        if (_soul.LearnedExpressions.TryGetValue(action, out var learned) && learned.Count > 0)
            if (_rng.NextDouble() < 0.4)
                return learned[_rng.Next(learned.Count)];

        return null;
    }

    private void LearnPhrase(string phrase)
    {
        if (string.IsNullOrWhiteSpace(phrase) || phrase.Length > 40) return;

        string normalized = phrase.ToLowerInvariant().Trim();
        _soul.UserPhraseHistory.TryGetValue(normalized, out int count);
        _soul.UserPhraseHistory[normalized] = count + 1;

        if (count + 1 >= 3)
        {
            if (!_soul.LearnedExpressions.ContainsKey("talk"))
                _soul.LearnedExpressions["talk"] = new List<string>();
            var talkExprs = _soul.LearnedExpressions["talk"];
            if (!talkExprs.Contains(normalized) && talkExprs.Count < 20)
                talkExprs.Add(normalized);

            if (count + 1 >= 5)
            {
                if (!_soul.LearnedExpressions.ContainsKey("general"))
                    _soul.LearnedExpressions["general"] = new List<string>();
                var genExprs = _soul.LearnedExpressions["general"];
                if (!genExprs.Contains(normalized) && genExprs.Count < 15)
                    genExprs.Add(normalized);
            }
        }
    }

    private void DecayMemorySalience()
    {
        foreach (var mem in _memories)
        {
            double age = (DateTime.UtcNow - mem.Timestamp).TotalHours;
            double decay = 0.01 * (1.0 + age * 0.1);
            mem.Salience = Math.Clamp(mem.Salience - decay, 0.05, 1.0);
        }
    }

    private string DeriveContext(PetState bodyState)
    {
        if (bodyState.IsAsleep) return "sleeping";
        if (bodyState.IsEating) return "eating";
        if (bodyState.IsInNest) return "nested";
        if (bodyState.Hunger > 0.7) return "hungry";
        if (bodyState.Energy < 0.3) return "tired";
        if (bodyState.CurrentMood == MoodType.Playful) return "playful";
        if (bodyState.CurrentMood == MoodType.Sad) return "sad";
        if (bodyState.CurrentMood == MoodType.Anxious) return "anxious";
        return "calm";
    }

    public void SyncToBodyState(PetState bodyState)
    {
        bodyState.Trust = _soul.Trust;
        bodyState.Attachment = _soul.Attachment;
        bodyState.Comfort = _soul.Comfort;
    }

    internal class ActionInterpretation
    {
        public double Valence { get; set; }
        public double TrustChange { get; set; }
        public double AttachmentChange { get; set; }
        public double ComfortChange { get; set; }
        public double TensionChange { get; set; }
        public bool IsSafe { get; set; } = true;
    }
}
