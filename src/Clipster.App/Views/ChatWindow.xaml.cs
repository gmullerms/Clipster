using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Clipster.ViewModels;

namespace Clipster.App.Views;

public partial class ChatWindow : Window
{
    private readonly ChatViewModel _viewModel;

    public ChatWindow(ChatViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _viewModel.Messages.CollectionChanged += Messages_CollectionChanged;
        _viewModel.StreamingUpdate += OnStreamingUpdate;
        Loaded += (_, _) =>
        {
            if (Resources["WindowFadeIn"] is Storyboard sb)
                sb.Begin(this);
            InputBox.Focus();
        };

        // Enable drag-drop with visual cue
        AllowDrop = true;
        Drop += OnDrop;
        DragOver += OnDragOver;
        DragEnter += OnDragEnter;
        DragLeave += OnDragLeave;
    }

    private void Messages_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Dispatcher.InvokeAsync(() =>
        {
            MessageScroller.ScrollToEnd();
        }, DispatcherPriority.Background);
    }

    private void OnStreamingUpdate(object? sender, string text)
    {
        Dispatcher.InvokeAsync(() =>
        {
            MessageScroller.ScrollToEnd();
        }, DispatcherPriority.Background);
    }

    private void InputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            if (_viewModel.SendCommand.CanExecute(null))
            {
                _viewModel.SendCommand.Execute(null);
            }
            e.Handled = true;
        }
    }

    private void CopyMessageButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string text && !string.IsNullOrEmpty(text))
        {
            try
            {
                Clipboard.SetText(text);
                btn.Content = "Copied ✓";
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
                timer.Tick += (_, _) =>
                {
                    btn.Content = "Copy";
                    timer.Stop();
                };
                timer.Start();
            }
            catch
            {
                // Ignore clipboard lock
            }
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        else
            DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
            DragDropOverlay.Visibility = Visibility.Visible;
    }

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        DragDropOverlay.Visibility = Visibility.Collapsed;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        DragDropOverlay.Visibility = Visibility.Collapsed;
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop)!;
            _viewModel.HandleFileDropCommand.Execute(files);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.Messages.CollectionChanged -= Messages_CollectionChanged;
        _viewModel.StreamingUpdate -= OnStreamingUpdate;
        base.OnClosed(e);
    }
}
