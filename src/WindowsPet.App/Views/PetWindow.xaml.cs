using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;
using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using WindowsPet.Engine;
using WindowsPet.Renderer;

namespace WindowsPet.App.Views;

public partial class PetWindow : Window
{
    private readonly ILifeEngine _engine;
    private readonly AnimationController _animController;
    private readonly PetRenderer _renderer;
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _renderTimer;
    private readonly DispatcherTimer _utteranceTimer;
    private readonly DispatcherTimer _speechBubbleTimer;
    private readonly DispatcherTimer _mouseTrackTimer;
    private DateTime _lastRenderTime;
    private bool _dialogueInputVisible;
    private string? _lastQuestion;
    private string? _lastReply;
    private double _visualTime;
    private readonly DropShadowEffect _petGlow = new();

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    public PetWindow(ILifeEngine engine, AnimationController animController, PetRenderer renderer, AppSettings settings)
    {
        InitializeComponent();

        _engine = engine;
        _animController = animController;
        _renderer = renderer;
        _settings = settings;

        _petGlow.BlurRadius = 10;
        _petGlow.ShadowDepth = 0;
        _petGlow.Opacity = 0.6;
        _petGlow.Color = Color.FromRgb(140, 140, 140);
        if (_settings.EnableVisualEffects)
            PetImage.Effect = _petGlow;

        Topmost = _settings.TopMost;
        DeepSleepMenuItem.IsEnabled = !_engine.IsInDeepSleep;
        WakeUpMenuItem.IsEnabled = _engine.IsInDeepSleep;

        Left = _engine.CurrentState.PositionX;
        Top = _engine.CurrentState.PositionY;

        _engine.StateChanged += OnStateChanged;
        _engine.Utterance += OnUtterance;
        _engine.DialogueReply += OnDialogueReply;

        // Render timer: ~20 fps
        _lastRenderTime = DateTime.UtcNow;
        _renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _renderTimer.Tick += OnRenderTick;
        _renderTimer.Start();

        // Utterance fade timer
        _utteranceTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _utteranceTimer.Tick += (_, _) =>
        {
            _utteranceTimer.Stop();
            UtteranceText.Visibility = Visibility.Collapsed;
        };

        // Speech bubble fade timer (longer for dialogue replies)
        _speechBubbleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        _speechBubbleTimer.Tick += (_, _) =>
        {
            _speechBubbleTimer.Stop();
            SpeechBubble.Visibility = Visibility.Collapsed;
        };

        // Mouse tracking timer
        _mouseTrackTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _mouseTrackTimer.Tick += OnMouseTrackTick;
        _mouseTrackTimer.Start();

        RenderCurrentFrame();
    }

    // ── State & render ────────────────────────────────────────

