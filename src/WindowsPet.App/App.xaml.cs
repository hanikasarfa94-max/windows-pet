using System.Windows;
using System.Windows.Threading;
using WindowsPet.App.Views;
using WindowsPet.Domain.Models;
using WindowsPet.Engine;
using WindowsPet.Engine.SoulModel;
using WindowsPet.Engine.Systems;
using WindowsPet.Infrastructure;
using WindowsPet.Llm;
using WindowsPet.Renderer;

namespace WindowsPet.App;

public partial class App : Application
{
    private static Mutex? _singleInstanceMutex;
    private LifeEngine? _engine;
    private SoulCore? _soulCore;
    private SoulNetwork? _soulModel;
    private LlmService? _llmService;
    private JsonPersistenceService? _persistence;
    private AppSettings? _settings;
    private LlmSettings? _llmSettings;
    private PetDNA? _dna;
    private PetState? _state;
    private List<MemoryItem>? _memories;
    private List<MemoItem>? _memos;
    private SoulSeed? _soulSeed;
    private SoulState? _soulState;
    private List<SoulMemoryEntry>? _soulMemories;
    private List<SoulEpisode>? _soulEpisodes;
    private List<KnowledgeEntry>? _knowledge;
    private PetWindow? _petWindow;
    private NestWindow? _nestWindow;
    private ControlWindow? _controlWindow;
    private DispatcherTimer? _autoSaveTimer;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Single-instance enforcement
        _singleInstanceMutex = new Mutex(true, "WindowsPet_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("WindowsPet is already running!", "WindowsPet", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        try
        {
            _persistence = new JsonPersistenceService();

            // Load settings
            _settings = await _persistence.LoadSettingsAsync();
            _llmSettings = await _persistence.LoadLlmSettingsAsync();

            // Load or create DNA
            _dna = await _persistence.LoadDnaAsync();
            if (_dna == null)
            {
                _dna = PetDNA.CreateDefault();
                _dna.FavoriteNestX = _settings.NestPositionX + 64;
                _dna.FavoriteNestY = _settings.NestPositionY + 40;
                await _persistence.SaveDnaAsync(_dna);
            }

            // Load or create state
            _state = await _persistence.LoadStateAsync() ?? PetState.CreateDefault();

            // Load memories and memos
            _memories = await _persistence.LoadMemoriesAsync();
            _memos = await _persistence.LoadMemosAsync();

            // Load or create Soul — each file loaded with individual recovery
            _soulSeed = await SafeLoadAsync("soul-seed", () => _persistence.LoadSoulSeedAsync());
            if (_soulSeed == null)
            {
                _soulSeed = SoulSeed.CreateDefault();
                await _persistence.SaveSoulSeedAsync(_soulSeed);
            }
            _soulState = await SafeLoadAsync("soul-state", () => _persistence.LoadSoulStateAsync()) ?? SoulState.CreateDefault();
            _soulMemories = await SafeLoadAsync("soul-memories", () => _persistence.LoadSoulMemoriesAsync()) ?? new List<SoulMemoryEntry>();
            _soulEpisodes = await SafeLoadAsync("soul-episodes", () => _persistence.LoadSoulEpisodesAsync()) ?? new List<SoulEpisode>();
            _knowledge = await SafeLoadAsync("knowledge", () => _persistence.LoadKnowledgeAsync()) ?? new List<KnowledgeEntry>();

            // Load API key
            var apiKey = await _persistence.LoadApiKeyAsync();
            if (apiKey != null)
                _llmSettings.ApiKey = apiKey;

            // Create soul core
            _soulCore = new SoulCore(_soulSeed, _soulState, _soulMemories, _soulEpisodes);

            // ── Create and attach the neural soul model ──────────
            _soulModel = new SoulNetwork(seed: _soulSeed.GetHashCode());
            var tokenizer = new SoulTokenizer();

            // Load model checkpoint if exists — with migration support
            try
            {
                var checkpoint = await _persistence.LoadModelCheckpointAsync();
                if (checkpoint != null)
                {
                    _soulModel.LoadCheckpoint(checkpoint);
                    System.Diagnostics.Debug.WriteLine(
                        $"[Soul] Loaded model checkpoint ({_soulModel.NumParameters()} params)");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[Soul] Initialized new model ({_soulModel.NumParameters()} params)");
                }
            }
            catch (Exception cpEx)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"[Soul] Failed to load checkpoint, starting fresh: {cpEx.Message}");
                // Re-create the model from scratch
                _soulModel = new SoulNetwork(seed: _soulSeed.GetHashCode());
            }

