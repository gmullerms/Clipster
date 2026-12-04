using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Clipster.Core.Events;
using Clipster.Core.Interfaces;
using Clipster.Core.Models;
using Clipster.Services.Animation;
using Clipster.Services.Clipboard;
using Clipster.ViewModels;

namespace Clipster.App.Views;

public partial class ClipsterOverlayWindow : Window
{
    private readonly ClipsterOverlayViewModel _viewModel;
    private readonly IWindowManager _windowManager;
    private readonly IAnimationService _animationService;
    private readonly ISettingsService _settingsService;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    private readonly IClipboardService? _clipboardService;
    private readonly ITipService? _tipService;
    private DispatcherTimer? _topmostTimer;
    private DispatcherTimer? _eyeTrackTimer;
    private DateTime _lastMouseDown;
    private double _lastBubbleHeight;
    private double _currentEyeX;
    private double _currentEyeY;

    public ClipsterOverlayWindow(
        ClipsterOverlayViewModel viewModel,
        IWindowManager windowManager,
        IAnimationService animationService,
        ISettingsService settingsService,
        IClipboardService? clipboardService = null,
        ITipService? tipService = null)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _windowManager = windowManager;
        _animationService = animationService;
        _settingsService = settingsService;
        _clipboardService = clipboardService;
        _tipService = tipService;
        DataContext = viewModel;

        // Subscribe to animation state changes
        _animationService.StateChanged += OnAnimationStateChanged;

        // Subscribe to character completion events
        VectorClipster.AnimationCompleted += OnCharacterAnimationCompleted;
        ClassicClipster.AnimationCompleted += OnCharacterAnimationCompleted;

        // Subscribe to settings changes for character style
        _settingsService.SettingsChanged += OnSettingsChanged;

        // Subscribe to clipboard changes
        if (_clipboardService != null)
            _clipboardService.ClipboardChanged += OnClipboardChanged;

        // Subscribe to proactive tips
        if (_tipService != null)
            _tipService.TipReady += OnTipReady;

        Loaded += OnLoaded;
        Closed += OnClosed;
        SpeechBubble.SizeChanged += OnSpeechBubbleSizeChanged;
        SpeechBubble.IsVisibleChanged += OnSpeechBubbleVisibilityChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Apply character style
        ApplyCharacterStyle(_settingsService.Settings.CharacterStyle);

        // Position: use saved position if within screen bounds, else default to bottom-right
        var workArea = SystemParameters.WorkArea;
        var posX = _viewModel.PositionX;
        var posY = _viewModel.PositionY;
        var onScreen = !double.IsNaN(posX) && !double.IsNaN(posY)
                       && posX >= workArea.Left - 20 && posX <= workArea.Right
                       && posY >= workArea.Top - 20 && posY <= workArea.Bottom;

        if (onScreen)
        {
            Left = posX;
            Top = posY;
        }
        else
        {
            Left = workArea.Right - ActualWidth - 28;
            Top = workArea.Bottom - ActualHeight - 24;
        }

        // Enforce topmost via Win32 and keep enforcing periodically
        EnforceTopmost();
        _topmostTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _topmostTimer.Tick += (_, _) => EnforceTopmost();
        _topmostTimer.Start();

        // Subtle cursor-tracking eyes while idle
        _eyeTrackTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
        _eyeTrackTimer.Tick += (_, _) => UpdateEyeTracking();
        _eyeTrackTimer.Start();

        // Start clipboard monitoring
        if (_clipboardService != null && _settingsService.Settings.EnableClipboardMonitoring)
        {
            var helper = new WindowInteropHelper(this);
            _clipboardService.StartMonitoring(helper.Handle);
        }

        // Start proactive tips
        if (_tipService != null && _settingsService.Settings.EnableProactiveTips)
        {
            var s = _settingsService.Settings;
            _tipService.ConfigureInterval(
                TimeSpan.FromMinutes(s.TipIntervalMinMinutes),
                TimeSpan.FromMinutes(s.TipIntervalMaxMinutes));
            _tipService.Start();
        }

