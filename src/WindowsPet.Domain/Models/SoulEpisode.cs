using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

/// <summary>
/// A complete interaction episode — the fundamental training data unit.
/// Each user interaction becomes an episode that the soul learns from.
/// </summary>
public class SoulEpisode
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];

    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    // ── What happened ──

    /// <summary>The user action that triggered this episode: "feed", "pet", "play", "scare", "call", "talk", "return", "memo", "drag".</summary>
    [JsonPropertyName("userAction")]
    public string UserAction { get; set; } = string.Empty;

    /// <summary>Optional user text input (from Talk or memo).</summary>
    [JsonPropertyName("userText")]
    public string? UserText { get; set; }

    // ── Internal state at time of episode ──

    [JsonPropertyName("hungerBefore")]
    public double HungerBefore { get; set; }

    [JsonPropertyName("energyBefore")]
    public double EnergyBefore { get; set; }

    [JsonPropertyName("moodBefore")]
    public double MoodBefore { get; set; }

    [JsonPropertyName("trustBefore")]
    public double TrustBefore { get; set; }

    [JsonPropertyName("attachmentBefore")]
    public double AttachmentBefore { get; set; }

    [JsonPropertyName("comfortBefore")]
    public double ComfortBefore { get; set; }

    [JsonPropertyName("arousalBefore")]
    public double ArousalBefore { get; set; }

    [JsonPropertyName("tensionBefore")]
    public double TensionBefore { get; set; }

    // ── Context ──

    [JsonPropertyName("wasInNest")]
    public bool WasInNest { get; set; }

    [JsonPropertyName("currentGoalBefore")]
    public string CurrentGoalBefore { get; set; } = string.Empty;

    [JsonPropertyName("currentMoodBefore")]
    public string CurrentMoodBefore { get; set; } = string.Empty;

    /// <summary>Seconds since last interaction before this one.</summary>
    [JsonPropertyName("secondsSinceLastInteraction")]
    public double SecondsSinceLastInteraction { get; set; }

    // ── Result ──

    /// <summary>The soul's chosen reaction/intent: "approach", "retreat", "stay", "comfort", "observe", "express".</summary>
    [JsonPropertyName("soulReaction")]
    public string SoulReaction { get; set; } = string.Empty;

    /// <summary>Expression/utterance produced, if any.</summary>
    [JsonPropertyName("expressionOutput")]
    public string? ExpressionOutput { get; set; }

    // ── Outcome deltas ──

    [JsonPropertyName("trustDelta")]
    public double TrustDelta { get; set; }

    [JsonPropertyName("attachmentDelta")]
    public double AttachmentDelta { get; set; }

    [JsonPropertyName("comfortDelta")]
    public double ComfortDelta { get; set; }

    [JsonPropertyName("tensionDelta")]
    public double TensionDelta { get; set; }

    [JsonPropertyName("valenceDelta")]
    public double ValenceDelta { get; set; }

    // ── Dialogue fields ──

    /// <summary>The soul's dialogue reply, if any.</summary>
    [JsonPropertyName("dialogueReply")]
    public string? DialogueReply { get; set; }

    /// <summary>User-provided target reply (for teach-this-reply corrections).</summary>
    [JsonPropertyName("targetReply")]
    public string? TargetReply { get; set; }

    /// <summary>Whether the user marked this reply as "good".</summary>
    [JsonPropertyName("userApproved")]
    public bool UserApproved { get; set; }

    /// <summary>Optional style hint from teaching.</summary>
    [JsonPropertyName("styleHint")]
    public string? StyleHint { get; set; }

    // ── Body intent ──

    /// <summary>The intended body behavior from the soul model.</summary>
    [JsonPropertyName("intendedBodyIntent")]
    public string? IntendedBodyIntent { get; set; }

    /// <summary>Intensity of the body intent (0-1).</summary>
    [JsonPropertyName("intentIntensity")]
    public double IntentIntensity { get; set; }

    // ── Memory decision ──

    /// <summary>Whether the model decided to remember this episode.</summary>
    [JsonPropertyName("shouldRemember")]
    public bool ShouldRemember { get; set; } = true;

    /// <summary>Model's predicted salience for this memory.</summary>
    [JsonPropertyName("predictedSalience")]
    public double PredictedSalience { get; set; } = 0.5;

    // ── Training metadata ──

    /// <summary>Whether this episode has been consumed by the rule-based trainer.</summary>
    [JsonPropertyName("trained")]
    public bool Trained { get; set; }

    /// <summary>Whether this episode has been consumed by the neural model trainer.</summary>
    [JsonPropertyName("modelTrained")]
    public bool ModelTrained { get; set; }
}
