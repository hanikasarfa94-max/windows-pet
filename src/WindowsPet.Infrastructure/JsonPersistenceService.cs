using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using WindowsPet.Domain.Models;

namespace WindowsPet.Infrastructure;

public class JsonPersistenceService : IPersistenceService
{
    private const string StateFile = "pet-state.json";
    private const string DnaFile = "pet-dna.json";
    private const string MemoriesFile = "memories.json";
    private const string InventoryFile = "inventory.json";
    private const string SettingsFile = "settings.json";
    private const string LlmSettingsFile = "llm-settings.json";
    private const string MemosFile = "memos.json";
    private const string SoulSeedFile = "soul-seed.json";
    private const string SoulStateFile = "soul-state.json";
    private const string SoulMemoriesFile = "soul-memories.json";
    private const string SoulEpisodesFile = "soul-episodes.jsonl";
    private const string ModelCheckpointFile = "soul-model.json";
    private const string KnowledgeFile = "soul-knowledge.json";
    private const string ApiKeyFile = "api-key.dat";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string DataDirectory { get; }

    public JsonPersistenceService()
    {
        DataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WindowsPet");

        Directory.CreateDirectory(DataDirectory);
    }

    // ── PetState ────────────────────────────────────────────────

    public async Task SaveStateAsync(PetState state)
        => await SaveJsonAsync(StateFile, state);

    public async Task<PetState?> LoadStateAsync()
        => await LoadJsonAsync<PetState>(StateFile);

    // ── PetDNA ──────────────────────────────────────────────────

    public async Task SaveDnaAsync(PetDNA dna)
        => await SaveJsonAsync(DnaFile, dna);

    public async Task<PetDNA?> LoadDnaAsync()
        => await LoadJsonAsync<PetDNA>(DnaFile);

    // ── Memories ────────────────────────────────────────────────

    public async Task SaveMemoriesAsync(List<MemoryItem> memories)
        => await SaveJsonAsync(MemoriesFile, memories);

    public async Task<List<MemoryItem>> LoadMemoriesAsync()
        => await LoadJsonAsync<List<MemoryItem>>(MemoriesFile) ?? new List<MemoryItem>();

    // ── Inventory ───────────────────────────────────────────────

    public async Task SaveInventoryAsync(Inventory inventory)
        => await SaveJsonAsync(InventoryFile, inventory);

    public async Task<Inventory?> LoadInventoryAsync()
        => await LoadJsonAsync<Inventory>(InventoryFile);

    // ── Memos ──────────────────────────────────────────────────

    public async Task SaveMemosAsync(List<MemoItem> memos)
        => await SaveJsonAsync(MemosFile, memos);

    public async Task<List<MemoItem>> LoadMemosAsync()
        => await LoadJsonAsync<List<MemoItem>>(MemosFile) ?? new List<MemoItem>();

    // ── AppSettings ─────────────────────────────────────────────

    public async Task SaveSettingsAsync(AppSettings settings)
        => await SaveJsonAsync(SettingsFile, settings);

    public async Task<AppSettings> LoadSettingsAsync()
        => await LoadJsonAsync<AppSettings>(SettingsFile) ?? new AppSettings();

    // ── LlmSettings ─────────────────────────────────────────────

    public async Task SaveLlmSettingsAsync(LlmSettings settings)
        => await SaveJsonAsync(LlmSettingsFile, settings);

    public async Task<LlmSettings> LoadLlmSettingsAsync()
        => await LoadJsonAsync<LlmSettings>(LlmSettingsFile) ?? new LlmSettings();

    // ── Soul Seed ──────────────────────────────────────────────

    public async Task SaveSoulSeedAsync(SoulSeed seed)
        => await SaveJsonAsync(SoulSeedFile, seed);

    public async Task<SoulSeed?> LoadSoulSeedAsync()
        => await LoadJsonAsync<SoulSeed>(SoulSeedFile);

    // ── Soul State ─────────────────────────────────────────────

    public async Task SaveSoulStateAsync(SoulState state)
        => await SaveJsonAsync(SoulStateFile, state);

    public async Task<SoulState?> LoadSoulStateAsync()
        => await LoadJsonAsync<SoulState>(SoulStateFile);

    // ── Soul Memories ──────────────────────────────────────────

    public async Task SaveSoulMemoriesAsync(List<SoulMemoryEntry> memories)
        => await SaveJsonAsync(SoulMemoriesFile, memories);

    public async Task<List<SoulMemoryEntry>> LoadSoulMemoriesAsync()
        => await LoadJsonAsync<List<SoulMemoryEntry>>(SoulMemoriesFile) ?? new List<SoulMemoryEntry>();

