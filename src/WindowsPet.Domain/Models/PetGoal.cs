using System.Text.Json.Serialization;
using WindowsPet.Domain.Enums;

namespace WindowsPet.Domain.Models;

public class PetGoal
{
    [JsonPropertyName("type")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public GoalType Type { get; set; }

    [JsonPropertyName("priority")]
    public double Priority { get; set; }

    [JsonPropertyName("duration")]
    public double Duration { get; set; }

    [JsonPropertyName("elapsedTime")]
    public double ElapsedTime { get; set; }

    [JsonIgnore]
    public bool IsComplete => ElapsedTime >= Duration;

    [JsonPropertyName("reason")]
    public string? Reason { get; set; }
}
