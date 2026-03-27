using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WindowsPet.Domain.Enums;
using WindowsPet.Domain.Models;
using WindowsPet.Engine;
using WindowsPet.Renderer;

namespace WindowsPet.App.Views;

public partial class NestWindow : Window
{
    private readonly ILifeEngine _engine;
    private readonly AppSettings _settings;
    private readonly List<MemoItem> _memos;
    private readonly Action _onMemosChanged;

    public NestWindow(ILifeEngine engine, AppSettings settings, List<MemoItem> memos, Action onMemosChanged)
    {
        InitializeComponent();

        _engine = engine;
        _settings = settings;
        _memos = memos;
        _onMemosChanged = onMemosChanged;

        Topmost = _settings.TopMost;
        Left = _settings.NestPositionX;
        Top = _settings.NestPositionY;

        RenderNest();
        UpdateMemoIndicator();
        SyncModeCheckmarks();
    }

    private void RenderNest()
    {
        var nestFrame = PixelNestSprites.CreateNestFrame();
        int scale = Math.Max(1, (int)Math.Round(_settings.NestScale));
        var renderer = new PetRenderer(scale);
        var bitmap = renderer.RenderFrame(nestFrame, FacingDirection.Right, scale);
        NestImage.Source = bitmap;
    }

    private void UpdateMemoIndicator()
    {
        var activeMemos = _memos.Where(m => !m.Reminded).ToList();
        if (activeMemos.Count > 0)
        {
            MemoIndicator.Text = $"notes: {activeMemos.Count}";
            MemoIndicator.Visibility = Visibility.Visible;
        }
        else
        {
            MemoIndicator.Visibility = Visibility.Collapsed;
        }
    }

    private void SyncModeCheckmarks()
    {
        var mode = _engine.CurrentState.UserMode;
        QuietModeItem.IsChecked = mode == UserMode.Quiet;
        AffectionateModeItem.IsChecked = mode == UserMode.Affectionate;
    }

    // ── Mouse interactions ────────────────────────────────────────

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            // Double-click nest = call cat home (in-world interaction)
            _engine.ReturnToNest();
        }
        else if (e.ClickCount == 1)
        {
            DragMove();
            _settings.NestPositionX = Left;
            _settings.NestPositionY = Top;
            // Update DNA nest coordinates so the cat knows where home is
            _engine.DNA.FavoriteNestX = Left + ActualWidth / 2;
            _engine.DNA.FavoriteNestY = Top + ActualHeight / 2;
        }
    }

    // ── Context menu handlers ─────────────────────────────────────

    private void CallHome_Click(object sender, RoutedEventArgs e)
    {
        _engine.ReturnToNest();
    }

    private void LeaveFood_Click(object sender, RoutedEventArgs e)
    {
        _engine.Feed();
    }

    private void LeaveNote_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new NoteDialog();
        dialog.Owner = this;
        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.NoteText))
        {
            _memos.Add(new MemoItem { Text = dialog.NoteText.Trim() });
            UpdateMemoIndicator();
            _onMemosChanged();
        }
    }

    private void ViewNotes_Click(object sender, RoutedEventArgs e)
    {
        if (_memos.Count == 0)
        {
            MessageBox.Show("No notes in the nest yet.", "Notes", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var lines = _memos
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => $"[{m.CreatedAt:MM/dd HH:mm}] {m.Text}{(m.Reminded ? " (done)" : "")}")
            .ToList();

        MessageBox.Show(
            string.Join("\n", lines),
            $"Notes ({_memos.Count})",
            MessageBoxButton.OK,
            MessageBoxImage.None);
    }

    private void QuietMode_Click(object sender, RoutedEventArgs e)
    {
        var state = _engine.CurrentState;
        if (QuietModeItem.IsChecked)
        {
            state.UserMode = UserMode.Quiet;
            AffectionateModeItem.IsChecked = false;
            _engine.SetUserMode(UserMode.Quiet);
        }
        else
        {
            state.UserMode = UserMode.Normal;
            _engine.SetUserMode(UserMode.Normal);
        }
    }

    private void AffectionateMode_Click(object sender, RoutedEventArgs e)
    {
        var state = _engine.CurrentState;
        if (AffectionateModeItem.IsChecked)
        {
            state.UserMode = UserMode.Affectionate;
            QuietModeItem.IsChecked = false;
            _engine.SetUserMode(UserMode.Affectionate);
        }
        else
        {
            state.UserMode = UserMode.Normal;
            _engine.SetUserMode(UserMode.Normal);
        }
    }

    private void ReturnToNest_Click(object sender, RoutedEventArgs e)
    {
        _engine.ReturnToNest();
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        // Closing the nest window shuts down the entire app
        Application.Current.Shutdown();
    }
}
