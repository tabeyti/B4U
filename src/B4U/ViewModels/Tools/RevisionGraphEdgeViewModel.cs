using B4U.Models.RevisionGraph;
using B4U.ViewModels;
using ReactiveUI;

namespace B4U.ViewModels.Tools;

public sealed class RevisionGraphEdgeViewModel : ViewModelBase
{
    public RevisionGraphEdgeViewModel(
        RevisionGraphEdge edge,
        RevisionGraphNodeViewModel sourceNode,
        RevisionGraphNodeViewModel targetNode)
    {
        Edge = edge;
        SourceNode = sourceNode;
        TargetNode = targetNode;
        Output = sourceNode.OutputConnector;
        Input = targetNode.InputConnector;
        Output.IsConnected = true;
        Input.IsConnected = true;
        Stroke = GetStroke(edge.Kind);
        Label = GetLabel(edge);
        ToolTipText = DisplayText;
    }

    public RevisionGraphEdge Edge { get; }
    public RevisionGraphNodeViewModel SourceNode { get; }
    public RevisionGraphNodeViewModel TargetNode { get; }
    public RevisionGraphConnectorViewModel Output { get; }
    public RevisionGraphConnectorViewModel Input { get; }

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

    private bool _isVisible = true;
    public bool IsVisible
    {
        get => _isVisible;
        set => this.RaiseAndSetIfChanged(ref _isVisible, value);
    }

    public string Label { get; }

    private string _toolTipText = string.Empty;
    public string ToolTipText
    {
        get => _toolTipText;
        private set => this.RaiseAndSetIfChanged(ref _toolTipText, value);
    }

    public string DisplayText => $"{Label}: {SourceNode.RevisionSpec} -> {TargetNode.RevisionSpec}";

    public bool IsRelatedTo(RevisionGraphNodeViewModel node)
    {
        return SourceNode == node || TargetNode == node;
    }

    public void SetHighlightState(bool isHighlighted, bool hasActiveSelection)
    {
        if (!hasActiveSelection)
        {
            StrokeThickness = 2d;
            Opacity = 0.7d;
            return;
        }

        StrokeThickness = isHighlighted ? 3d : 1.5d;
        Opacity = isHighlighted ? 1d : 0.2d;
    }

    public void SetShowLabel(bool showLabel)
    {
        ToolTipText = showLabel ? DisplayText : string.Empty;
    }

    public static string GetStroke(RevisionGraphEdgeKind kind)
    {
        return kind switch
        {
            RevisionGraphEdgeKind.RevisionNext => "#2A9D8F",
            RevisionGraphEdgeKind.BranchFrom or RevisionGraphEdgeKind.BranchInto => "#3A86FF",
            RevisionGraphEdgeKind.MergeFrom or RevisionGraphEdgeKind.MergeInto => "#FB5607",
            RevisionGraphEdgeKind.CopyFrom or RevisionGraphEdgeKind.CopyInto => "#8338EC",
            RevisionGraphEdgeKind.DeleteFrom or RevisionGraphEdgeKind.DeleteInto => "#E63946",
            RevisionGraphEdgeKind.Undo or RevisionGraphEdgeKind.UndoneBy => "#FFBE0B",
            RevisionGraphEdgeKind.Rename => "#4CC9F0",
            RevisionGraphEdgeKind.Ignored => "#6C757D",
            _ => "#8D99AE"
        };
    }

    public static string GetKindDisplayName(RevisionGraphEdgeKind kind)
    {
        return kind switch
        {
            RevisionGraphEdgeKind.RevisionNext => "Revision Flow",
            RevisionGraphEdgeKind.BranchFrom => "Branch From",
            RevisionGraphEdgeKind.BranchInto => "Branch Into",
            RevisionGraphEdgeKind.MergeFrom => "Merge From",
            RevisionGraphEdgeKind.MergeInto => "Merge Into",
            RevisionGraphEdgeKind.CopyFrom => "Copy From",
            RevisionGraphEdgeKind.CopyInto => "Copy Into",
            RevisionGraphEdgeKind.DeleteFrom => "Delete From",
            RevisionGraphEdgeKind.DeleteInto => "Delete Into",
            RevisionGraphEdgeKind.Undo => "Undo",
            RevisionGraphEdgeKind.UndoneBy => "Undone By",
            RevisionGraphEdgeKind.Rename => "Rename",
            RevisionGraphEdgeKind.Ignored => "Ignored",
            _ => "Other"
        };
    }

    private static string GetLabel(RevisionGraphEdge edge)
    {
        if (!string.IsNullOrWhiteSpace(edge.How))
        {
            return edge.How;
        }

        return GetKindDisplayName(edge.Kind);
    }
}
