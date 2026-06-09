using B4U.Perforce.Models;

namespace B4U.Tests;

public sealed class SyncProgressAccumulatorTests
{
    [Fact]
    public void SeedTotals_ExposesTotalsWithoutCompletingOperation()
    {
        var accumulator = new SyncProgressAccumulator();
        long initialVersion = accumulator.Version;

        accumulator.SeedTotals(42, 8192, "Sync plan ready");
        SyncProgress snapshot = accumulator.GetSnapshot();

        Assert.False(accumulator.IsCompleted);
        Assert.True(accumulator.Version > initialVersion);
        Assert.Equal(SyncPhase.Scanning, snapshot.Phase);
        Assert.Equal(42, snapshot.FilesTotal);
        Assert.Equal(0, snapshot.FilesCompleted);
        Assert.Equal(8192, snapshot.BytesTotal);
        Assert.Equal(0, snapshot.BytesTransferred);
        Assert.Equal(0, snapshot.CurrentFileBytesTotal);
        Assert.Equal(0, snapshot.CurrentFileBytesTransferred);
        Assert.Equal("Sync plan ready", snapshot.CurrentAction);
    }

    [Fact]
    public void MarkCompleted_WhenTotalsAreSeeded_CompletesCountsAndBytes()
    {
        var accumulator = new SyncProgressAccumulator();
        accumulator.SeedTotals(42, 8192, "Sync plan ready");

        accumulator.MarkCompleted();
        SyncProgress snapshot = accumulator.GetSnapshot();

        Assert.True(accumulator.IsCompleted);
        Assert.Equal(SyncPhase.Completed, snapshot.Phase);
        Assert.Equal(42, snapshot.FilesTotal);
        Assert.Equal(42, snapshot.FilesCompleted);
        Assert.Equal(8192, snapshot.BytesTotal);
        Assert.Equal(8192, snapshot.BytesTransferred);
    }
}