        // Play greeting animation then show bubble
        _animationService.PlayOnce(AnimationState.Greeting, () =>
        {
            Dispatcher.Invoke(() =>
            {
                _windowManager.ShowBubble(
                    "Hi! I'm Clipster! Click me to chat, or press Ctrl+Shift+Space for a quick prompt.",
                    TimeSpan.FromSeconds(8));
            });
        });
    }

    private void UpdateEyeTracking()
    {
        if (!IsVisible || _animationService.CurrentState != AnimationState.Idle)
            return;

        if (!GetCursorPos(out var cursor))
            return;

        try
        {
            var eyeAnchor = CharacterHost.PointToScreen(
                new Point(CharacterHost.ActualWidth * 0.5, CharacterHost.ActualHeight * 0.36));

            var dx = cursor.X - eyeAnchor.X;
            var dy = cursor.Y - eyeAnchor.Y;
            var dist = Math.Sqrt(dx * dx + dy * dy);

            double targetX = 0;
            double targetY = 0;
            if (dist > 8)
            {
                // Smoothly saturate gaze over ~320px distance
                var strength = Math.Min(1.0, dist / 320.0);
                targetX = (dx / dist) * 3.0 * strength;
                targetY = (dy / dist) * 2.5 * strength;
            }

            // Gentle lerp for organic eye motion
            _currentEyeX += (targetX - _currentEyeX) * 0.22;
            _currentEyeY += (targetY - _currentEyeY) * 0.22;

            if (_settingsService.Settings.CharacterStyle == CharacterStyle.Modern)
                VectorClipster.SetEyeOffset(_currentEyeX, _currentEyeY);
            else
                ClassicClipster.SetEyeOffset(_currentEyeX, _currentEyeY);
        }
        catch
        {
            // Ignore transient visual-tree detach during shutdown
        }
    }

    private void OnSpeechBubbleSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded) return;
        AdjustTopForBubbleHeight(SpeechBubble.Visibility == Visibility.Visible ? e.NewSize.Height + SpeechBubble.Margin.Bottom : 0);
    }

    private void OnSpeechBubbleVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsLoaded) return;
        var newHeight = SpeechBubble.Visibility == Visibility.Visible
            ? SpeechBubble.ActualHeight + SpeechBubble.Margin.Bottom
            : 0;
        AdjustTopForBubbleHeight(newHeight);
    }

    private void AdjustTopForBubbleHeight(double newBubbleHeight)
    {
        var delta = newBubbleHeight - _lastBubbleHeight;
        if (Math.Abs(delta) < 0.5) return;

        _lastBubbleHeight = newBubbleHeight;
        var workArea = SystemParameters.WorkArea;
        var targetTop = Top - delta;
        Top = Math.Max(workArea.Top + 4, Math.Min(targetTop, workArea.Bottom - CharacterHost.ActualHeight));
    }

    private void EnforceTopmost()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _topmostTimer?.Stop();
        _eyeTrackTimer?.Stop();
        SpeechBubble.SizeChanged -= OnSpeechBubbleSizeChanged;
        SpeechBubble.IsVisibleChanged -= OnSpeechBubbleVisibilityChanged;
        _tipService?.Stop();
        if (_tipService != null)
            _tipService.TipReady -= OnTipReady;
        _clipboardService?.StopMonitoring();
        if (_clipboardService != null)
            _clipboardService.ClipboardChanged -= OnClipboardChanged;
        _animationService.StateChanged -= OnAnimationStateChanged;
        VectorClipster.AnimationCompleted -= OnCharacterAnimationCompleted;
        ClassicClipster.AnimationCompleted -= OnCharacterAnimationCompleted;
        _settingsService.SettingsChanged -= OnSettingsChanged;
    }

    private void OnTipReady(object? sender, TipReadyEventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            if (!_settingsService.Settings.EnableProactiveTips)
                return;

            var actions = new List<BubbleAction>
            {
                new() { Label = "Tell me more", Callback = () => _windowManager.ShowChat(e.TipText + "\n\nTell me more about this!") },
                new() { Label = "Thanks!", Callback = () => _windowManager.HideBubble() },
                new() { Label = "Shh (1 hr)", Callback = () => { _tipService?.Snooze(TimeSpan.FromHours(1)); _windowManager.HideBubble(); } },
            };

            _animationService.PlayOnce(AnimationState.Greeting);
            _windowManager.ShowBubble(e.TipText, TimeSpan.FromSeconds(20), actions);
        });
    }

    private void OnClipboardChanged(object? sender, ClipboardChangedEventArgs e)
    {
        if (!_settingsService.Settings.EnableClipboardMonitoring)
            return;

        Dispatcher.Invoke(() =>
        {
            var (message, actions) = ClipboardSuggestionProvider.GetSuggestions(
                e.Content,
                prompt => _windowManager.ShowChat(prompt));

            _animationService.PlayOnce(AnimationState.Pointing);
            _windowManager.ShowBubble(message, TimeSpan.FromSeconds(15), actions);
        });
    }

    private void OnAnimationStateChanged(object? sender, AnimationState state)
    {
        Dispatcher.Invoke(() =>
        {
            if (_settingsService.Settings.CharacterStyle == CharacterStyle.Modern)
                VectorClipster.PlayState(state);
            else
                ClassicClipster.PlayState(state);
        });
    }

    private void OnCharacterAnimationCompleted(object? sender, EventArgs e)
    {
        if (_animationService is AnimationService service)
        {
            service.OnAnimationCompleted();
        }
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.Invoke(() => ApplyCharacterStyle(_settingsService.Settings.CharacterStyle));
    }

    private void ApplyCharacterStyle(CharacterStyle style)
    {
        if (style == CharacterStyle.Modern)
        {
            VectorClipster.Visibility = Visibility.Visible;
            ClassicClipster.Visibility = Visibility.Collapsed;
            VectorClipster.PlayState(_animationService.CurrentState);
        }
        else
        {
            VectorClipster.Visibility = Visibility.Collapsed;
            ClassicClipster.Visibility = Visibility.Visible;
            ClassicClipster.PlayState(_animationService.CurrentState);
        }
    }

    public void ShowSpeechBubble(string text, TimeSpan? autoHide = null, IReadOnlyList<BubbleAction>? actions = null)
    {
        SpeechBubble.Show(text, autoHide, actions);
    }

    public void HideSpeechBubble()
    {
        SpeechBubble.Hide();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _lastMouseDown = DateTime.Now;
        DragMove();
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _viewModel.PositionX = Left;
        _viewModel.PositionY = Top + _lastBubbleHeight;
        _viewModel.SavePositionCommand.Execute(null);
    }

    private void Clipster_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if ((DateTime.Now - _lastMouseDown).TotalMilliseconds < 200)
        {
            _animationService.PlayOnce(AnimationState.Greeting);
            _windowManager.ShowChat();
        }
    }
}