            _soulCore.AttachModel(_soulModel, tokenizer, _knowledge);
            // ─────────────────────────────────────────────────────

            // Create engine and attach soul
            _engine = new LifeEngine(_dna, _state, _memories);
            _engine.AttachSoul(_soulCore);

            // Create LLM service if enabled
            if (_settings.EnableLlm && !string.IsNullOrWhiteSpace(_llmSettings.ApiKey))
            {
                _llmService = new LlmService(_llmSettings);
                _llmService.ModulationReceived += modulation =>
                {
                    _engine.SetLlmModulation(modulation);
                };
                _llmService.Error += error =>
                {
                    System.Diagnostics.Debug.WriteLine($"[LLM Error] {error}");
                };

                // Wire LLM dialogue into the engine
                _engine.LlmDialogueProvider = (userText, state, dna, soul, seed, memories) =>
                    _llmService.GetDialogueReplyAsync(userText, state, dna, soul, seed, memories);
            }

            // Create renderer and animation controller
            var animController = new AnimationController();
            var petRenderer = new PetRenderer((int)_settings.PetScale);

            // Show nest window first
            _nestWindow = new NestWindow(_engine, _settings, _memos, OnMemosChanged);
            _nestWindow.Show();

            // Show pet window
            _petWindow = new PetWindow(_engine, animController, petRenderer, _settings);
            _petWindow.Show();

            // Show control window if enabled
            if (_settings.ShowDebugWindow)
            {
                _controlWindow = new ControlWindow(_engine, _persistence, _settings, _llmSettings, _llmService);
                _controlWindow.Show();
            }

            // Start LLM service
            if (_llmService != null)
                _llmService.Start(_state, _dna, _memories);

            // Start engine
            _engine.Start();

            // Auto-save every 30 seconds
            _autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _autoSaveTimer.Tick += async (_, _) => await SaveAllStateAsync();
            _autoSaveTimer.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Failed to start WindowsPet:\n\n{ex.Message}",
                "Startup Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
        }
    }

    private async void OnMemosChanged()
    {
        if (_persistence != null && _memos != null)
        {
            try { await _persistence.SaveMemosAsync(_memos); }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Memo Save] Error: {ex.Message}");
            }
        }
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        _autoSaveTimer?.Stop();
        _controlWindow?.ForceClose();
        _llmService?.Stop();
        _llmService?.Dispose();
        _engine?.Stop();

        await SaveAllStateAsync();

        _engine?.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();

        base.OnExit(e);
    }

    private async Task SaveAllStateAsync()
    {
        if (_persistence == null) return;

        try
        {
            if (_state != null)
                await _persistence.SaveStateAsync(_state);
            if (_dna != null)
                await _persistence.SaveDnaAsync(_dna);
            if (_memories != null)
                await _persistence.SaveMemoriesAsync(_memories);
            if (_memos != null)
                await _persistence.SaveMemosAsync(_memos);
            if (_settings != null)
                await _persistence.SaveSettingsAsync(_settings);

            // Save soul data
            if (_soulSeed != null)
                await _persistence.SaveSoulSeedAsync(_soulSeed);
            if (_soulState != null)
                await _persistence.SaveSoulStateAsync(_soulState);
            if (_soulMemories != null)
                await _persistence.SaveSoulMemoriesAsync(_soulMemories);
            if (_soulEpisodes != null)
                await _persistence.SaveSoulEpisodesAsync(_soulEpisodes);

            // Save model checkpoint
            if (_soulModel != null)
            {
                try { await _persistence.SaveModelCheckpointAsync(_soulModel.SaveCheckpoint()); }
                catch (Exception cpEx) { System.Diagnostics.Debug.WriteLine($"[AutoSave] Checkpoint save error: {cpEx.Message}"); }
            }

            // Save knowledge
            if (_knowledge != null)
            {
                try { await _persistence.SaveKnowledgeAsync(_knowledge); }
                catch (Exception kEx) { System.Diagnostics.Debug.WriteLine($"[AutoSave] Knowledge save error: {kEx.Message}"); }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AutoSave] Error: {ex.Message}");
        }
    }

    /// <summary>
    /// Load a soul data file with graceful recovery.
    /// If the file is corrupted/incompatible, logs the error and returns null
    /// instead of crashing the entire app.
    /// </summary>
    private static async Task<T?> SafeLoadAsync<T>(string name, Func<Task<T?>> loader)
    {
        try
        {
            return await loader();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[Soul] Failed to load {name}, using default: {ex.Message}");
            return default;
        }
    }
}
