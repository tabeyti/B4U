using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Native;

namespace B4U.Tests;

public sealed class SubmitProgressTests
{
    [Fact]
    public void MapNativeSubmitProgress_WhenSendingFile_TracksTransferBytes()
    {
        var state = new PerforceServiceExtensions.SubmitProgressState();

        SubmitProgress inFlight = PerforceServiceExtensions.MapNativeSubmitProgress(new PerforceProgressUpdate
        {
            Type = 1,
            Units = 3,
            Total = 10,
            Current = 5,
            FileSize = 10 * 1024,
            Description = "//depot/main/file.txt"
        }, state);

        Assert.Equal(SubmitPhase.Transferring, inFlight.Phase);
        Assert.Equal(10 * 1024, inFlight.CurrentFileBytesTotal);
        Assert.Equal(5 * 1024, inFlight.CurrentFileBytesTransferred);
        Assert.Equal("//depot/main/file.txt", inFlight.CurrentFile);

        SubmitProgress completed = PerforceServiceExtensions.MapNativeSubmitProgress(new PerforceProgressUpdate
        {
            Type = 1,
            Units = 3,
            Total = 10,
            Current = 10,
            FileSize = 10 * 1024,
            Description = "//depot/main/file.txt",
            Done = true
        }, state);

        Assert.Equal(10 * 1024, completed.BytesTransferred);
        Assert.Equal(1, completed.FilesCompleted);
        Assert.Equal(1, completed.FilesTotal);
    }

    [Fact]
    public void MapNativeSubmitProgress_WhenComputationCompletes_MarksCompleted()
    {
        var state = new PerforceServiceExtensions.SubmitProgressState();

        SubmitProgress progress = PerforceServiceExtensions.MapNativeSubmitProgress(new PerforceProgressUpdate
        {
            Type = 4,
            Units = 1,
            Total = 100,
            Current = 100,
            Done = true,
            Fail = 0,
            Description = "Submitting change"
        }, state);

        Assert.Equal(SubmitPhase.Completed, progress.Phase);
        Assert.Equal(100, progress.FilesTotal);
        Assert.Equal(100, progress.FilesCompleted);
    }

    [Fact]
    public void ParseSubmitResult_ExtractsSubmittedChangeFromJsonStringOutput()
    {
        SubmitResult result = PerforceServiceExtensions.ParseSubmitResult(
            "\"Change 12345 submitted.\"\n",
            "12345");

        Assert.True(result.Success);
        Assert.Equal("12345", result.SubmittedChangeId);
        Assert.Equal("Change 12345 submitted.", result.Message);
    }

    [Fact]
    public void ParseSubmitResult_ExtractsSubmittedChangeFromTaggedObject()
    {
        SubmitResult result = PerforceServiceExtensions.ParseSubmitResult(
            "{\"submittedChange\":\"24680\"}\n",
            "13579");

        Assert.True(result.Success);
        Assert.Equal("24680", result.SubmittedChangeId);
    }

    [Fact]
    public void SubmitProgressAccumulator_SeedsAndCompletes()
    {
        var accumulator = new SubmitProgressAccumulator();

        accumulator.SeedTotals(3, "Preparing submit");
        SubmitProgress seeded = accumulator.GetSnapshot();

        Assert.Equal(3, seeded.FilesTotal);
        Assert.Equal("Preparing submit", seeded.CurrentAction);
        Assert.False(accumulator.IsCompleted);

        accumulator.MarkCompleted();

        Assert.True(accumulator.IsCompleted);
        Assert.Equal(SubmitPhase.Completed, accumulator.GetSnapshot().Phase);
        Assert.True(accumulator.Version >= 2);
    }

    [Fact]
    public void SubmitProgressAccumulator_UpdatePreservesSeededFileTotal()
    {
        var accumulator = new SubmitProgressAccumulator();

        accumulator.SeedTotals(3, "Preparing submit");
        accumulator.Update(
            SubmitPhase.Transferring,
            filesTotal: 1,
            filesCompleted: 1,
            bytesTotal: 1024,
            bytesTransferred: 1024,
            currentFileBytesTransferred: 0,
            currentFileBytesTotal: 0,
            currentFile: "//depot/main/first.txt",
            currentAction: "//depot/main/first.txt");

        SubmitProgress progress = accumulator.GetSnapshot();

        Assert.Equal(3, progress.FilesTotal);
        Assert.Equal(1, progress.FilesCompleted);
        Assert.Equal(SubmitPhase.Transferring, progress.Phase);
    }
}
