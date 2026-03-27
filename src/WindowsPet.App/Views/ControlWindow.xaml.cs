using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using WindowsPet.Domain.Models;
using WindowsPet.Engine;
using WindowsPet.Infrastructure;
using WindowsPet.Llm;

namespace WindowsPet.App.Views;

public partial class ControlWindow : Window
{
    private readonly ILifeEngine _engine;
    private readonly IPersistenceService _persistence;
    private readonly AppSettings _settings;
    private readonly LlmSettings _llmSettings;
    private LlmService? _llmService;
    private readonly DispatcherTimer _memoryRefreshTimer;

    public ControlWindow(
        ILifeEngine engine,
        IPersistenceService persistence,
        AppSettings settings,
        LlmSettings llmSettings,
        LlmService? llmService)
    {
        InitializeComponent();

        _engine = engine;
        _persistence = persistence;
        _settings = settings;
        _llmSettings = llmSettings;
        _llmService = llmService;

        // Subscribe to engine state changes
        _engine.StateChanged += OnStateChanged;

        // Subscribe to LLM events
        if (_llmService != null)
        {
            _llmService.ModulationReceived += OnLlmModulation;
            _llmService.Error += OnLlmError;
        }

        // Initialize UI from current settings
        LoadSettingsToUi();
        LoadLlmSettingsToUi();
        UpdateStatusDisplay(_engine.CurrentState);

        // Refresh memory list every 5 seconds
        _memoryRefreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        _memoryRefreshTimer.Tick += (_, _) => RefreshMemoryList();
        _memoryRefreshTimer.Start();

        RefreshMemoryList();
    }

    // ── State display ─────────────────────────────────────────────

    private void OnStateChanged(PetState state)
    {
        Dispatcher.BeginInvoke(() => UpdateStatusDisplay(state));
    }

    private void UpdateStatusDisplay(PetState state)
    {
        PetNameText.Text = _engine.DNA.Name;

        // Drive bars
        HungerBar.Value = state.Hunger;
        HungerBar.Foreground = GetDriveBrush(state.Hunger, highIsBad: true);

        EnergyBar.Value = state.Energy;
        EnergyBar.Foreground = GetDriveBrush(state.Energy, highIsBad: false);

        MoodBar.Value = state.Mood;
        MoodBar.Foreground = GetDriveBrush(state.Mood, highIsBad: false);

        BoredomBar.Value = state.Boredom;
        BoredomBar.Foreground = GetDriveBrush(state.Boredom, highIsBad: true);

        AttachmentBar.Value = state.Attachment;
        AttachmentBar.Foreground = GetDriveBrush(state.Attachment, highIsBad: false);

        TrustBar.Value = state.Trust;
        TrustBar.Foreground = GetDriveBrush(state.Trust, highIsBad: false);

        ComfortBar.Value = state.Comfort;
        ComfortBar.Foreground = GetDriveBrush(state.Comfort, highIsBad: false);

        ArousalBar.Value = state.Arousal;
        ArousalBar.Foreground = GetDriveBrush(state.Arousal, highIsBad: true);

        // Info fields
        GoalText.Text = state.CurrentGoal.ToString();
        MoodText.Text = state.CurrentMood.ToString();
        AnimationText.Text = state.CurrentAnimation.ToString();
        PositionText.Text = $"({state.PositionX:F0}, {state.PositionY:F0})";
        TicksText.Text = $"{state.TotalTicksLived:N0} ticks / {state.DaysSurvived} days";
    }

    private static SolidColorBrush GetDriveBrush(double value, bool highIsBad)
    {
        // For highIsBad drives: low=green, mid=yellow, high=red
        // For highIsGood drives: low=red, mid=yellow, high=green
        double effective = highIsBad ? value : 1.0 - value;

        if (effective < 0.3)
            return new SolidColorBrush(Color.FromRgb(166, 227, 161)); // green
        if (effective < 0.7)
            return new SolidColorBrush(Color.FromRgb(249, 226, 175)); // yellow
        return new SolidColorBrush(Color.FromRgb(243, 139, 168)); // red
    }

