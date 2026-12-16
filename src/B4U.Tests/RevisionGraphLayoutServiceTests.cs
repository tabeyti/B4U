using B4U.Models.RevisionGraph;
using B4U.Services;
using B4U.Services.Tools;

namespace B4U.Tests;

public sealed class RevisionGraphLayoutServiceTests
{
    [Fact]
    public void ComputeLayout_UsesHorizontalColumnsAndLaneRows()
    {
        var laneMain = new RevisionGraphLane("//depot/main/foo.cs", 0);
        var laneRel = new RevisionGraphLane("//depot/release/foo.cs", 1);
        var nodeA = CreateNode("//depot/main/foo.cs", 5, 1005);
        var nodeB = CreateNode("//depot/release/foo.cs", 3, 990);
        var nodeC = CreateNode("//depot/main/foo.cs", 4, 1000);

        var graph = new RevisionGraph(
            [laneMain, laneRel],
            [nodeA, nodeB, nodeC],
            [],
            nodeA.Id,
            new RevisionGraphSummary(3, 0, 2, false));

        var sut = new RevisionGraphLayoutService();

        IReadOnlyDictionary<RevisionGraphNodeId, RevisionGraphLayoutPosition> positions = sut.ComputeLayout(graph);

        Assert.Equal(new RevisionGraphLayoutPosition(616, 52), positions[nodeA.Id]);
        Assert.Equal(new RevisionGraphLayoutPosition(48, 200), positions[nodeB.Id]);
        Assert.Equal(new RevisionGraphLayoutPosition(332, 52), positions[nodeC.Id]);
    }

    private static RevisionGraphNode CreateNode(string depotFile, long revision, long change)
    {
        return new RevisionGraphNode(
            new RevisionGraphNodeId(depotFile, revision),
            depotFile,
            revision,
            change,
            "edit",
            DateTimeOffset.UnixEpoch,
            "tester",
            "text",
            "desc",
            RevisionGraphNodeKind.Edit);
    }
}
