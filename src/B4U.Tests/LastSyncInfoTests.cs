using B4U.Models;
using B4U.Perforce;

namespace B4U.Tests;

public sealed class LastSyncInfoTests
{
    [Fact]
    public void Create_FormatsResolvedChangeAndSinglePath()
    {
        DateTimeOffset completedAt = new(2026, 10, 15, 12, 0, 0, TimeSpan.Zero);

        LastSyncInfo info = LastSyncInfo.Create(
            "1234",
            ["//depot/main/..."],
            "#head",
            completedAt);

        Assert.Equal("Last sync: CL 1234 at //depot/main/...", info.DisplayText);
        Assert.Equal(completedAt, info.CompletedAt);
    }

    [Fact]
    public void Create_RemovesRevisionAndSummarizesAdditionalPaths()
    {
        LastSyncInfo info = LastSyncInfo.Create(
            "456",
            ["//depot/main/a.txt#7", "//depot/main/b.txt@456"],
            revision: null,
            DateTimeOffset.UtcNow);

        Assert.Equal("//depot/main/a.txt (+1 path)", info.Path);
        Assert.Equal("456", LastSyncInfo.FindRequestedChangeId(["//depot/main/b.txt@456"], revision: null));
        Assert.Equal("789", LastSyncInfo.FindRequestedChangeId([], revision: "@789"));
    }

    [Fact]
    public void BuildLatestHaveChangeArgs_NormalizesPathsAndFallsBackToWorkspace()
    {
        Assert.Equal(
            ["-s", "submitted", "-m", "1", "-t", "//depot/main/a.txt#have", "//depot/main/b.txt#have"],
            PerforceServiceExtensions.BuildLatestHaveChangeArgs(
                ["//depot/main/a.txt#7", "//depot/main/b.txt@456"]));

        Assert.Equal(
            ["-s", "submitted", "-m", "1", "-t", "//...#have"],
            PerforceServiceExtensions.BuildLatestHaveChangeArgs(["@release-label"]));
    }
}
