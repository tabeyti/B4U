using Avalonia.Media;

namespace B4U.LaneGrapher.LaneGraph;

/// <summary>
/// A directional connection between two <see cref="LaneNode"/>s. The lane graph control
/// renders this as an orthogonal line with a single arrowhead at the destination.
/// </summary>
public class LaneEdge
{
    public LaneEdge(LaneNode from, LaneNode to, object? content = null)
    {
        From    = from;
        To      = to;
        Content = content;
    }

    public LaneNode From    { get; }
    public LaneNode To      { get; }
    public object?  Content { get; set; }
    public IBrush?  Brush   { get; set; }
    public double?  Thickness { get; set; }
    public double?  Opacity { get; set; }
}