    // ── Soul Episodes (JSONL — one JSON object per line) ──────

    public async Task SaveSoulEpisodesAsync(List<SoulEpisode> episodes)
    {
        var path = Path.Combine(DataDirectory, SoulEpisodesFile);
        var lines = episodes.Select(e => JsonSerializer.Serialize(e, JsonOptions));
        await File.WriteAllLinesAsync(path, lines);
    }

    public async Task<List<SoulEpisode>> LoadSoulEpisodesAsync()
    {
        var path = Path.Combine(DataDirectory, SoulEpisodesFile);
        if (!File.Exists(path))
            return new List<SoulEpisode>();

        try
        {
            var lines = await File.ReadAllLinesAsync(path);
            var episodes = new List<SoulEpisode>();
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    var ep = JsonSerializer.Deserialize<SoulEpisode>(line, JsonOptions);
                    if (ep != null) episodes.Add(ep);
                }
                catch { /* skip malformed lines */ }
            }
            return episodes;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Persistence] Error reading soul episodes: {ex.Message}");
            return new List<SoulEpisode>();
        }
    }

    public async Task AppendSoulEpisodeAsync(SoulEpisode episode)
    {
        var path = Path.Combine(DataDirectory, SoulEpisodesFile);
        var line = JsonSerializer.Serialize(episode, JsonOptions);
        await File.AppendAllTextAsync(path, line + Environment.NewLine);
    }

    // ── Model Checkpoint ────────────────────────────────────────

    public async Task SaveModelCheckpointAsync(Dictionary<string, double[]> checkpoint)
        => await SaveJsonAsync(ModelCheckpointFile, checkpoint);

    public async Task<Dictionary<string, double[]>?> LoadModelCheckpointAsync()
        => await LoadJsonAsync<Dictionary<string, double[]>>(ModelCheckpointFile);

    // ── Knowledge ────────────────────────────────────────────

    public async Task SaveKnowledgeAsync(List<KnowledgeEntry> knowledge)
        => await SaveJsonAsync(KnowledgeFile, knowledge);

    public async Task<List<KnowledgeEntry>> LoadKnowledgeAsync()
        => await LoadJsonAsync<List<KnowledgeEntry>>(KnowledgeFile) ?? new List<KnowledgeEntry>();

    // ── API Key ─────────────────────────────────────────────────
    // NOTE: This uses basic Base64 obfuscation, NOT real encryption.
    // For production use, consider Windows DPAPI via ProtectedData or
    // a proper secrets manager. Base64 only prevents casual inspection.

    public async Task SaveApiKeyAsync(string key)
    {
        var path = Path.Combine(DataDirectory, ApiKeyFile);
        var obfuscated = Convert.ToBase64String(Encoding.UTF8.GetBytes(key));
        await File.WriteAllTextAsync(path, obfuscated);
    }

    public async Task<string?> LoadApiKeyAsync()
    {
        var path = Path.Combine(DataDirectory, ApiKeyFile);

        if (!File.Exists(path))
            return null;

        try
        {
            var obfuscated = await File.ReadAllTextAsync(path);
            return Encoding.UTF8.GetString(Convert.FromBase64String(obfuscated));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Persistence] Failed to load API key: {ex.Message}");
            return null;
        }
    }

    // ── Helpers ──────────────────────────────────────────────────

    private async Task SaveJsonAsync<T>(string fileName, T data)
    {
        var path = Path.Combine(DataDirectory, fileName);
        var tmpPath = path + ".tmp";

        try
        {
            var json = JsonSerializer.Serialize(data, JsonOptions);
            await File.WriteAllTextAsync(tmpPath, json);

            // Atomic replace: delete old, rename tmp → final
            if (File.Exists(path))
                File.Delete(path);
            File.Move(tmpPath, path);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Persistence] Failed to save '{fileName}': {ex.Message}");
            // Clean up temp file if it exists
            try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
            throw;
        }
    }

    private async Task<T?> LoadJsonAsync<T>(string fileName)
    {
        var path = Path.Combine(DataDirectory, fileName);

        if (!File.Exists(path))
            return default;

        try
        {
            var json = await File.ReadAllTextAsync(path);
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Persistence] Corrupted file '{fileName}': {ex.Message}");
            // Back up the corrupted file for debugging
            try
            {
                var backupPath = path + $".corrupt-{DateTime.UtcNow:yyyyMMdd-HHmmss}";
                File.Copy(path, backupPath, overwrite: true);
                System.Diagnostics.Debug.WriteLine($"[Persistence] Backed up corrupted file to: {backupPath}");
            }
            catch { }
            return default;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Persistence] Error reading '{fileName}': {ex.Message}");
            return default;
        }
    }
}
