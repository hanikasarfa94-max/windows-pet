using System.Text.Json.Serialization;

namespace WindowsPet.Domain.Models;

public class LlmSettings
{
    [JsonPropertyName("enableLlm")]
    public bool EnableLlm { get; set; } = false;

    [JsonPropertyName("provider")]
    public string Provider { get; set; } = "deepseek";

    [JsonIgnore]
    public string ApiKey { get; set; } = string.Empty;

    [JsonPropertyName("baseUrl")]
    public string BaseUrl { get; set; } = "https://api.deepseek.com";

    [JsonPropertyName("model")]
    public string Model { get; set; } = "deepseek-chat";

    [JsonPropertyName("timeoutSeconds")]
    public int TimeoutSeconds { get; set; } = 30;

    [JsonPropertyName("pollIntervalSeconds")]
    public double PollIntervalSeconds { get; set; } = 60;
}
