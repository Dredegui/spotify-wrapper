using System.Windows;
using System.ComponentModel;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SpotifyWrapper;

public partial class MainWindow : Window
{
    private const double CollapsedHeight = 28;
    private const double ExpandedHeight = 132;
    private readonly DispatcherTimer _collapseTimer;
    private readonly DispatcherTimer _progressTimer;
    private readonly WindowsMediaSessionService _mediaService = new();
    private MediaSessionSnapshot _snapshot = new("Nothing is playing", "Start playback in a media app", false, TimeSpan.Zero, TimeSpan.Zero, false);
    private bool _isExpanded;

    public MainWindow()
    {
        InitializeComponent();

        _collapseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };
        _collapseTimer.Tick += CollapseTimer_Tick;

        _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _progressTimer.Tick += async (_, _) => await _mediaService.RefreshAsync();
        _mediaService.SnapshotChanged += MediaService_SnapshotChanged;

        Loaded += MainWindow_Loaded;
        Closed += MainWindow_Closed;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (DesignerProperties.GetIsInDesignMode(this))
        {
            return;
        }

        Width = SystemParameters.PrimaryScreenWidth;
        Left = 0;
        Top = 0;
        TopBar.Width = Math.Min(520, Width * 0.32);
        PlayerPanel.Width = Math.Min(500, Math.Max(320, Width - 32));
        Height = CollapsedHeight;
        try
        {
            await _mediaService.InitializeAsync();
            _progressTimer.Start();
        }
        catch
        {
            TrackTitle.Text = "Windows media controls unavailable";
            TrackArtist.Text = "This Windows version could not provide a media session";
        }
    }

    private void MediaService_SnapshotChanged(MediaSessionSnapshot snapshot)
    {
        Dispatcher.Invoke(() =>
        {
            _snapshot = snapshot;
            TrackTitle.Text = snapshot.Title;
            TrackArtist.Text = snapshot.Artist;
            PlayPauseIcon.Data = snapshot.IsPlaying
                ? System.Windows.Media.Geometry.Parse("M6,5 L10,5 L10,19 L6,19 Z M14,5 L18,5 L18,19 L14,19 Z")
                : System.Windows.Media.Geometry.Parse("M8,5 L20,12 L8,19 Z");
            PlayPauseButton.ToolTip = snapshot.IsPlaying ? "Pause" : "Play";
            PreviousButtonEnabled = snapshot.HasSession;
            PlayPauseButton.IsEnabled = snapshot.HasSession;
            NextButtonEnabled = snapshot.HasSession;
            UpdateProgress();
        });
    }

    private void UpdateProgress()
    {
        var ratio = _snapshot.Duration > TimeSpan.Zero
            ? Math.Clamp(_snapshot.Position.TotalSeconds / _snapshot.Duration.TotalSeconds, 0, 1)
            : 0;
        ProgressFill.Width = ProgressTrack.ActualWidth * ratio;
    }

    private bool PreviousButtonEnabled
    {
        set { if (PreviousButton is not null) PreviousButton.IsEnabled = value; }
    }

    private bool NextButtonEnabled
    {
        set { if (NextButton is not null) NextButton.IsEnabled = value; }
    }

    private async void MainWindow_Closed(object? sender, EventArgs e)
    {
        _progressTimer.Stop();
        await _mediaService.DisposeAsync();
    }

    private async void PlayPause_Click(object sender, RoutedEventArgs e) => await RunMediaCommandAsync(_mediaService.TogglePlaybackAsync);
    private async void Previous_Click(object sender, RoutedEventArgs e) => await RunMediaCommandAsync(_mediaService.PreviousAsync);
    private async void Next_Click(object sender, RoutedEventArgs e) => await RunMediaCommandAsync(_mediaService.NextAsync);

    private static async Task RunMediaCommandAsync(Func<Task> command)
    {
        try { await command(); }
        catch { /* The active media session may close between a click and the command. */ }
    }

    private void Window_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _collapseTimer.Stop();
        if (!_isExpanded)
        {
            Expand();
        }
    }

    private void Window_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _collapseTimer.Stop();
        _collapseTimer.Start();
    }

    private void LayoutRoot_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isExpanded)
        {
            return;
        }

        if (HoverRegion.IsMouseOver || TopBar.IsMouseOver || PlayerPanel.IsMouseOver)
        {
            _collapseTimer.Stop();
        }
        else if (!_collapseTimer.IsEnabled)
        {
            _collapseTimer.Start();
        }
    }

    private void CollapseTimer_Tick(object? sender, EventArgs e)
    {
        _collapseTimer.Stop();
        if (!HoverRegion.IsMouseOver && !TopBar.IsMouseOver && !PlayerPanel.IsMouseOver && _isExpanded)
        {
            Collapse();
        }
    }

    private void Expand()
    {
        _isExpanded = true;
        AnimateHeight(ExpandedHeight);

        TopBar.BeginAnimation(OpacityProperty, new DoubleAnimation
        {
            To = 0,
            Duration = TimeSpan.FromMilliseconds(150),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });

        PlayerPanel.BeginAnimation(OpacityProperty, new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(180),
            BeginTime = TimeSpan.FromMilliseconds(35),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
        PlayerPanel.RenderTransform.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(-10, 0, TimeSpan.FromMilliseconds(180))
            {
                BeginTime = TimeSpan.FromMilliseconds(35),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
    }

    private void Collapse()
    {
        _isExpanded = false;
        TopBar.BeginAnimation(OpacityProperty, new DoubleAnimation
        {
            To = 1,
            Duration = TimeSpan.FromMilliseconds(150),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
        PlayerPanel.BeginAnimation(OpacityProperty, new DoubleAnimation
        {
            To = 0,
            Duration = TimeSpan.FromMilliseconds(100)
        });
        AnimateHeight(CollapsedHeight, TimeSpan.FromMilliseconds(150));
    }

    private void AnimateHeight(double target, TimeSpan? duration = null)
    {
        var animation = new DoubleAnimation
        {
            From = ActualHeight,
            To = target,
            Duration = duration ?? TimeSpan.FromMilliseconds(180),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        animation.Completed += (_, _) =>
        {
            BeginAnimation(HeightProperty, null);
            Height = target;
        };
        BeginAnimation(HeightProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown();
    }
}
