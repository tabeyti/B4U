using B4U.Models.RevisionGraph;
using B4U.Services;
using B4U.Services.Tools;

namespace B4U.Tests;

public sealed class RevisionGraphEdgeNormalizerTests
{
    [Theory]
    [InlineData("branch from", RevisionGraphEdgeKind.BranchFrom)]
    [InlineData("branch into", RevisionGraphEdgeKind.BranchInto)]
    [InlineData("merge from", RevisionGraphEdgeKind.MergeFrom)]
    [InlineData("merge into", RevisionGraphEdgeKind.MergeInto)]
    [InlineData("copy from", RevisionGraphEdgeKind.CopyFrom)]
    [InlineData("copy into", RevisionGraphEdgeKind.CopyInto)]
    [InlineData("ignored", RevisionGraphEdgeKind.Ignored)]
    [InlineData("delete from", RevisionGraphEdgeKind.DeleteFrom)]
    [InlineData("delete into", RevisionGraphEdgeKind.DeleteInto)]
    [InlineData("undid", RevisionGraphEdgeKind.Undo)]
    [InlineData("undone by", RevisionGraphEdgeKind.UndoneBy)]
    public void ToEdgeKind_MapsKnownHowValues(string how, RevisionGraphEdgeKind expected)
    {
        RevisionGraphEdgeKind actual = RevisionGraphIntegrationNormalizer.ToEdgeKind(how);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("#3", 3)]
    [InlineData("3", 3)]
    [InlineData("#3,#5", 5)]
    [InlineData("#none,#1", 1)]
    [InlineData(" #12 , #14 ", 14)]
    public void TryParseRepresentativeRevision_ParsesRevisionRanges(string raw, long expectedRevision)
    {
        bool ok = RevisionGraphIntegrationNormalizer.TryParseRepresentativeRevision(raw, out long actualRevision);
        Assert.True(ok);
        Assert.Equal(expectedRevision, actualRevision);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("#none")]
    [InlineData("#none,#none")]
    public void TryParseRepresentativeRevision_ReturnsFalse_WhenNoNumericRevision(string raw)
    {
        bool ok = RevisionGraphIntegrationNormalizer.TryParseRepresentativeRevision(raw, out _);
        Assert.False(ok);
    }
}
