namespace WindowsPet.Infrastructure;

using WindowsPet.Domain.Models;

public interface IPersistenceService
{
    string DataDirectory { get; }

    Task SaveStateAsync(PetState state);
    Task<PetState?> LoadStateAsync();

    Task SaveDnaAsync(PetDNA dna);
    Task<PetDNA?> LoadDnaAsync();

    Task SaveMemoriesAsync(List<MemoryItem> memories);
    Task<List<MemoryItem>> LoadMemoriesAsync();

    Task SaveInventoryAsync(Inventory inventory);
    Task<Inventory?> LoadInventoryAsync();

    Task SaveMemosAsync(List<MemoItem> memos);
    Task<List<MemoItem>> LoadMemosAsync();

    Task SaveSettingsAsync(AppSettings settings);
    Task<AppSettings> LoadSettingsAsync();

    Task SaveLlmSettingsAsync(LlmSettings settings);
    Task<LlmSettings> LoadLlmSettingsAsync();

    // ── Soul persistence ──
    Task SaveSoulSeedAsync(SoulSeed seed);
    Task<SoulSeed?> LoadSoulSeedAsync();

    Task SaveSoulStateAsync(SoulState state);
    Task<SoulState?> LoadSoulStateAsync();

    Task SaveSoulMemoriesAsync(List<SoulMemoryEntry> memories);
    Task<List<SoulMemoryEntry>> LoadSoulMemoriesAsync();

    Task SaveSoulEpisodesAsync(List<SoulEpisode> episodes);
    Task<List<SoulEpisode>> LoadSoulEpisodesAsync();

    Task AppendSoulEpisodeAsync(SoulEpisode episode);

    // ── Model checkpoint ──
    Task SaveModelCheckpointAsync(Dictionary<string, double[]> checkpoint);
    Task<Dictionary<string, double[]>?> LoadModelCheckpointAsync();

    // ── Knowledge ──
    Task SaveKnowledgeAsync(List<KnowledgeEntry> knowledge);
    Task<List<KnowledgeEntry>> LoadKnowledgeAsync();

    // API key stored separately (DPAPI-protected)
    Task SaveApiKeyAsync(string key);
    Task<string?> LoadApiKeyAsync();
}
