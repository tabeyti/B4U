using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Native;

namespace B4U.Tests;

public sealed class SyncNativeProgressMappingTests
{
    private const int ProgressTypeReceiveFile = 2;
    private const int ProgressTypeFiles = 3;
    private const int ProgressUnitsFiles = 2;
    private const int ProgressUnitsMBytes = 4;
    private const long OneMb = 1024L * 1024L;

    [Fact]
    public void MapNativeSyncProgress_WhenReceiveFileUsesDone_IncrementsCompletedFilesAndAccumulatesBytes()
    {
        var state = new PerforceServiceExtensions.SyncProgressState
        {
            FilesTotal = 3,
            BytesTotal = 30 * OneMb,
            TotalsSeededFromPreview = true
        };

        SyncProgress inFlight = PerforceServiceExtensions.MapNativeSyncProgress(new PerforceProgressUpdate
        {
            Type = ProgressTypeReceiveFile,
            Units = ProgressUnitsMBytes,
            Total = 10,
            Current = 4,
            FileSize = 10 * OneMb,
            Description = "//depot/main/a.bin"
        }, state);

        Assert.Equal(SyncPhase.Transferring, inFlight.Phase);
        Assert.Equal(3, inFlight.FilesTotal);
        Assert.Equal(0, inFlight.FilesCompleted);
        Assert.Equal(30 * OneMb, inFlight.BytesTotal);
        Assert.Equal(4 * OneMb, inFlight.BytesTransferred);
        Assert.Equal(10 * OneMb, inFlight.CurrentFileBytesTotal);
        Assert.Equal(4 * OneMb, inFlight.CurrentFileBytesTransferred);

        SyncProgress completed = PerforceServiceExtensions.MapNativeSyncProgress(new PerforceProgressUpdate
        {
            Type = ProgressTypeReceiveFile,
            Units = ProgressUnitsMBytes,
            Total = 10,
            Current = 9,
            FileSize = 10 * OneMb,
            Done = true,
            Description = "//depot/main/a.bin"
        }, state);

        Assert.Equal(1, completed.FilesCompleted);
        Assert.Equal(10 * OneMb, completed.BytesTransferred);
        Assert.Equal(0, completed.CurrentFileBytesTotal);
        Assert.Equal(0, completed.CurrentFileBytesTransferred);
    }

    [Fact]
    public void MapNativeSyncProgress_WhenWholeOperationCountsExist_DoneDoesNotDoubleCountTransferFile()
    {
        var state = new PerforceServiceExtensions.SyncProgressState
        {
            FilesTotal = 5,
            BytesTotal = 50 * OneMb,
            TotalsSeededFromPreview = true
        };

        SyncProgress counted = PerforceServiceExtensions.MapNativeSyncProgress(new PerforceProgressUpdate
        {
            Type = ProgressTypeFiles,
            Units = ProgressUnitsFiles,
            Total = 5,
            Current = 2,
            Description = "Copying files..."
        }, state);

        Assert.Equal(2, counted.FilesCompleted);

        SyncProgress completed = PerforceServiceExtensions.MapNativeSyncProgress(new PerforceProgressUpdate
        {
            Type = ProgressTypeReceiveFile,
            Units = ProgressUnitsMBytes,
            Total = 8,
            Current = 8,
            FileSize = 8 * OneMb,
            Done = true,
            Description = "//depot/main/c.bin"
        }, state);

        Assert.Equal(2, completed.FilesCompleted);
        Assert.Equal(8 * OneMb, completed.BytesTransferred);
    }
}
