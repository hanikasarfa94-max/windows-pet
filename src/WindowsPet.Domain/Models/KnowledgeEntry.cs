using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

/// <summary>
/// A piece of knowledge taught to the soul.
/// Each entry is a question-answer pair that becomes training data.
///
/// The user teaches the creature by providing knowledge:
///   - Direct teaching through dialogue ("teach: what is X? → Y")
///   - Correcting replies ("teach this reply")
///   - Importing text files (parsed into Q&A chunks)
///
/// Over time, the soul learns to answer questions and
/// explain topics in its own emerging style.
/// </summary>
public class KnowledgeEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];

    [JsonPropertyName("question")]
    public string Question { get; set; } = string.Empty;

    [JsonPropertyName("answer")]
    public string Answer { get; set; } = string.Empty;

    /// <summary>Optional style hint (e.g., "explain simply", "be poetic").</summary>
    [JsonPropertyName("styleHint")]
    public string? StyleHint { get; set; }

    /// <summary>Source of this knowledge: "direct", "correction", "import".</summary>
    [JsonPropertyName("source")]
    public string Source { get; set; } = "direct";

    /// <summary>How many times this entry has been used in training.</summary>
    [JsonPropertyName("trainCount")]
    public int TrainCount { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Optional category/topic tag.</summary>
    [JsonPropertyName("topic")]
    public string? Topic { get; set; }
}
