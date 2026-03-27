namespace WindowsPet.Llm;

using WindowsPet.Domain.Models;

public interface ILlmProvider
{
    string ProviderName { get; }
    Task<LlmModulation> GetModulationAsync(PetState state, PetDNA dna, List<MemoryItem> recentMemories, CancellationToken ct = default);
    Task<string?> GetDialogueReplyAsync(string userText, PetState state, PetDNA dna, SoulState soul, SoulSeed seed, List<MemoryItem> recentMemories, CancellationToken ct = default);
    Task<bool> TestConnectionAsync(CancellationToken ct = default);
}
