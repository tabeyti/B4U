using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;

namespace B4U.LaneGrapher.LaneGraph;

/// <summary>
/// A directional connection between two <see cref="LaneNode"/>s. The lane graph control
/// renders this as an orthogonal line with a single arrowhead at the destination.
/// </summary>
public class LaneEdge : INotifyPropertyChanged
{
    public LaneEdge(LaneNode from, LaneNode to, object? content = null)
    {
        From    = from;
        To      = to;
        Content = content;
    }

    public LaneNode From { get; }
    public LaneNode To { get; }

    private object? _content;
    public object? Content
    {
        get => _content;
        set { if (!Equals(_content, value)) { _content = value; OnPropertyChanged(); } }
    }

    private IBrush? _brush;
    public IBrush? Brush
    {
        get => _brush;
        set { if (!Equals(_brush, value)) { _brush = value; OnPropertyChanged(); } }
    }

    private double? _thickness;
    public double? Thickness
    {
        get => _thickness;
        set { if (_thickness != value) { _thickness = value; OnPropertyChanged(); } }
    }

    private double? _opacity;
    public double? Opacity
    {
        get => _opacity;
        set { if (_opacity != value) { _opacity = value; OnPropertyChanged(); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
