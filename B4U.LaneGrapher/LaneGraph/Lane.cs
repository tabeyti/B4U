using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace B4U.LaneGrapher.LaneGraph;

/// <summary>
/// A single horizontal row in the graph (a branch / stream / virtual stream / category).
/// Lanes are addressed by zero-based index in <see cref="LaneGraphModel.Lanes"/>;
/// <see cref="Key"/> is an opaque identity that consumers use to attach nodes/edges
/// without depending on collection order.
/// </summary>
public class Lane : INotifyPropertyChanged
{
    public Lane(object key, object? content = null)
    {
        _key     = key;
        _content = content;
    }

    private object _key;
    public object Key
    {
        get => _key;
        set { if (!Equals(_key, value)) { _key = value; OnPropertyChanged(); } }
    }

    private object? _content;
    public object? Content
    {
        get => _content;
        set { if (!Equals(_content, value)) { _content = value; OnPropertyChanged(); } }
    }

    private bool _isVisible = true;
    public bool IsVisible
    {
        get => _isVisible;
        set { if (_isVisible != value) { _isVisible = value; OnPropertyChanged(); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
