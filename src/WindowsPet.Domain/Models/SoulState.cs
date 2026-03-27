using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

/// <summary>
/// The current learned state of the soul. This evolves over time
/// through interaction episodes and local training.
/// </summary>
public class SoulState
{
    // ── Relationship state (learned through interaction) ──

    [JsonPropertyName("trust")]
    public double Trust { get; set; } = 0.3;

    [JsonPropertyName("attachment")]
    public double Attachment { get; set; } = 0.1;

    [JsonPropertyName("comfort")]
    public double Comfort { get; set; } = 0.5;

    [JsonPropertyName("tension")]
    public double Tension { get; set; } = 0.1;

    /// <summary>How willing the soul is to respond to user actions.</summary>
    [JsonPropertyName("willingness")]
    public double Willingness { get; set; } = 0.5;

    /// <summary>How repairable the relationship is after negative events (degrades with repeated harm).</summary>
    [JsonPropertyName("repairability")]
    public double Repairability { get; set; } = 0.9;

    // ── Body-usage preferences (learned over time) ──

    /// <summary>Prefer approaching directly (1.0) vs hesitating first (0.0).</summary>
    [JsonPropertyName("directApproach")]
    public double DirectApproach { get; set; } = 0.5;

    /// <summary>Prefer roaming (1.0) vs staying near nest (0.0).</summary>
    [JsonPropertyName("roamPreference")]
    public double RoamPreference { get; set; } = 0.5;

    /// <summary>Prefer following user briefly (1.0) vs staying independent (0.0).</summary>
    [JsonPropertyName("followPreference")]
    public double FollowPreference { get; set; } = 0.3;

    /// <summary>Prefer using motion (1.0) vs staying still and using sound (0.0).</summary>
    [JsonPropertyName("motionPreference")]
    public double MotionPreference { get; set; } = 0.5;

    /// <summary>Return to nest quickly (1.0) vs stay exposed longer (0.0).</summary>
    [JsonPropertyName("nestReturnSpeed")]
    public double NestReturnSpeed { get; set; } = 0.5;

    // ── Expression learning ──

    /// <summary>Learned short expressions the soul uses. Key = context tag, Value = list of phrases.</summary>
    [JsonPropertyName("learnedExpressions")]
    public Dictionary<string, List<string>> LearnedExpressions { get; set; } = new();

    /// <summary>Phrases the user has repeated — candidates for learning.</summary>
    [JsonPropertyName("userPhraseHistory")]
    public Dictionary<string, int> UserPhraseHistory { get; set; } = new();

    // ── Internal tracking ──

    [JsonPropertyName("totalEpisodes")]
    public int TotalEpisodes { get; set; }

    [JsonPropertyName("totalPositiveEvents")]
    public int TotalPositiveEvents { get; set; }

    [JsonPropertyName("totalNegativeEvents")]
    public int TotalNegativeEvents { get; set; }

    [JsonPropertyName("lastTrainedAt")]
    public DateTime LastTrainedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Current emotional valence of the soul (-1.0 to 1.0). Smoothed over recent episodes.</summary>
    [JsonPropertyName("emotionalValence")]
    public double EmotionalValence { get; set; } = 0.0;

    // ── Feature weights for the rule-based fallback model ──
    // These remain as a fallback and for compatibility.
    // The neural model (SoulNetwork) is the primary learning system.

    /// <summary>
    /// Weights mapping (action, context) pairs to valence outcomes.
    /// Key format: "action:context" (e.g., "feed:hungry", "pet:calm", "scare:any").
    /// Value: learned valence association (-1.0 to 1.0).
    /// </summary>
    [JsonPropertyName("actionWeights")]
    public Dictionary<string, double> ActionWeights { get; set; } = new();

    /// <summary>
    /// Weights mapping action types to preferred body responses.
    /// Key format: "action:bodyResponse" (e.g., "pet:approach", "scare:retreat").
    /// Value: learned preference strength (0.0 to 1.0).
    /// </summary>
    [JsonPropertyName("responseWeights")]
    public Dictionary<string, double> ResponseWeights { get; set; } = new();

    // ── Neural model training state (Adam optimizer) ──

    /// <summary>Adam optimizer step counter for the neural model.</summary>
    [JsonPropertyName("adamStep")]
    public int AdamStep { get; set; }

    /// <summary>Number of sleep/dream consolidation cycles completed.</summary>
    [JsonPropertyName("consolidationCount")]
    public int ConsolidationCount { get; set; }

    [JsonPropertyName("lastConsolidatedAt")]
    public DateTime LastConsolidatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Total neural model training steps completed.</summary>
    [JsonPropertyName("totalModelTrainSteps")]
    public int TotalModelTrainSteps { get; set; }

    /// <summary>Running average loss from neural model training.</summary>
    [JsonPropertyName("averageTrainLoss")]
    public double AverageTrainLoss { get; set; } = 10.0;

    /// <summary>Whether the neural model is active (vs rule-based fallback).</summary>
    [JsonPropertyName("useNeuralModel")]
    public bool UseNeuralModel { get; set; } = true;

    public static SoulState CreateDefault()
    {
        return new SoulState();
    }
}
