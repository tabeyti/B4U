using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using Xunit;

namespace B4U.Tests;

public sealed class ReconcilePreviewProgressTests
{
    [Fact]
    public void DetermineReconcilePhase_MarksMatchingDescriptionsAsMatching()
    {
        ReconcilePreviewPhase phase = PerforceServiceExtensions.DetermineReconcilePhase(
            "Reconciling added files for move matching...",
            progressType: 5,
            ReconcilePreviewPhase.Reconciling);

        Assert.Equal(ReconcilePreviewPhase.Matching, phase);
    }

    [Fact]
    public void MapNativeReconcileProgress_TracksDeterminateCounts()
    {
        var state = new PerforceServiceExtensions.ReconcilePreviewProgressState();

        PerforceServiceExtensions.ApplyNativeReconcileUpdate(new PerforceProgressUpdate
        {
            Description = "Reconciling added files...",
            Type = 5,
            Units = 2
        }, state);

        ReconcilePreviewProgress progress = PerforceServiceExtensions.MapNativeReconcileProgress(new PerforceProgressUpdate
        {
            Description = "Reconciling added files...",
            Type = 5,
            Units = 2,
            Total = 20,
            Current = 7
        }, state);

        Assert.Equal(ReconcilePreviewPhase.Reconciling, progress.Phase);
        Assert.Equal(20, progress.ItemsTotal);
        Assert.Equal(7, progress.ItemsCompleted);
        Assert.Equal("Reconciling added files...", progress.Description);
    }

    [Fact]
    public void ApplyNativeReconcileUpdate_MarksCompletedWhenDone()
    {
        var state = new PerforceServiceExtensions.ReconcilePreviewProgressState
        {
            Phase = ReconcilePreviewPhase.Matching,
            ItemsTotal = 4,
            ItemsCompleted = 3,
            Description = "Matching files..."
        };

        PerforceServiceExtensions.ApplyNativeReconcileUpdate(new PerforceProgressUpdate
        {
            Description = "Matching files...",
            Type = 5,
            Units = 2,
            Total = 4,
            Current = 4,
            Done = true
        }, state);

        Assert.Equal(ReconcilePreviewPhase.Completed, state.Phase);
        Assert.Equal(4, state.ItemsCompleted);
    }
}
