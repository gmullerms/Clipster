using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Clipster.Core.Interfaces;

namespace Clipster.App.Views;

public partial class SpeechBubbleControl : UserControl
{
    private DispatcherTimer? _autoHideTimer;
    private TimeSpan? _pendingAutoHide;
    private bool _isHovering;
    private bool _isHiding;

    public SpeechBubbleControl()
    {
        InitializeComponent();
    }

    public void Show(string text, TimeSpan? autoHide = null, IReadOnlyList<BubbleAction>? actions = null)
    {
        _autoHideTimer?.Stop();
        _pendingAutoHide = autoHide;
        _isHiding = false;

        if (Resources["PopOutAnimation"] is Storyboard popOut)
            popOut.Stop(this);

        BubbleText.Text = text;
        ActionButtons.Items.Clear();

        if (actions != null && actions.Count > 0)
        {
            var primaryStyle = (Style)FindResource("PrimaryButton");
            var secondaryStyle = (Style)FindResource("SecondaryPillButton");

            for (int i = 0; i < actions.Count; i++)
            {
                var action = actions[i];
                var isPrimary = i == 0 && !action.Label.Equals("OK", StringComparison.OrdinalIgnoreCase);
                var btn = new Button
                {
                    Content = action.Label,
                    Style = isPrimary ? primaryStyle : secondaryStyle,
                    Margin = new Thickness(0, 0, 6, 4),
                    Padding = isPrimary ? new Thickness(12, 5.5, 12, 5.5) : new Thickness(10, 5, 10, 5),
                    FontSize = 11.5
                };
                var callback = action.Callback;
                btn.Click += (_, _) =>
                {
                    callback();
                    Hide();
                };
                ActionButtons.Items.Add(btn);
            }
            ActionButtons.Visibility = Visibility.Visible;
        }
        else
        {
            ActionButtons.Visibility = Visibility.Collapsed;
        }

        Visibility = Visibility.Visible;

        if (Resources["PopInAnimation"] is Storyboard popIn)
            popIn.Begin(this, true);

        if (autoHide.HasValue && !_isHovering)
            StartAutoHideTimer(autoHide.Value);
    }

    public void Hide()
    {
        _autoHideTimer?.Stop();
        _pendingAutoHide = null;

        if (Visibility != Visibility.Visible || _isHiding)
            return;

        _isHiding = true;
        if (Resources["PopOutAnimation"] is Storyboard popOut)
        {
            EventHandler? handler = null;
            handler = (_, _) =>
            {
                popOut.Completed -= handler;
                if (_isHiding)
                {
                    Visibility = Visibility.Collapsed;
                    _isHiding = false;
                }
            };
            popOut.Completed += handler;
            popOut.Begin(this, true);
        }
        else
        {
            Visibility = Visibility.Collapsed;
            _isHiding = false;
        }
    }

    private void StartAutoHideTimer(TimeSpan duration)
    {
        _autoHideTimer?.Stop();
        _autoHideTimer = new DispatcherTimer { Interval = duration };
        _autoHideTimer.Tick += (_, _) =>
        {
            _autoHideTimer.Stop();
            Hide();
        };
        _autoHideTimer.Start();
    }

    private void Bubble_MouseEnter(object sender, MouseEventArgs e)
    {
        _isHovering = true;
        _autoHideTimer?.Stop();
    }

    private void Bubble_MouseLeave(object sender, MouseEventArgs e)
    {
        _isHovering = false;
        if (_pendingAutoHide.HasValue && Visibility == Visibility.Visible && !_isHiding)
        {
            StartAutoHideTimer(TimeSpan.FromSeconds(Math.Min(4, _pendingAutoHide.Value.TotalSeconds)));
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }
}
