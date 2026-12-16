using B4U.Perforce.Records;
using B4U.Services.Tools;

namespace B4U.Tests;

public sealed class StreamGraphLayoutServiceTests
{
    [Fact]
    public void ComputeLayout_AssignsBandsByStreamType()
    {
        var streams = new[]
        {
            new StreamRecord { Stream = "//Depot/main", Parent = "none", Type = "mainline" },
            new StreamRecord { Stream = "//Depot/release", Parent = "//Depot/main", Type = "release" },
            new StreamRecord { Stream = "//Depot/dev", Parent = "//Depot/main", Type = "development" }
        };

        var sut = new StreamGraphLayoutService();

        IReadOnlyDictionary<string, B4U.Models.Streams.StreamGraphLayoutPosition> positions = sut.ComputeLayout(streams);

        Assert.Equal(0, positions["//Depot/main"].Band);
        Assert.Equal(-1, positions["//Depot/release"].Band);
        Assert.Equal(1, positions["//Depot/dev"].Band);
    }

    [Fact]
    public void ComputeLayout_InheritsBandForVirtualAndTaskStreams()
    {
        var streams = new[]
        {
            new StreamRecord { Stream = "//Depot/main", Parent = "none", Type = "mainline" },
            new StreamRecord { Stream = "//Depot/rel", Parent = "//Depot/main", Type = "release" },
            new StreamRecord { Stream = "//Depot/virt", Parent = "//Depot/rel", Type = "virtual" },
            new StreamRecord { Stream = "//Depot/task", Parent = "//Depot/rel", Type = "task" }
        };

        var sut = new StreamGraphLayoutService();

        IReadOnlyDictionary<string, B4U.Models.Streams.StreamGraphLayoutPosition> positions = sut.ComputeLayout(streams);

        Assert.Equal(-1, positions["//Depot/virt"].Band);
        Assert.Equal(-1, positions["//Depot/task"].Band);
    }

    [Fact]
    public void ComputeLayout_ComputesParentDepthDeterministically()
    {
        var streams = new[]
        {
            new StreamRecord { Stream = "//Depot/main", Parent = "none", Type = "mainline" },
            new StreamRecord { Stream = "//Depot/dev", Parent = "//Depot/main", Type = "development" },
            new StreamRecord { Stream = "//Depot/task", Parent = "//Depot/dev", Type = "task" }
        };

        var sut = new StreamGraphLayoutService();

        IReadOnlyDictionary<string, B4U.Models.Streams.StreamGraphLayoutPosition> positions = sut.ComputeLayout(streams);

        Assert.Equal(0, positions["//Depot/main"].Depth);
        Assert.Equal(1, positions["//Depot/dev"].Depth);
        Assert.Equal(2, positions["//Depot/task"].Depth);
    }

    [Fact]
    public void ComputeLayout_SeparatesSiblingsInSameBand()
    {
        var streams = new[]
        {
            new StreamRecord { Stream = "//Depot/main", Parent = "none", Type = "mainline" },
            new StreamRecord { Stream = "//Depot/dev-a", Parent = "//Depot/main", Type = "development" },
            new StreamRecord { Stream = "//Depot/dev-b", Parent = "//Depot/main", Type = "development" }
        };

        var sut = new StreamGraphLayoutService();

        IReadOnlyDictionary<string, B4U.Models.Streams.StreamGraphLayoutPosition> positions = sut.ComputeLayout(streams);

        Assert.NotEqual(positions["//Depot/dev-a"].Y, positions["//Depot/dev-b"].Y);
    }

    [Fact]
    public void ComputeLayout_SeparatesEveryNodeInSameColumn()
    {
        var streams = new[]
        {
            new StreamRecord { Stream = "//Depot/main", Parent = "none", Type = "mainline" },
            new StreamRecord { Stream = "//Depot/release-a", Parent = "//Depot/main", Type = "release" },
            new StreamRecord { Stream = "//Depot/release-b", Parent = "//Depot/main", Type = "release" },
            new StreamRecord { Stream = "//Depot/dev-a", Parent = "//Depot/main", Type = "development" },
            new StreamRecord { Stream = "//Depot/dev-b", Parent = "//Depot/main", Type = "development" },
            new StreamRecord { Stream = "//Depot/dev-c", Parent = "//Depot/main", Type = "development" },
            new StreamRecord { Stream = "//Depot/virtual-a", Parent = "//Depot/main", Type = "virtual" }
        };

        var sut = new StreamGraphLayoutService();

        IReadOnlyDictionary<string, B4U.Models.Streams.StreamGraphLayoutPosition> positions = sut.ComputeLayout(streams);
        var depthOnePositions = positions.Values
            .Where(position => position.Depth == 1)
            .OrderBy(position => position.Y)
            .ToList();

        for (int i = 1; i < depthOnePositions.Count; i++)
        {
            Assert.True(depthOnePositions[i].Y - depthOnePositions[i - 1].Y >= 78d);
        }
    }

    [Fact]
    public void BuildEdges_ReturnsOnlyVisibleParentChildEdges()
    {
        var streams = new[]
        {
            new StreamRecord { Stream = "//Depot/main", Parent = "none", Type = "mainline" },
            new StreamRecord { Stream = "//Depot/dev", Parent = "//Depot/main", Type = "development" },
            new StreamRecord { Stream = "//Other/release", Parent = "//Other/main", Type = "release" }
        };

        var sut = new StreamGraphLayoutService();

        IReadOnlyList<B4U.Models.Streams.StreamGraphEdge> edges = sut.BuildEdges(streams);

        B4U.Models.Streams.StreamGraphEdge edge = Assert.Single(edges);
        Assert.Equal("//Depot/main", edge.ParentStream);
        Assert.Equal("//Depot/dev", edge.ChildStream);
    }
}
