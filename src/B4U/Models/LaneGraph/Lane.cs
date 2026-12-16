using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace B4U.Models.LaneGraph;

/// <summary>
/// A single horizontal row in a lane graph.
/// </summary>
public class Lane : INotifyPropertyChanged
{
    private object _key;
    private object? _content;
    private bool _isVisible = true;

    public Lane(object key, object? content = null)
    {
        _key = key;
        _content = content;
    }

    public object Key
    {
        get => _key;
        set
        {
            if (!Equals(_key, value))
            {
                _key = value;
                OnPropertyChanged();
            }
        }
    }

    public object? Content
    {
        get => _content;
        set
        {
            if (!Equals(_content, value))
            {
                _content = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_isVisible != value)
            {
                _isVisible = value;
                OnPropertyChanged();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
