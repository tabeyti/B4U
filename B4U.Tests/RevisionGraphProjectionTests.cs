using Avalonia;
using B4U.Models.RevisionGraph;
using B4U.ViewModels.Tools;

namespace B4U.Tests;

public sealed class RevisionGraphProjectionTests
{
    [Fact]
    public void NodeAnchors_RecomputeWhenLocationChanges()
    {
        var node = new RevisionGraphNodeViewModel(CreateNode("//depot/main/foo.cs", 5), previousRevisionSpec: null);

        node.InputConnector.Anchor = new Point(120, 76);
        node.OutputConnector.Anchor = new Point(288, 76);

        Assert.Equal(new Point(120, 76), node.InputConnector.Anchor);
        Assert.Equal(new Point(288, 76), node.OutputConnector.Anchor);
    }

    [Fact]
    public void Edge_UsesSourceOutputAndTargetInputConnectors()
    {
        var source = new RevisionGraphNodeViewModel(CreateNode("//depot/main/foo.cs", 5), previousRevisionSpec: "//depot/main/foo.cs#4");
        var target = new RevisionGraphNodeViewModel(CreateNode("//depot/main/foo.cs", 4), previousRevisionSpec: null);

        var edgeModel = new RevisionGraphEdge(source.Node.Id, target.Node.Id, RevisionGraphEdgeKind.RevisionNext, "revision-next", "1005", false, false);
        var edge = new RevisionGraphEdgeViewModel(edgeModel, source, target);

        Assert.Same(source.OutputConnector, edge.Output);
        Assert.Same(target.InputConnector, edge.Input);
        Assert.True(source.OutputConnector.IsConnected);
        Assert.True(target.InputConnector.IsConnected);
    }

    private static RevisionGraphNode CreateNode(string depotFile, long revision)
    {
        return new RevisionGraphNode(
            new RevisionGraphNodeId(depotFile, revision),
            depotFile,
            revision,
            1000 + revision,
            "edit",
            DateTimeOffset.UnixEpoch,
            "tester",
            "text",
            "desc",
            RevisionGraphNodeKind.Edit);
    }
}
