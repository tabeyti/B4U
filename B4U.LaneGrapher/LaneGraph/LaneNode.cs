using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace B4U.LaneGrapher.LaneGraph;

/// <summary>
/// A glyph placed at a discrete (lane, column) cell. Spans a contiguous range of columns when
/// <see cref="ColumnSpan"/> &gt; 1 (for example, an item across multiple days).
/// </summary>
public class LaneNode : INotifyPropertyChanged
{
    public LaneNode(object lane, int firstColumn, int columnSpan = 1, object? content = null)
    {
        _laneKey     = lane;
        _firstColumn = firstColumn;
        _columnSpan  = columnSpan < 1 ? 1 : columnSpan;
        _content     = content;
    }

    private object _laneKey;
    public object LaneKey
    {
        get => _laneKey;
        set { if (!Equals(_laneKey, value)) { _laneKey = value; OnPropertyChanged(); } }
    }

    private int _firstColumn;
    public int FirstColumn
    {
        get => _firstColumn;
        set { if (_firstColumn != value) { _firstColumn = value; OnPropertyChanged(); OnPropertyChanged(nameof(LastColumn)); } }
    }

    private int _columnSpan;
    public int ColumnSpan
    {
        get => _columnSpan;
        set { var v = value < 1 ? 1 : value; if (_columnSpan != v) { _columnSpan = v; OnPropertyChanged(); OnPropertyChanged(nameof(LastColumn)); } }
    }

    public int LastColumn => _firstColumn + _columnSpan - 1;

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
