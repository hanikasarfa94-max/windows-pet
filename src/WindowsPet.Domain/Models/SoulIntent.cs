using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

/// <summary>
/// Abstract intent output from the soul to the body layer.
/// The soul never directly controls animation frames — it only
/// expresses what it wants in abstract terms.
/// </summary>
public class SoulIntent
{
    /// <summary>
    /// The primary intent type:
    /// "approach" — move toward user / interaction source
    /// "retreat" — move away, return to nest
    /// "stay" — remain where you are
    /// "seekComfort" — go to nest for safety
    /// "observe" — stay still, watch
    /// "express" — produce an utterance
    /// "followBriefly" — follow user for a short time
    /// "remainDistant" — keep distance
    /// "guardNote" — stay near nest with memo
    /// "respondSoftly" — gentle, low-energy response
    /// "idle" — no particular desire
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = "idle";

    /// <summary>How strongly the soul wants this (0.0–1.0). Higher = more insistent.</summary>
    [JsonPropertyName("intensity")]
    public double Intensity { get; set; } = 0.5;

    /// <summary>Optional expression/utterance the soul wants to produce.</summary>
    [JsonPropertyName("expression")]
    public string? Expression { get; set; }

    /// <summary>Suggested duration in seconds (body can interpret freely).</summary>
    [JsonPropertyName("durationHint")]
    public double DurationHint { get; set; } = 5.0;

    /// <summary>How the soul feels about this intent (-1.0 to 1.0).</summary>
    [JsonPropertyName("emotionalTone")]
    public double EmotionalTone { get; set; } = 0.0;

    /// <summary>When this intent was generated.</summary>
    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Whether this intent has been consumed by the body.</summary>
    [JsonPropertyName("consumed")]
    public bool Consumed { get; set; }
}
