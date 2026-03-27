namespace WindowsPet.Llm.Providers;

using WindowsPet.Domain.Models;

public class NoOpProvider : ILlmProvider
{
    public string ProviderName => "none";

    public Task<LlmModulation> GetModulationAsync(
        PetState state,
        PetDNA dna,
        List<MemoryItem> recentMemories,
        CancellationToken ct = default)
    {
        return Task.FromResult(LlmModulation.NoOp());
    }

    public Task<string?> GetDialogueReplyAsync(
        string userText,
        PetState state,
        PetDNA dna,
        SoulState soul,
        SoulSeed seed,
        List<MemoryItem> recentMemories,
        CancellationToken ct = default)
    {
        return Task.FromResult<string?>(null);
    }

    public Task<bool> TestConnectionAsync(CancellationToken ct = default)
    {
        return Task.FromResult(true);
    }
}
