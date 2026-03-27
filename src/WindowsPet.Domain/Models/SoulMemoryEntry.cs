using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

/// <summary>
/// A rich memory entry for the soul — captures the emotional significance
/// of an experience, not just what happened.
/// </summary>
public class SoulMemoryEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];

    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>What kind of memory: "interaction", "environment", "internal", "milestone".</summary>
    [JsonPropertyName("category")]
    public string Category { get; set; } = "interaction";

    /// <summary>Brief tag: "fed", "petted", "scared", "played", "talked", "rested", "explored".</summary>
    [JsonPropertyName("tag")]
    public string Tag { get; set; } = string.Empty;

    /// <summary>Short natural description of what happened.</summary>
    [JsonPropertyName("summary")]
    public string Summary { get; set; } = string.Empty;

    /// <summary>Emotional valence at time of memory (-1.0 to 1.0).</summary>
    [JsonPropertyName("valence")]
    public double Valence { get; set; }

    /// <summary>How important this memory is (0.0–1.0). Decays over time unless reinforced.</summary>
    [JsonPropertyName("salience")]
    public double Salience { get; set; } = 0.5;

    /// <summary>How many times this type of memory has been reinforced.</summary>
    [JsonPropertyName("reinforceCount")]
    public int ReinforceCount { get; set; } = 1;

    /// <summary>Relationship state snapshot at time of memory.</summary>
    [JsonPropertyName("trustAtTime")]
    public double TrustAtTime { get; set; }

    [JsonPropertyName("attachmentAtTime")]
    public double AttachmentAtTime { get; set; }
}
