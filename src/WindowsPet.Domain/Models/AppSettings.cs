using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

public class AppSettings
{
    [JsonPropertyName("ticksPerSecond")]
    public double TicksPerSecond { get; set; } = 10;

    [JsonPropertyName("showDebugWindow")]
    public bool ShowDebugWindow { get; set; } = true;

    [JsonPropertyName("petScale")]
    public double PetScale { get; set; } = 4.0;

    [JsonPropertyName("enableUtterances")]
    public bool EnableUtterances { get; set; } = true;

    [JsonPropertyName("enableLlm")]
    public bool EnableLlm { get; set; } = false;

    [JsonPropertyName("llmProvider")]
    public string LlmProvider { get; set; } = "deepseek";

    [JsonPropertyName("llmBaseUrl")]
    public string LlmBaseUrl { get; set; } = "https://api.deepseek.com";

    [JsonPropertyName("llmModel")]
    public string LlmModel { get; set; } = "deepseek-chat";

    [JsonPropertyName("llmTimeoutSeconds")]
    public int LlmTimeoutSeconds { get; set; } = 30;

    [JsonPropertyName("topMost")]
    public bool TopMost { get; set; } = true;

    [JsonPropertyName("nestPositionX")]
    public double NestPositionX { get; set; } = 200;

    [JsonPropertyName("nestPositionY")]
    public double NestPositionY { get; set; } = 800;

    [JsonPropertyName("nestScale")]
    public double NestScale { get; set; } = 4.0;
}