    // ── Interaction buttons ───────────────────────────────────────

    private void Feed_Click(object sender, RoutedEventArgs e) => _engine.Feed();
    private void Pet_Click(object sender, RoutedEventArgs e) => _engine.Pet();
    private void Call_Click(object sender, RoutedEventArgs e) => _engine.Call();

    // ── Memory list ───────────────────────────────────────────────

    private void RefreshMemoryList()
    {
        var memories = _engine.Memories;
        // Show most recent first, limit to 100
        var recent = memories
            .OrderByDescending(m => m.Timestamp)
            .Take(100)
            .ToList();

        MemoryListView.ItemsSource = recent;
    }

    // ── LLM Settings ──────────────────────────────────────────────

    private void LoadLlmSettingsToUi()
    {
        EnableLlmCheckBox.IsChecked = _llmSettings.EnableLlm;
        LlmProviderTextBox.Text = _llmSettings.Provider;
        LlmApiKeyBox.Password = _llmSettings.ApiKey;
        LlmBaseUrlTextBox.Text = _llmSettings.BaseUrl;
        LlmModelTextBox.Text = _llmSettings.Model;
        LlmTimeoutTextBox.Text = _llmSettings.TimeoutSeconds.ToString();
        LlmPollIntervalTextBox.Text = _llmSettings.PollIntervalSeconds.ToString();
        LlmStatusText.Text = _llmService != null ? "Service active" : "Service not started";
    }

    private async void TestConnection_Click(object sender, RoutedEventArgs e)
    {
        LlmStatusText.Text = "Testing connection...";

        try
        {
            // Build a temporary provider with current UI values
            var tempSettings = new LlmSettings
            {
                Provider = LlmProviderTextBox.Text,
                ApiKey = LlmApiKeyBox.Password,
                BaseUrl = LlmBaseUrlTextBox.Text,
                Model = LlmModelTextBox.Text,
                TimeoutSeconds = int.TryParse(LlmTimeoutTextBox.Text, out var t) ? t : 30
            };

            var provider = LlmService.CreateProvider(tempSettings);
            bool success = await provider.TestConnectionAsync();

            LlmStatusText.Text = success
                ? "Connection successful!"
                : "Connection failed - provider returned false.";
            LlmStatusText.Foreground = success
                ? new SolidColorBrush(Color.FromRgb(166, 227, 161))
                : new SolidColorBrush(Color.FromRgb(243, 139, 168));
        }
        catch (Exception ex)
        {
            LlmStatusText.Text = $"Connection error: {ex.Message}";
            LlmStatusText.Foreground = new SolidColorBrush(Color.FromRgb(243, 139, 168));
        }
    }

