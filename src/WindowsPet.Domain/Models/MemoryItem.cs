using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

public class MemoryItem
{
    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; }

    [JsonPropertyName("eventType")]
    public string EventType { get; set; } = string.Empty;

    [JsonPropertyName("detail")]
    public string Detail { get; set; } = string.Empty;

    [JsonPropertyName("emotionalValence")]
    public double EmotionalValence { get; set; }
}
