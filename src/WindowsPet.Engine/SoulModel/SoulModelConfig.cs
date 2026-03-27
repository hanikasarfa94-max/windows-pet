namespace WindowsPet.Engine.SoulModel;

/// <summary>
/// Hyperparameters for the soul's neural network.
/// Small enough to train locally in pure C#.
/// Large enough to learn real patterns from interaction.
///
/// Total parameters ≈ 35-40K — fits in <300KB on disk.
/// Forward pass for one token ≈ 0.5ms in pure C#.
/// Full dialogue generation (50 tokens) ≈ 25ms.
/// One training step (forward + backward) ≈ 5-20ms.
/// </summary>
public static class SoulModelConfig
{
    // ── Network dimensions ────────────────────────────────────

    /// <summary>Embedding dimension (width of the network).</summary>
    public const int NEmbedding = 32;

    /// <summary>Number of attention heads.</summary>
    public const int NHead = 4;

    /// <summary>Dimension per attention head.</summary>
    public const int HeadDim = NEmbedding / NHead; // 8

    /// <summary>Number of transformer layers.</summary>
    public const int NLayer = 2;

    /// <summary>MLP hidden dimension (4x embedding).</summary>
    public const int MLPHidden = NEmbedding * 4; // 128

    /// <summary>Maximum context length for dialogue.</summary>
    public const int BlockSize = 128;

    // ── Vocabulary ────────────────────────────────────────────

    /// <summary>Vocab size: 256 byte values + 5 special tokens = 261.
    /// UTF-8 byte-level tokenizer: every byte 0x00-0xFF maps to tokens 5-260.
    /// Supports Chinese, emoji, and any Unicode text.</summary>
    public const int VocabSize = 261;

    /// <summary>Old vocab size used by ASCII-only tokenizer (for checkpoint migration).</summary>
    public const int OldVocabSize = 100;

    // Special token IDs
    public const int PAD = 0;
    public const int BOS = 1;
    public const int EOS = 2;
    public const int SEP = 3;   // separates context from response
    public const int STATE = 4; // marks injected soul state
    public const int FirstByteToken = 5; // byte 0x00 maps to token 5

    // Keep old constant for backward compatibility during migration
    [Obsolete("Use FirstByteToken instead")]
    public const int FirstCharToken = 5;

    // ── Soul state encoding ───────────────────────────────────

    /// <summary>
    /// Number of scalar features encoding the soul + body state.
    /// These get projected into embedding space.
    ///
    /// Layout:
    ///   [0]  trust          [1]  attachment     [2]  comfort
    ///   [3]  tension        [4]  willingness    [5]  emotionalValence
    ///   [6]  hunger         [7]  energy         [8]  mood
    ///   [9]  boredom        [10] arousal        [11] isInNest (0/1)
    ///   [12] approachTend   [13] nervousness    [14] curiosity
    ///   [15] bondingSpeed   [16] expressiveness [17] resilience
    ///   [18] nestAffinity   [19] directApproach [20] roamPreference
    ///   [21] followPref     [22] motionPref     [23] nestReturnSpeed
    ///   [24] repairability  [25] secsSinceIntr  [26] hourOfDay
    ///   [27] positiveRatio  [28] recentValence  [29] (reserved)
    /// </summary>
    public const int StateDim = 30;

    // ── Output head dimensions ────────────────────────────────

    /// <summary>Number of body intent types.</summary>
    public const int NumIntents = 11;
    // approach=0, retreat=1, stay=2, seekComfort=3, observe=4,
    // express=5, followBriefly=6, remainDistant=7, guardNote=8,
    // respondSoftly=9, idle=10

    /// <summary>Number of relationship delta outputs.</summary>
    public const int NumRelationOutputs = 6;
    // trust, attachment, comfort, tension, willingness, repairability

    /// <summary>Number of memory decision outputs.</summary>
    public const int NumMemoryOutputs = 3;
    // shouldRemember (sigmoid), salience (sigmoid), valence (tanh)

    // ── Training ──────────────────────────────────────────────

    /// <summary>Parameter initialization standard deviation.</summary>
    public const double InitStd = 0.08;

    /// <summary>Default learning rate.</summary>
    public const double DefaultLR = 0.005;

    /// <summary>Adam beta1.</summary>
    public const double Beta1 = 0.9;

    /// <summary>Adam beta2.</summary>
    public const double Beta2 = 0.99;

    /// <summary>Adam epsilon.</summary>
    public const double AdamEps = 1e-8;

    /// <summary>Learning rate for dialogue head (can be different).</summary>
    public const double DialogueLR = 0.008;

    /// <summary>Learning rate for relationship head.</summary>
    public const double RelationLR = 0.003;

    /// <summary>Max gradient norm for clipping.</summary>
    public const double MaxGradNorm = 1.0;

    // ── Sleep/Consolidation ───────────────────────────────────

    /// <summary>Number of training steps per consolidation cycle.</summary>
    public const int ConsolidationSteps = 50;

    /// <summary>Fraction of episodes to replay during consolidation.</summary>
    public const double ReplayFraction = 0.3;

    // ── Intent type mapping ───────────────────────────────────

    public static readonly string[] IntentTypes =
    {
        "approach", "retreat", "stay", "seekComfort", "observe",
        "express", "followBriefly", "remainDistant", "guardNote",
        "respondSoftly", "idle"
    };

    public static int IntentToIndex(string intent)
    {
        for (int i = 0; i < IntentTypes.Length; i++)
            if (IntentTypes[i] == intent) return i;
        return 10; // idle
    }

    public static string IndexToIntent(int index)
        => index >= 0 && index < IntentTypes.Length ? IntentTypes[index] : "idle";
}
