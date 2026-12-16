using B4U.Models.Streams;
using B4U.ViewModels;
using ReactiveUI;

namespace B4U.ViewModels.Tools.Streams;

public sealed class StreamGraphEdgeViewModel : ViewModelBase
{
    public StreamGraphEdgeViewModel(
        StreamGraphEdge edge,
        StreamGraphNodeViewModel parentNode,
        StreamGraphNodeViewModel childNode)
    {
        Edge = edge;
        ParentNode = parentNode;
        ChildNode = childNode;
        Output = parentNode.OutputConnector;
        Input = childNode.InputConnector;
        Output.IsConnected = true;
        Input.IsConnected = true;
        Stroke = GetStroke(childNode.Type);
        ToolTipText = $"{parentNode.Path} -> {childNode.Path}";
    }

    public StreamGraphEdge Edge { get; }
    public StreamGraphNodeViewModel ParentNode { get; }
    public StreamGraphNodeViewModel ChildNode { get; }
    public StreamGraphConnectorViewModel Output { get; }
    public StreamGraphConnectorViewModel Input { get; }

    // Edge render state uses private setters; keep manual setters until generator setter modifiers are adopted.
    private string _stroke = "#8D99AE";
    public string Stroke
    {
        get => _stroke;
        private set => this.RaiseAndSetIfChanged(ref _stroke, value);
    }

    private double _strokeThickness = 2d;
    public double StrokeThickness
    {
        get => _strokeThickness;
        private set => this.RaiseAndSetIfChanged(ref _strokeThickness, value);
    }

    private double _opacity = 0.7d;
    public double Opacity
    {
        get => _opacity;
        private set => this.RaiseAndSetIfChanged(ref _opacity, value);
    }

    public string ToolTipText { get; }

    public bool IsRelatedTo(StreamGraphNodeViewModel node)
    {
        return ParentNode == node || ChildNode == node;
    }

    public void SetHighlightState(bool isHighlighted, bool hasActiveSelection)
    {
        if (!hasActiveSelection)
        {
            StrokeThickness = 2d;
            Opacity = 0.7d;
            return;
        }

        StrokeThickness = isHighlighted ? 3d : 1.25d;
        Opacity = isHighlighted ? 1d : 0.18d;
    }

    private static string GetStroke(string streamType)
    {
        if (streamType.Contains("release", System.StringComparison.OrdinalIgnoreCase)
            || streamType.Contains("sparserel", System.StringComparison.OrdinalIgnoreCase))
        {
            return "#FB8500";
        }

        if (streamType.Contains("development", System.StringComparison.OrdinalIgnoreCase)
            || streamType.Contains("sparsedev", System.StringComparison.OrdinalIgnoreCase))
        {
            return "#3A86FF";
        }

        if (streamType.Contains("virtual", System.StringComparison.OrdinalIgnoreCase))
        {
            return "#6C757D";
        }

        if (streamType.Contains("task", System.StringComparison.OrdinalIgnoreCase))
        {
            return "#2A9D8F";
        }

        return "#8D99AE";
    }
}
