namespace WindowsPet.Llm;

using System.Timers;
using WindowsPet.Domain.Models;
using WindowsPet.Llm.Providers;

public class LlmService : IDisposable
{
    private readonly LlmSettings _settings;
    private System.Timers.Timer? _timer;
    private PetState? _stateRef;
    private PetDNA? _dna;
    private List<MemoryItem>? _memories;
    private bool _polling;
    private bool _disposed;

    public ILlmProvider Provider { get; set; }

    public event Action<LlmModulation>? ModulationReceived;
    public event Action<string>? Error;

    public LlmService(LlmSettings settings)
    {
        _settings = settings;
        Provider = CreateProvider(settings);
    }

    /// <summary>
    /// Starts the background polling loop that periodically queries the LLM provider.
    /// </summary>
    public void Start(PetState stateRef, PetDNA dna, List<MemoryItem> memories)
    {
        _stateRef = stateRef;
        _dna = dna;
        _memories = memories;

        Stop(); // stop any existing timer

        var intervalMs = _settings.PollIntervalSeconds * 1000.0;
        if (intervalMs <= 0)
            intervalMs = 60_000;

        _timer = new System.Timers.Timer(intervalMs);
        _timer.Elapsed += OnTimerElapsed;
        _timer.AutoReset = true;
        _timer.Start();
    }

    /// <summary>
    /// Stops the polling loop.
    /// </summary>
    public void Stop()
    {
        if (_timer != null)
        {
            _timer.Stop();
            _timer.Elapsed -= OnTimerElapsed;
            _timer.Dispose();
            _timer = null;
        }
    }

    private async void OnTimerElapsed(object? sender, ElapsedEventArgs e)
    {
        // Guard against re-entrant calls if a previous poll is still running
        if (_polling || _stateRef == null || _dna == null || _memories == null)
            return;

        _polling = true;
        try
        {
            var modulation = await Provider.GetModulationAsync(_stateRef, _dna, _memories);
            ModulationReceived?.Invoke(modulation);
        }
        catch (Exception ex)
        {
            Error?.Invoke($"[{Provider.ProviderName}] {ex.Message}");
        }
        finally
        {
            _polling = false;
        }
    }

    /// <summary>
    /// Send user dialogue text and get a reply from the LLM, speaking as the creature.
    /// Returns null if LLM is unavailable or fails.
    /// </summary>
    public async Task<string?> GetDialogueReplyAsync(
        string userText,
        PetState state,
        PetDNA dna,
        SoulState soul,
        SoulSeed seed,
        List<MemoryItem> memories)
    {
        try
        {
            return await Provider.GetDialogueReplyAsync(
                userText, state, dna, soul, seed,
                memories ?? new List<MemoryItem>(),
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            Error?.Invoke($"[Dialogue] {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Factory method that returns the appropriate ILlmProvider based on the provider name in settings.
    /// </summary>
    public static ILlmProvider CreateProvider(LlmSettings settings)
    {
        return settings.Provider?.ToLowerInvariant() switch
        {
            "deepseek" => new DeepSeekProvider(settings),
            _ => new NoOpProvider()
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        GC.SuppressFinalize(this);
    }
}
