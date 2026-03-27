using System.Text.Json.Serialization;
using WindowsPet.Domain.Enums;

namespace WindowsPet.Domain.Models;

public class PetBehavior
{
    [JsonPropertyName("animation")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public AnimationState Animation { get; set; }

    [JsonPropertyName("speedX")]
    public double SpeedX { get; set; }

    [JsonPropertyName("speedY")]
    public double SpeedY { get; set; }

    [JsonPropertyName("duration")]
    public double Duration { get; set; }

    [JsonPropertyName("elapsedTime")]
    public double ElapsedTime { get; set; }

    [JsonIgnore]
    public bool IsComplete => ElapsedTime >= Duration;

    [JsonPropertyName("utterance")]
    public string? Utterance { get; set; }
}
