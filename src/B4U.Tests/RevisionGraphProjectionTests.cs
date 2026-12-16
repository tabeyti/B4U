using Avalonia;
using B4U.Models.RevisionGraph;
using B4U.ViewModels.Tools;

namespace B4U.Tests;

public sealed class RevisionGraphProjectionTests
{
    [Fact]
    public void SortNodesOldestFirst_OrdersBySubmissionTimeThenRevision()
    {
        var newest = new RevisionGraphNodeViewModel(CreateNode("//depot/main/foo.cs", 3, DateTimeOffset.UnixEpoch.AddDays(2)), null);
        var oldestSecondRevision = new RevisionGraphNodeViewModel(CreateNode("//depot/main/foo.cs", 2, DateTimeOffset.UnixEpoch), null);
        var oldestFirstRevision = new RevisionGraphNodeViewModel(CreateNode("//depot/main/foo.cs", 1, DateTimeOffset.UnixEpoch), null);
        List<RevisionGraphNodeViewModel> nodes = [newest, oldestSecondRevision, oldestFirstRevision];

        RevisionGraphToolViewModel.SortNodesOldestFirst(nodes);

        Assert.Equal([oldestFirstRevision, oldestSecondRevision, newest], nodes);
    }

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

    [Fact]
    public void RevisionListDisplay_UsesReadableRevisionMetadata()
    {
        RevisionGraphNode model = CreateNode(
            "//depot/main/src/foo.cs",
            5,
            12345,
            "integrate",
            DateTimeOffset.Parse("2026-06-15T10:30:00-07:00"),
            "tester",
            "Merged release fix\nMore details");
        var node = new RevisionGraphNodeViewModel(model, previousRevisionSpec: "//depot/main/src/foo.cs#4");

        Assert.Equal("foo.cs", node.FileName);
        Assert.Equal("//depot/main/src", node.DirectoryPath);
        Assert.Equal("5", node.GraphNodeLabel);
        Assert.Equal("#5 in CL 12345", node.RevisionListTitle);
        Assert.Equal($"integrate by tester  {model.SubmittedAt.LocalDateTime:yyyy-MM-dd HH:mm}", node.RevisionListMeta);
        Assert.Equal("Merged release fix", node.DescriptionFirstLine);
    }

    private static RevisionGraphNode CreateNode(string depotFile, long revision)
    {
        return CreateNode(
            depotFile,
            revision,
            1000 + revision,
            "edit",
            DateTimeOffset.UnixEpoch,
            "tester",
            "desc");
    }

    private static RevisionGraphNode CreateNode(string depotFile, long revision, DateTimeOffset submittedAt)
    {
        RevisionGraphNode node = CreateNode(depotFile, revision);
        return node with { SubmittedAt = submittedAt, Change = revision };
    }

    private static RevisionGraphNode CreateNode(
        string depotFile,
        long revision,
        long change,
        string action,
        DateTimeOffset submittedAt,
        string user,
        string description)
    {
        return new RevisionGraphNode(
            new RevisionGraphNodeId(depotFile, revision),
            depotFile,
            revision,
            change,
            action,
            submittedAt,
            user,
            "text",
            description,
            RevisionGraphNodeKind.Edit);
    }
}
