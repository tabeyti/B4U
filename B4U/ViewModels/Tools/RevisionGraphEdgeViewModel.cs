using B4U.Models.RevisionGraph;
using B4U.ViewModels;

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
    }

    public RevisionGraphEdge Edge { get; }
    public RevisionGraphNodeViewModel SourceNode { get; }
    public RevisionGraphNodeViewModel TargetNode { get; }
    public RevisionGraphConnectorViewModel Output { get; }
    public RevisionGraphConnectorViewModel Input { get; }
}