    private async void SaveLlmSettings_Click(object sender, RoutedEventArgs e)
    {
        // Update settings from UI
        _llmSettings.EnableLlm = EnableLlmCheckBox.IsChecked == true;
        _llmSettings.Provider = LlmProviderTextBox.Text;
        _llmSettings.BaseUrl = LlmBaseUrlTextBox.Text;
        _llmSettings.Model = LlmModelTextBox.Text;
        _llmSettings.TimeoutSeconds = int.TryParse(LlmTimeoutTextBox.Text, out var timeout) ? timeout : 30;
        _llmSettings.PollIntervalSeconds = double.TryParse(LlmPollIntervalTextBox.Text, out var poll) ? poll : 60;

        // Also sync the enable flag to AppSettings
        _settings.EnableLlm = _llmSettings.EnableLlm;
        _settings.LlmProvider = _llmSettings.Provider;
        _settings.LlmBaseUrl = _llmSettings.BaseUrl;
        _settings.LlmModel = _llmSettings.Model;
        _settings.LlmTimeoutSeconds = _llmSettings.TimeoutSeconds;

        try
        {
            await _persistence.SaveLlmSettingsAsync(_llmSettings);
            await _persistence.SaveSettingsAsync(_settings);

            // Save API key separately
            string apiKey = LlmApiKeyBox.Password;
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                await _persistence.SaveApiKeyAsync(apiKey);
                _llmSettings.ApiKey = apiKey;
            }

            LlmStatusText.Text = "LLM settings saved successfully.";
            LlmStatusText.Foreground = new SolidColorBrush(Color.FromRgb(166, 227, 161));
        }
        catch (Exception ex)
        {
            LlmStatusText.Text = $"Error saving settings: {ex.Message}";
            LlmStatusText.Foreground = new SolidColorBrush(Color.FromRgb(243, 139, 168));
        }
    }

    private void OnLlmModulation(LlmModulation modulation)
    {
        Dispatcher.BeginInvoke(() =>
        {
            LlmLastResponseText.Text =
                $"GoalBias={modulation.GoalBias:F2}, MoodShift={modulation.MoodShift:F2}, " +
                $"Speech=\"{modulation.SpeechIntent ?? "none"}\", Duration={modulation.DurationSec:F1}s";
        });
    }

    private void OnLlmError(string error)
    {
        Dispatcher.BeginInvoke(() =>
        {
            LlmLastResponseText.Text = $"Error: {error}";
            LlmLastResponseText.Foreground = new SolidColorBrush(Color.FromRgb(243, 139, 168));
        });
    }

    // ── App Settings ──────────────────────────────────────────────

    private void LoadSettingsToUi()
    {
        PetScaleSlider.Value = _settings.PetScale;
        PetScaleValueText.Text = $"{_settings.PetScale:F0}x";
        EnableUtterancesCheckBox.IsChecked = _settings.EnableUtterances;
        TopMostCheckBox.IsChecked = _settings.TopMost;
        ShowDebugWindowCheckBox.IsChecked = _settings.ShowDebugWindow;
    }

    private void PetScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (PetScaleValueText != null)
        {
            PetScaleValueText.Text = $"{e.NewValue:F0}x";
        }
    }

    private async void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        _settings.PetScale = PetScaleSlider.Value;
        _settings.EnableUtterances = EnableUtterancesCheckBox.IsChecked == true;
        _settings.TopMost = TopMostCheckBox.IsChecked == true;
        _settings.ShowDebugWindow = ShowDebugWindowCheckBox.IsChecked == true;

        try
        {
            await _persistence.SaveSettingsAsync(_settings);

            // Apply topmost change immediately to pet window
            foreach (Window window in Application.Current.Windows)
            {
                if (window is PetWindow pet)
                {
                    pet.Topmost = _settings.TopMost;
                    break;
                }
            }

            MessageBox.Show("Settings saved. Some changes (like scale) take effect on restart.",
                "Settings Saved", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error saving settings: {ex.Message}",
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void ResetPet_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            "Are you sure you want to reset your pet? This will erase all state, memories, and start fresh.\n\nThis cannot be undone.",
            "Reset Pet",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes)
            return;

        try
        {
            // Stop engine
            _engine.Stop();

            // Create fresh state
            var newDna = PetDNA.CreateDefault();
            var newState = PetState.CreateDefault();
            var newMemories = new List<MemoryItem>();

            // Save fresh state
            await _persistence.SaveDnaAsync(newDna);
            await _persistence.SaveStateAsync(newState);
            await _persistence.SaveMemoriesAsync(newMemories);

            MessageBox.Show(
                "Pet has been reset. Please restart the application for changes to take full effect.",
                "Reset Complete",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error resetting pet: {ex.Message}",
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Don't actually close — just hide. Debug window is optional.
        e.Cancel = true;
        Hide();
    }

    public void ForceClose()
    {
        // Called during app shutdown to actually close
        _memoryRefreshTimer.Stop();
        _engine.StateChanged -= OnStateChanged;

        if (_llmService != null)
        {
            _llmService.ModulationReceived -= OnLlmModulation;
            _llmService.Error -= OnLlmError;
        }
    }
}
