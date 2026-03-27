namespace WindowsPet.Llm.Providers;

using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using WindowsPet.Domain.Models;

public class DeepSeekProvider : ILlmProvider
{
    private readonly HttpClient _http;
    private readonly string _model;
    private readonly string _baseUrl;

    public string ProviderName => "deepseek";

    public DeepSeekProvider(LlmSettings settings)
    {
        _baseUrl = string.IsNullOrWhiteSpace(settings.BaseUrl)
            ? "https://api.deepseek.com"
            : settings.BaseUrl.TrimEnd('/');

        _model = string.IsNullOrWhiteSpace(settings.Model)
            ? "deepseek-chat"
            : settings.Model;

        _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds > 0 ? settings.TimeoutSeconds : 30)
        };
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", settings.ApiKey);
    }

    public async Task<LlmModulation> GetModulationAsync(
        PetState state,
        PetDNA dna,
        List<MemoryItem> recentMemories,
        CancellationToken ct = default)
    {
        var systemPrompt = BuildSystemPrompt(dna);
        var userPrompt = BuildUserPrompt(state, recentMemories);

        var requestBody = new ChatRequest
        {
            Model = _model,
            Messages = new List<ChatMessage>
            {
                new() { Role = "system", Content = systemPrompt },
                new() { Role = "user", Content = userPrompt }
            },
            Temperature = 0.9,
            MaxTokens = 150
        };

        var json = JsonSerializer.Serialize(requestBody, SerializerOptions);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync($"{_baseUrl}/v1/chat/completions", content, ct);

        if (!response.IsSuccessStatusCode)
            return LlmModulation.NoOp();

        var responseJson = await response.Content.ReadAsStringAsync(ct);
        return ParseResponse(responseJson);
    }

    public async Task<string?> GetDialogueReplyAsync(
        string userText,
        PetState state,
        PetDNA dna,
        SoulState soul,
        SoulSeed seed,
        List<MemoryItem> recentMemories,
        CancellationToken ct = default)
    {
        var systemPrompt = BuildDialogueSystemPrompt(dna, soul, seed, state);
        var messages = new List<ChatMessage>
        {
            new() { Role = "system", Content = systemPrompt },
        };

        // Add recent memories as context
        if (recentMemories.Count > 0)
        {
            var recentContext = BuildRecentContext(recentMemories);
            messages.Add(new() { Role = "system", Content = recentContext });
        }

        messages.Add(new() { Role = "user", Content = userText });

        var requestBody = new ChatRequest
        {
            Model = _model,
            Messages = messages,
            Temperature = 0.85,
            MaxTokens = 200
        };

        var json = JsonSerializer.Serialize(requestBody, SerializerOptions);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync($"{_baseUrl}/v1/chat/completions", content, ct);

        if (!response.IsSuccessStatusCode)
            return null;

        var responseJson = await response.Content.ReadAsStringAsync(ct);
        return ParseDialogueResponse(responseJson);
    }

    public async Task<bool> TestConnectionAsync(CancellationToken ct = default)
    {
        try
        {
            var requestBody = new ChatRequest
            {
                Model = _model,
                Messages = new List<ChatMessage>
                {
                    new() { Role = "user", Content = "Hi" }
                },
                Temperature = 0.1,
                MaxTokens = 5
            };

            var json = JsonSerializer.Serialize(requestBody, SerializerOptions);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync($"{_baseUrl}/v1/chat/completions", content, ct);

            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static string BuildSystemPrompt(PetDNA dna)
    {
        return $"You are the subconscious of a small pixel cat named {dna.Name}. " +
               $"You are a {dna.Personality}. " +
               "Output ONLY valid JSON with these fields: " +
               "goalBias (float -1 to 1), " +
               "moodShift (float -1 to 1), " +
               "curiosityBias (float -1 to 1), " +
               "socialBias (float -1 to 1), " +
               "initiativeBias (float -1 to 1), " +
               "speechIntent (short string or null, max 12 chars, in cat weak-language like 'mrrp', 'play?', 'hungry...', 'zzzz'), " +
               "durationSec (float 10-120). Do not explain.";
    }

    private static string BuildUserPrompt(PetState state, List<MemoryItem> recentMemories)
    {
        var sb = new StringBuilder();

        sb.AppendLine("Current drives:");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  hunger: {state.Hunger * 100:F0}%");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  energy: {state.Energy * 100:F0}%");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  mood: {state.Mood * 100:F0}%");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  boredom: {state.Boredom * 100:F0}%");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  attachment: {state.Attachment * 100:F0}%");
        sb.AppendLine(CultureInfo.InvariantCulture, $"  trust: {state.Trust * 100:F0}%");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Current goal: {state.CurrentGoal}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Current mood: {state.CurrentMood}");

        var last5 = recentMemories
            .OrderByDescending(m => m.Timestamp)
            .Take(5)
            .ToList();

        if (last5.Count > 0)
        {
            sb.AppendLine("Recent memories:");
            foreach (var mem in last5)
            {
                sb.AppendLine(CultureInfo.InvariantCulture,
                    $"  [{mem.Timestamp:HH:mm}] {mem.EventType}: {mem.Detail} (valence {mem.EmotionalValence:F1})");
            }
        }

        var hour = DateTime.Now.Hour;
        var timeOfDay = hour switch
        {
            < 6 => "late night",
            < 9 => "early morning",
            < 12 => "morning",
            < 14 => "midday",
            < 17 => "afternoon",
            < 20 => "evening",
            _ => "night"
        };
        sb.AppendLine(CultureInfo.InvariantCulture, $"Time of day: {timeOfDay} ({hour}:00)");

        return sb.ToString();
    }

    private static LlmModulation ParseResponse(string responseJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseJson);
            var root = doc.RootElement;
            var choices = root.GetProperty("choices");
            var messageContent = choices[0].GetProperty("message").GetProperty("content").GetString();

            if (string.IsNullOrWhiteSpace(messageContent))
                return LlmModulation.NoOp();

            // Strip markdown code fences if the model wraps its output
            var trimmed = messageContent.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                var firstNewline = trimmed.IndexOf('\n');
                if (firstNewline >= 0)
                    trimmed = trimmed[(firstNewline + 1)..];
                if (trimmed.EndsWith("```", StringComparison.Ordinal))
                    trimmed = trimmed[..^3];
                trimmed = trimmed.Trim();
            }

            var modulation = JsonSerializer.Deserialize<LlmModulation>(trimmed, SerializerOptions);
            if (modulation == null)
                return LlmModulation.NoOp();

            // Clamp values to valid ranges
            modulation.GoalBias = Clamp(modulation.GoalBias, -1.0, 1.0);
            modulation.MoodShift = Clamp(modulation.MoodShift, -1.0, 1.0);
            modulation.CuriosityBias = Clamp(modulation.CuriosityBias, -1.0, 1.0);
            modulation.SocialBias = Clamp(modulation.SocialBias, -1.0, 1.0);
            modulation.InitiativeBias = Clamp(modulation.InitiativeBias, -1.0, 1.0);
            modulation.DurationSec = Clamp(modulation.DurationSec, 10.0, 120.0);

            // Enforce speechIntent max length
            if (modulation.SpeechIntent != null && modulation.SpeechIntent.Length > 12)
                modulation.SpeechIntent = modulation.SpeechIntent[..12];

            return modulation;
        }
        catch
        {
            return LlmModulation.NoOp();
        }
    }

    private static string BuildDialogueSystemPrompt(PetDNA dna, SoulState soul, SoulSeed seed, PetState state)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture,
            $"You are {dna.Name}, a small digital creature (pixel cat) living on someone's desktop.");
        sb.AppendLine(CultureInfo.InvariantCulture,
            $"Your personality: {dna.Personality}.");

        // Soul temperament
        string temperament = seed.Curiosity > 0.5 ? "curious" : "cautious";
        string sociability = seed.ApproachTendency > 0.5 ? "friendly" : "shy";
        string nervosity = seed.Nervousness > 0.4 ? "a bit nervous" : "calm";
        sb.AppendLine(CultureInfo.InvariantCulture,
            $"Your temperament: {temperament}, {sociability}, {nervosity}.");

        // Relationship with user
        string trustLevel = soul.Trust switch
        {
            > 0.7 => "You deeply trust your human",
            > 0.4 => "You somewhat trust your human",
            > 0.2 => "You're still getting to know your human",
            _ => "You're wary of your human"
        };
        string attachLevel = soul.Attachment switch
        {
            > 0.6 => "and feel very attached to them",
            > 0.3 => "and feel a growing bond",
            _ => "but haven't bonded much yet"
        };
        sb.AppendLine(CultureInfo.InvariantCulture,
            $"{trustLevel} {attachLevel}. Comfort: {soul.Comfort:P0}. Tension: {soul.Tension:P0}.");

        // Current mood
        sb.AppendLine(CultureInfo.InvariantCulture,
            $"Current mood: {state.CurrentMood}. Energy: {state.Energy:P0}. Hunger: {state.Hunger:P0}.");

        // Behavior instructions
        sb.AppendLine();
        sb.AppendLine("How to respond:");
        sb.AppendLine("- You speak in short, cute sentences. Mix normal words with occasional cat sounds (miu, mrrp, nya~).");
        sb.AppendLine("- Your reply should be 1-3 sentences, max 150 characters. Stay in character.");
        sb.AppendLine("- Let your mood and relationship level shape your tone.");
        sb.AppendLine("- If you're sleepy, respond drowsily. If hungry, mention food. If happy, be enthusiastic.");
        sb.AppendLine("- You can use simple emotions: happy, sad, curious, playful, nervous.");
        sb.AppendLine("- You understand the user's language and reply in the same language they use.");
        sb.AppendLine("- Never break character. You are the creature, not an AI assistant.");

        return sb.ToString();
    }

    private static string BuildRecentContext(List<MemoryItem> recentMemories)
    {
        var sb = new StringBuilder("Recent things that happened:\n");
        var recent = recentMemories
            .OrderByDescending(m => m.Timestamp)
            .Take(5);
        foreach (var mem in recent)
        {
            sb.AppendLine(CultureInfo.InvariantCulture,
                $"- {mem.EventType}: {mem.Detail}");
        }
        return sb.ToString();
    }

    private static string? ParseDialogueResponse(string responseJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseJson);
            var root = doc.RootElement;
            var choices = root.GetProperty("choices");
            var messageContent = choices[0].GetProperty("message").GetProperty("content").GetString();

            if (string.IsNullOrWhiteSpace(messageContent))
                return null;

            // Trim and clean up
            var reply = messageContent.Trim();

            // Remove wrapping quotes if present
            if (reply.Length >= 2 && reply[0] == '"' && reply[^1] == '"')
                reply = reply[1..^1];

            // Truncate if too long
            if (reply.Length > 200)
                reply = reply[..200];

            return string.IsNullOrWhiteSpace(reply) ? null : reply;
        }
        catch
        {
            return null;
        }
    }

    private static double Clamp(double value, double min, double max)
    {
        return Math.Max(min, Math.Min(max, value));
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    // Internal DTOs for the OpenAI-compatible API
    private class ChatRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("messages")]
        public List<ChatMessage> Messages { get; set; } = new();

        [JsonPropertyName("temperature")]
        public double Temperature { get; set; }

        [JsonPropertyName("max_tokens")]
        public int MaxTokens { get; set; }
    }

    private class ChatMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }
}