    private void OnStateChanged(PetState state)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _animController.SetAnimation(state.CurrentAnimation);
            Left = state.PositionX;
            Top = state.PositionY;
            Topmost = _settings.TopMost;
            DeepSleepMenuItem.IsEnabled = !_engine.IsInDeepSleep;
            WakeUpMenuItem.IsEnabled = _engine.IsInDeepSleep;
        });
    }

    private void OnUtterance(string text)
    {
        if (!_settings.EnableUtterances) return;

        Dispatcher.BeginInvoke(() =>
        {
            UtteranceText.Text = text;
            UtteranceText.Visibility = Visibility.Visible;
            _utteranceTimer.Stop();
            _utteranceTimer.Start();
        });
    }

    private void OnDialogueReply(string reply)
    {
        Dispatcher.BeginInvoke(() =>
        {
            ShowSpeechBubble(reply);
        });
    }

    private void OnRenderTick(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        double delta = Math.Min((now - _lastRenderTime).TotalSeconds, 0.5);
        _lastRenderTime = now;
        _animController.Update(delta);
        _visualTime += delta;
        RenderCurrentFrame();
        UpdateVisualEffects(delta);
    }

    private void OnMouseTrackTick(object? sender, EventArgs e)
    {
        if (GetCursorPos(out POINT pt))
            _engine.NotifyMousePosition(pt.X, pt.Y);
    }

    private void RenderCurrentFrame()
    {
        var facing = _engine.CurrentState.Facing;
        var frame = _animController.GetCurrentFrame();
        var bitmap = _renderer.RenderFrame(frame, facing, _settings.PetScale);
        PetImage.Source = bitmap;
    }

    private void UpdateVisualEffects(double deltaSeconds)
    {
        if (!_settings.EnableVisualEffects)
        {
            GroundShadow.Opacity = 0.5;
            MoodAura.Opacity = 0;
            PetScaleTransform.ScaleX = 1;
            PetScaleTransform.ScaleY = 1;
            PetBobTransform.X = 0;
            PetBobTransform.Y = 0;
            PetImage.Effect = null;
            return;
        }

        double intensity = Math.Clamp(_settings.VisualEffectIntensity, 0.0, 2.0);
        var state = _engine.CurrentState;
        bool highMotion = state.CurrentAnimation is AnimationState.Run or AnimationState.Pounce;

        double breath = Math.Sin(_visualTime * 2.2) * 0.012 * intensity;
        double bob = Math.Sin(_visualTime * 3.0) * (highMotion ? 1.2 : 0.6) * intensity;
        double jitter = state.CurrentMood == MoodType.Anxious ? (Math.Sin(_visualTime * 35.0) * 0.6 * intensity) : 0.0;

        PetScaleTransform.ScaleX = 1.0 + breath;
        PetScaleTransform.ScaleY = 1.0 - breath * 0.7;
        PetBobTransform.Y = -bob;
        PetBobTransform.X = jitter;

        double shadowScale = 1.0 - Math.Abs(bob) / 6.0;
        GroundShadow.Width = 72 * Math.Clamp(shadowScale, 0.8, 1.1);
        GroundShadow.Opacity = Math.Clamp(0.28 + state.Arousal * 0.20 + intensity * 0.10, 0.18, 0.68);

        Color auraColor = GetMoodAuraColor(state.CurrentMood);
        MoodAuraInner.Color = Color.FromArgb(96, auraColor.R, auraColor.G, auraColor.B);
        MoodAura.Opacity = Math.Clamp(0.10 + state.Mood * 0.25 * intensity, 0.0, 0.42);

        _petGlow.Color = auraColor;
        _petGlow.BlurRadius = 8 + (state.Arousal * 8 + intensity * 4);
        _petGlow.Opacity = Math.Clamp(0.18 + state.Mood * 0.42, 0.12, 0.68);
        PetImage.Effect = _petGlow;
    }

    private static Color GetMoodAuraColor(MoodType mood)
    {
        return mood switch
        {
            MoodType.Happy => Color.FromRgb(255, 205, 90),
            MoodType.Playful => Color.FromRgb(255, 150, 100),
            MoodType.Sleepy => Color.FromRgb(140, 170, 255),
            MoodType.Hungry => Color.FromRgb(255, 170, 120),
            MoodType.Lonely => Color.FromRgb(160, 200, 255),
            MoodType.Anxious => Color.FromRgb(255, 120, 120),
            MoodType.Sad => Color.FromRgb(140, 170, 210),
            _ => Color.FromRgb(170, 170, 170)
        };
    }

    // ── Speech bubble ─────────────────────────────────────────

    private void ShowSpeechBubble(string text)
    {
        SpeechBubbleText.Text = text;
        SpeechBubble.Visibility = Visibility.Visible;

        // Scale display time by length
        double seconds = Math.Max(4.0, Math.Min(text.Length * 0.1, 12.0));
        _speechBubbleTimer.Stop();
        _speechBubbleTimer.Interval = TimeSpan.FromSeconds(seconds);
        _speechBubbleTimer.Start();

        // Enable teach-this-reply and approve-reply buttons
        TeachReplyMenuItem.IsEnabled = true;
        ApproveReplyMenuItem.IsEnabled = true;
    }

    // ── Inline dialogue input ─────────────────────────────────

    private void ToggleDialogueInput()
    {
        if (_dialogueInputVisible)
        {
            HideDialogueInput();
        }
        else
        {
            ShowDialogueInput();
        }
    }

    private void ShowDialogueInput()
    {
        _dialogueInputVisible = true;
        DialogueInputBorder.Visibility = Visibility.Visible;
        DialogueInput.Text = "";
        DialogueInput.Focus();
    }

    private void HideDialogueInput()
    {
        _dialogueInputVisible = false;
        DialogueInputBorder.Visibility = Visibility.Collapsed;
    }

    private async void DialogueInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            string text = DialogueInput.Text.Trim();
            HideDialogueInput();
            e.Handled = true;

            if (!string.IsNullOrEmpty(text))
            {
                try
                {
                    _lastQuestion = text;

                    // Show thinking indicator
                    ShowSpeechBubble("...");

                    // Send dialogue to the soul (async �?allows LLM call)
                    string reply = await _engine.SendDialogueAsync(text);
                    _lastReply = reply;

                    ShowSpeechBubble(reply);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Dialogue] Error: {ex.Message}\n{ex.StackTrace}");
                    ShowSpeechBubble("miu...?");
                }
            }
        }
        else if (e.Key == Key.Escape)
        {
            HideDialogueInput();
            e.Handled = true;
        }
    }

    // ── Mouse interactions ────────────────────────────────────

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1)
        {
            // If dialogue input is visible and we click elsewhere, close it
            if (_dialogueInputVisible && !DialogueInput.IsKeyboardFocused)
            {
                HideDialogueInput();
                return;
            }

            DragMove();
            var state = _engine.CurrentState;
            state.PositionX = Left;
            state.PositionY = Top;
        }
    }

    private void Window_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            // Double-click opens dialogue input (instead of just petting)
            ToggleDialogueInput();
        }
    }

    // ── Context menu handlers ─────────────────────────────────

    private void Feed_Click(object sender, RoutedEventArgs e) => _engine.Feed();

    private void Pet_Click(object sender, RoutedEventArgs e) => _engine.Pet();

    private void Call_Click(object sender, RoutedEventArgs e) => _engine.Call();

    private void Play_Click(object sender, RoutedEventArgs e) => _engine.Play();

    private void Talk_Click(object sender, RoutedEventArgs e) => ShowDialogueInput();

    private void Scare_Click(object sender, RoutedEventArgs e) => _engine.Scare();
    private void DeepSleep_Click(object sender, RoutedEventArgs e) => _engine.EnterDeepSleep();
    private void WakeUp_Click(object sender, RoutedEventArgs e) => _engine.WakeFromDeepSleep();

    private void ReturnToNest_Click(object sender, RoutedEventArgs e) => _engine.ReturnToNest();

    // ── Teaching handlers ─────────────────────────────────────

    private void Teach_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new TeachDialog();
        dialog.Owner = this;
        if (dialog.ShowDialog() == true)
        {
            try
            {
                _engine.Teach(dialog.Question, dialog.Answer, dialog.StyleHint);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Teach] Error: {ex.Message}\n{ex.StackTrace}");
                MessageBox.Show(
                    $"Teaching failed:\n{ex.Message}",
                    "Teach Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }

    private void TeachReply_Click(object sender, RoutedEventArgs e)
    {
        if (_lastQuestion == null || _lastReply == null) return;

        var dialog = new TeachReplyDialog(_lastQuestion, _lastReply);
        dialog.Owner = this;
        if (dialog.ShowDialog() == true)
        {
            try
            {
                _engine.TeachReply(_lastQuestion, _lastReply, dialog.TargetReply, dialog.StyleHint);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TeachReply] Error: {ex.Message}\n{ex.StackTrace}");
                MessageBox.Show(
                    $"Reply correction failed:\n{ex.Message}",
                    "Teach Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }

    private void ApproveReply_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _engine.ApproveLastReply();
            ApproveReplyMenuItem.IsEnabled = false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ApproveReply] Error: {ex.Message}");
        }
    }

    private void ImportKnowledge_Click(object sender, RoutedEventArgs e)
    {
        var ofd = new OpenFileDialog
        {
            Filter = "Text files|*.txt;*.md|All files|*.*",
            Title = "Import knowledge for the creature"
        };

        if (ofd.ShowDialog() == true)
        {
            try
            {
                string content = System.IO.File.ReadAllText(ofd.FileName);
                string topic = System.IO.Path.GetFileNameWithoutExtension(ofd.FileName);
                int count = _engine.ImportKnowledge(content, topic);
                MessageBox.Show(
                    $"Imported {count} knowledge entries from:\n{ofd.FileName}",
                    "Knowledge Import",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to import:\n{ex.Message}",
                    "Import Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }

    // ── Status ────────────────────────────────────────────────

    private void Status_Click(object sender, RoutedEventArgs e)
    {
        var state = _engine.CurrentState;
        var soul = _engine.Soul;

        string moodIcon = state.CurrentMood switch
        {
            MoodType.Happy => ":)",
            MoodType.Sad => ":(",
            MoodType.Hungry => "(hungry)",
            MoodType.Sleepy => "(zzz)",
            MoodType.Playful => "(play!)",
            MoodType.Lonely => "(...)",
            MoodType.Anxious => "(?!)",
            _ => "(~)"
        };

        string status = $"{_engine.DNA.Name} {moodIcon}\n" +
                        $"Mood: {state.CurrentMood}\n" +
                        $"Hunger: {state.Hunger:P0}  Energy: {state.Energy:P0}\n" +
                        $"Boredom: {state.Boredom:P0}  Comfort: {state.Comfort:P0}\n" +
                        $"Attachment: {state.Attachment:P0}  Trust: {state.Trust:P0}\n" +
                        $"Arousal: {state.Arousal:P0}\n" +
                        $"In Nest: {(state.IsInNest ? "yes" : "no")}\n" +
                        $"Deep Sleep: {(_engine.IsInDeepSleep ? "yes" : "no")}\n" +
                        $"Mode: {state.UserMode}\n" +
                        $"Days Alive: {state.DaysSurvived}";

        if (soul != null)
        {
            status += $"\n\n── Soul ──\n" +
                      $"Episodes: {soul.State.TotalEpisodes}\n" +
                      $"Model Steps: {soul.State.TotalModelTrainSteps}\n" +
                      $"Avg Loss: {soul.State.AverageTrainLoss:F3}\n" +
                      $"Consolidations: {soul.State.ConsolidationCount}\n" +
                      $"Knowledge: {soul.Knowledge?.Count ?? 0} entries\n" +
                      $"Model Warmed: {(soul.IsModelWarmedUp ? "yes" : "no")}";
        }

        MessageBox.Show(status, "Pet Status", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        foreach (Window window in Application.Current.Windows)
        {
            if (window is ControlWindow ctrl) { ctrl.Activate(); return; }
        }
        MessageBox.Show(
            "Use the debug/control window for settings.\nEnable it in settings.json (showDebugWindow: true) and restart.",
            "Settings", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();

    protected override void OnClosed(EventArgs e)
    {
        _renderTimer.Stop();
        _utteranceTimer.Stop();
        _speechBubbleTimer.Stop();
        _mouseTrackTimer.Stop();
        _engine.StateChanged -= OnStateChanged;
        _engine.Utterance -= OnUtterance;
        _engine.DialogueReply -= OnDialogueReply;
        base.OnClosed(e);
        Application.Current.Shutdown();
    }
}
