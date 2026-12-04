using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Clipster.Core.Models;

public enum ChatRole
{
    System,
    User,
    Assistant
}

public class ChatMessage : INotifyPropertyChanged
{
    private string _content = string.Empty;

    public ChatRole Role { get; init; }

    public string Content
    {
        get => _content;
        set
        {
            if (_content == value) return;
            _content = value;
            OnPropertyChanged();
        }
    }

    public DateTime Timestamp { get; init; } = DateTime.Now;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
