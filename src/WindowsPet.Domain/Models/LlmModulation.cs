using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

public class LlmModulation
{
    [JsonPropertyName("goalBias")]
    public double GoalBias { get; set; }

    [JsonPropertyName("moodShift")]
    public double MoodShift { get; set; }

    [JsonPropertyName("curiosityBias")]
    public double CuriosityBias { get; set; }

    [JsonPropertyName("socialBias")]
    public double SocialBias { get; set; }

    [JsonPropertyName("initiativeBias")]
    public double InitiativeBias { get; set; }

    [JsonPropertyName("speechIntent")]
    public string? SpeechIntent { get; set; }

    [JsonPropertyName("durationSec")]
    public double DurationSec { get; set; }

    public static LlmModulation NoOp()
    {
        return new LlmModulation
        {
            GoalBias = 0,
            MoodShift = 0,
            CuriosityBias = 0,
            SocialBias = 0,
            InitiativeBias = 0,
            SpeechIntent = null,
            DurationSec = 0
        };
    }
}
