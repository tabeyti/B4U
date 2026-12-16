using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;

namespace B4U.Tests;

public sealed class SyncPreviewSummaryTests
{
    [Fact]
    public void BuildSyncPreviewSummary_AggregatesTotalsAndBytes()
    {
        IReadOnlyList<SyncRecord> records =
        [
            new() { DepotFile = "//depot/main/a.txt", Action = "added as //client/a.txt", FileSize = 128 },
            new() { DepotFile = "//depot/main/b.txt", Action = "updated", FileSize = 512 },
            new() { DepotFile = "//depot/main/c.txt", Action = "deleted as //client/c.txt", FileSize = 4096 },
            new() { DepotFile = "//depot/main/d.txt", Action = "refresh", FileSize = 1024 },
            new() { DepotFile = "//depot/main/e.txt", Action = "must resolve #3", FileSize = 2048 }
        ];

        SyncPreviewSummary summary = PerforceServiceExtensions.BuildSyncPreviewSummary(records);

        Assert.Equal(5, summary.TotalFiles);
        Assert.Equal(3, summary.TransferFiles);
        Assert.Equal(1, summary.DeleteFiles);
        Assert.Equal(1664, summary.TotalTransferBytes);
        Assert.Same(records, summary.Records);
    }

    [Theory]
    [InlineData("deleted as //client/main/file.txt", 1)]
    [InlineData("removed from workspace", 1)]
    [InlineData("added", 2)]
    [InlineData("updated", 2)]
    [InlineData("refresh", 2)]
    [InlineData("replaced", 2)]
    [InlineData("must resolve #7", 0)]
    [InlineData("", 0)]
    public void ClassifySyncAction_MapsExpectedKinds(string action, int expected)
    {
        PerforceServiceExtensions.SyncActionKind result = PerforceServiceExtensions.ClassifySyncAction(action);
        Assert.Equal(expected, (int)result);
    }

    [Theory]
    [InlineData("//depot/main/...", "//depot/main/a.txt", true)]
    [InlineData("//depot/main/...", "//depot/main/sub/a.txt", true)]
    [InlineData("//depot/main/*.txt", "//depot/main/a.txt", true)]
    [InlineData("//depot/main/*.txt", "//depot/main/sub/a.txt", false)]
    [InlineData("//depot/main/a.txt@123", "//depot/main/a.txt", true)]
    [InlineData("//depot/main/a.txt", "//depot/main/a.txt#4", true)]
    [InlineData("//depot/main/...", "//depot/other/a.txt", false)]
    public void SyncTargetContainsDepotFile_HandlesDepotPathPatterns(
        string targetPath,
        string depotFile,
        bool expected)
    {
        bool result = PerforceServiceExtensions.SyncTargetContainsDepotFile(targetPath, depotFile);
        Assert.Equal(expected, result);
    }
}
