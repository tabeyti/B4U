using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace B4U.Models.LaneGraph;

/// <summary>
/// A glyph placed at a discrete lane and column range.
/// </summary>
public class LaneNode : INotifyPropertyChanged
{
    private object _laneKey;
    private int _firstColumn;
    private int _columnSpan;
    private object? _content;
    private bool _isVisible = true;

    public LaneNode(object lane, int firstColumn, int columnSpan = 1, object? content = null)
    {
        _laneKey = lane;
        _firstColumn = firstColumn;
        _columnSpan = columnSpan < 1 ? 1 : columnSpan;
        _content = content;
    }

    public object LaneKey
    {
        get => _laneKey;
        set
        {
            if (!Equals(_laneKey, value))
            {
                _laneKey = value;
                OnPropertyChanged();
            }
        }
    }

    public int FirstColumn
    {
        get => _firstColumn;
        set
        {
            if (_firstColumn != value)
            {
                _firstColumn = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LastColumn));
            }
        }
    }

    public int ColumnSpan
    {
        get => _columnSpan;
        set
        {
            int span = value < 1 ? 1 : value;
            if (_columnSpan != span)
            {
                _columnSpan = span;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LastColumn));
            }
        }
    }

    public int LastColumn => _firstColumn + _columnSpan - 1;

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
