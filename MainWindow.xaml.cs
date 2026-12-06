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
    private bool _isExpanded;

    public MainWindow()
    {
        InitializeComponent();

        _collapseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };
        _collapseTimer.Tick += CollapseTimer_Tick;

        Loaded += MainWindow_Loaded;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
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
