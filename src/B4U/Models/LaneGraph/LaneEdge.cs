using Avalonia.Media;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace B4U.Models.LaneGraph;

/// <summary>
/// A directional connection between two lane nodes.
/// </summary>
public class LaneEdge : INotifyPropertyChanged
{
    private object? _content;
    private IBrush? _brush;
    private double? _thickness;
    private double? _opacity;

    public LaneEdge(LaneNode from, LaneNode to, object? content = null)
    {
        From = from;
        To = to;
        _content = content;
    }

    public LaneNode From { get; }

    public LaneNode To { get; }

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

    public IBrush? Brush
    {
        get => _brush;
        set
        {
            if (!Equals(_brush, value))
            {
                _brush = value;
                OnPropertyChanged();
            }
        }
    }

    public double? Thickness
    {
        get => _thickness;
        set
        {
            if (_thickness != value)
            {
                _thickness = value;
                OnPropertyChanged();
            }
        }
    }

    public double? Opacity
    {
        get => _opacity;
        set
        {
            if (_opacity != value)
            {
                _opacity = value;
                OnPropertyChanged();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
