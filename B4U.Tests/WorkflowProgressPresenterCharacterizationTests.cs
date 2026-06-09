using System.Reflection;
using B4U.Perforce.Records;
using B4U.Perforce.Models;
using B4U.ViewModels.Dialogs;
using Xunit;

namespace B4U.Tests;

public sealed class WorkflowProgressPresenterCharacterizationTests
{
    private static readonly Type PresenterType =
        Type.GetType("B4U.Services.Workflows.WorkflowProgressPresenter, B4U", throwOnError: true)!;

    private static readonly Type SyncWorkflowType =
        Type.GetType("B4U.Services.Workflows.SyncWorkflowService, B4U", throwOnError: true)!;

    private static T InvokePrivateStatic<T>(string methodName, params object[] args)
    {
        MethodInfo? method = PresenterType.GetMethod(
            methodName,
            BindingFlags.NonPublic | BindingFlags.Static);

        Assert.NotNull(method);

        object? result = method!.Invoke(null, args);
        return Assert.IsType<T>(result);
    }

    private static T InvokeSyncWorkflowPrivateStatic<T>(string methodName, params object[] args)
    {
        MethodInfo? method = SyncWorkflowType.GetMethod(
            methodName,
            BindingFlags.NonPublic | BindingFlags.Static);

        Assert.NotNull(method);

        object? result = method!.Invoke(null, args);
        return Assert.IsType<T>(result);
    }

    [Fact]
    public void BuildQueuedPathSummary_WithNoPaths_ReturnsExpectedText()
    {
        string result = InvokePrivateStatic<string>(
            "BuildQueuedPathSummary",
            new List<string>());

        Assert.Equal("No paths queued", result);
    }

    [Fact]
    public void BuildQueuedPathSummary_WithSinglePath_ReturnsThePath()
    {
        string result = InvokePrivateStatic<string>(
            "BuildQueuedPathSummary",
            new List<string> { "//depot/main/file.txt" });

        Assert.Equal("//depot/main/file.txt", result);
    }

    [Fact]
    public void BuildQueuedPathSummary_WithMultiplePaths_ReturnsCountSummary()
    {
        string result = InvokePrivateStatic<string>(
            "BuildQueuedPathSummary",
            new List<string> { "//depot/main/a.txt", "//depot/main/b.txt" });

        Assert.Equal("2 paths queued", result);
    }

    [Theory]
    [InlineData(SyncPhase.Scanning, 0, 0, "Scanning sync targets")]
    [InlineData(SyncPhase.Deleting, 3, 1, "Deleting 1 of 3 files")]
    [InlineData(SyncPhase.Transferring, 8, 2, "Copying 2 of 8 files")]
    [InlineData(SyncPhase.Completed, 0, 0, "Sync complete")]
    public void BuildSyncProgressTitle_MapsExpectedPhaseText(
        SyncPhase phase,
        int filesTotal,
        int filesCompleted,
        string expected)
    {
        string result = InvokePrivateStatic<string>(
            "BuildSyncProgressTitle",
            new SyncProgress
            {
                Phase = phase,
                FilesTotal = filesTotal,
                FilesCompleted = filesCompleted
            });

        Assert.Equal(expected, result);
    }

    [Fact]
    public void BuildSyncProgressDetails_WhenTransferring_WithFileAndBytes_ReturnsCombinedDetails()
    {
        string result = InvokePrivateStatic<string>(
            "BuildSyncProgressDetails",
            new SyncProgress
            {
                Phase = SyncPhase.Transferring,
                CurrentFile = "//depot/main/file.txt",
                CurrentFileBytesTransferred = 512,
                CurrentFileBytesTotal = 1024
            });

        Assert.Equal("//depot/main/file.txt (512 B / 1.0 KB)", result);
    }

    [Fact]
    public void BuildSyncProgressDetails_WhenScanning_WithTotals_ReturnsPlannedSummary()
    {
        string result = InvokePrivateStatic<string>(
            "BuildSyncProgressDetails",
            new SyncProgress
            {
                Phase = SyncPhase.Scanning,
                FilesTotal = 12,
                BytesTotal = 1536
            });

        Assert.Equal("Planned 12 file(s) (1.5 KB)", result);
    }

    [Fact]
    public void BuildSyncPlanDetails_DescribesPreviewBeforeTransfer()
    {
        string result = InvokeSyncWorkflowPrivateStatic<string>(
            "BuildSyncPlanDetails",
            new List<string> { "//depot/main/..." });

        Assert.Equal("Previewing //depot/main/... before file transfer starts.", result);
    }

    [Fact]
    public void BuildSyncPlanReadyDetails_WithDeleteAndTransferCounts_ReturnsActionSummary()
    {
        string result = InvokeSyncWorkflowPrivateStatic<string>(
            "BuildSyncPlanReadyDetails",
            new SyncPreviewSummary
            {
                TotalFiles = 12,
                DeleteFiles = 5,
                TransferFiles = 7,
                TotalTransferBytes = 1536
            });

        Assert.Equal("Plan ready: 5 remove, 7 copy.", result);
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1, "1 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1048576, "1.0 MB")]
    public void FormatByteCount_UsesExpectedUnits(long bytes, string expected)
    {
        string result = InvokePrivateStatic<string>("FormatByteCount", bytes);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(SubmitPhase.Preparing, 0, 0, "Preparing submit")]
    [InlineData(SubmitPhase.Transferring, 0, 0, "Transferring submit content")]
    [InlineData(SubmitPhase.Transferring, 4, 2, "Submitting files 2 of 4")]
    [InlineData(SubmitPhase.Committing, 0, 0, "Committing changelist")]
    [InlineData(SubmitPhase.Completed, 0, 0, "Submit complete")]
    public void BuildSubmitProgressTitle_MapsExpectedPhaseText(
        SubmitPhase phase,
        int filesTotal,
        int filesCompleted,
        string expected)
    {
        string result = InvokePrivateStatic<string>(
            "BuildSubmitProgressTitle",
            new SubmitProgress
            {
                Phase = phase,
                FilesTotal = filesTotal,
                FilesCompleted = filesCompleted
            });

        Assert.Equal(expected, result);
    }

    [Fact]
    public void BuildSubmitProgressDetails_WithTransferTargetAndBytes_ReturnsCombinedDetails()
    {
        string result = InvokePrivateStatic<string>(
            "BuildSubmitProgressDetails",
            new SubmitProgress
            {
                Phase = SubmitPhase.Transferring,
                CurrentFile = "//depot/main/file.txt",
                CurrentFileBytesTransferred = 256,
                CurrentFileBytesTotal = 1024
            });

        Assert.Equal("//depot/main/file.txt (256 B / 1.0 KB)", result);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("default", true)]
    [InlineData("DEFAULT", true)]
    [InlineData("0", true)]
    [InlineData("12345", false)]
    public void IsDefaultChangeId_RecognizesDefaultAndZero(string changeId, bool expected)
    {
        bool result = InvokePrivateStatic<bool>("IsDefaultChangeId", changeId);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void BuildQueuedUndoTitle_ForSubmittedChange_UsesChangelistNumber()
    {
        string result = InvokePrivateStatic<string>(
            "BuildQueuedUndoTitle",
            new ChangeUndoRequest
            {
                SourceKind = ChangeUndoSourceKind.SubmittedChange,
                SourceChange = new ChangeRecord { Change = "12345" }
            });

        Assert.Equal("Undo CL 12345", result);
    }

    [Fact]
    public void BuildQueuedUndoTitle_ForDepotFile_UsesFileName()
    {
        string result = InvokePrivateStatic<string>(
            "BuildQueuedUndoTitle",
            new ChangeUndoRequest
            {
                SourceKind = ChangeUndoSourceKind.DepotFile,
                SourceDepotFile = "//depot/main/nested/file.txt"
            });

        Assert.Equal("Undo file.txt", result);
    }

    [Fact]
    public void BuildQueuedUndoSummary_WhenPreviewExists_PrefersPreviewCount()
    {
        string result = InvokePrivateStatic<string>(
            "BuildQueuedUndoSummary",
            new ChangeUndoRequest
            {
                TargetChangeId = null,
                PreviewCount = 3,
                SourceKind = ChangeUndoSourceKind.DepotFile,
                SourceSpec = "//depot/main/file.txt#7",
                SourceFileCount = 9
            });

        Assert.Equal("Opening 3 undo file(s) into CL default.", result);
    }

    [Theory]
    [InlineData(null, "Opening undo results for //depot/main/file.txt#7 into CL default.")]
    [InlineData("12345", "Opening undo results for //depot/main/file.txt#7 into CL 12345.")]
    public void BuildQueuedUndoSummary_ForDepotFile_UsesSourceSpec(string? targetChangeId, string expected)
    {
        string result = InvokePrivateStatic<string>(
            "BuildQueuedUndoSummary",
            new ChangeUndoRequest
            {
                TargetChangeId = targetChangeId,
                SourceKind = ChangeUndoSourceKind.DepotFile,
                SourceSpec = "//depot/main/file.txt#7"
            });

        Assert.Equal(expected, result);
    }

    [Fact]
    public void BuildQueuedUndoSummary_WhenSubmittedChangeHasFileCount_UsesSourceFileCount()
    {
        string result = InvokePrivateStatic<string>(
            "BuildQueuedUndoSummary",
            new ChangeUndoRequest
            {
                TargetChangeId = "24680",
                SourceKind = ChangeUndoSourceKind.SubmittedChange,
                SourceChange = new ChangeRecord { Change = "13579" },
                SourceFileCount = 8
            });

        Assert.Equal("Opening undo results from 8 submitted file(s) into CL 24680.", result);
    }

    [Fact]
    public void BuildQueuedUndoSummary_WhenNoSpecificSourceInfo_IsGeneric()
    {
        string result = InvokePrivateStatic<string>(
            "BuildQueuedUndoSummary",
            new ChangeUndoRequest
            {
                TargetChangeId = "24680",
                SourceKind = ChangeUndoSourceKind.SubmittedChange,
                SourceChange = new ChangeRecord { Change = "13579" }
            });

        Assert.Equal("Opening undo results into CL 24680.", result);
    }

    [Theory]
    [InlineData(0, "No reconcile targets queued")]
    [InlineData(1, "//workspace/path")]
    [InlineData(2, "2 paths queued")]
    public void BuildQueuedReconcileSummary_UsesExpectedSummary(int pathCount, string expected)
    {
        List<string> paths = pathCount switch
        {
            0 => [],
            1 => ["//workspace/path"],
            _ => ["//workspace/a", "//workspace/b"]
        };

        string result = InvokePrivateStatic<string>(
            "BuildQueuedReconcileSummary",
            new ReconcileRequest { LocalPaths = paths });

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(ReconcilePreviewPhase.Scanning, 0, 0, "Scanning reconcile targets")]
    [InlineData(ReconcilePreviewPhase.Matching, 0, 0, "Matching moved files")]
    [InlineData(ReconcilePreviewPhase.Reconciling, 4, 2, "Reconciling files 2 of 4")]
    [InlineData(ReconcilePreviewPhase.Completed, 0, 0, "Reconcile complete")]
    public void BuildReconcileProgressTitle_MapsExpectedPhaseText(
        ReconcilePreviewPhase phase,
        int itemsTotal,
        int itemsCompleted,
        string expected)
    {
        string result = InvokePrivateStatic<string>(
            "BuildReconcileProgressTitle",
            new ReconcilePreviewProgress
            {
                Phase = phase,
                ItemsTotal = itemsTotal,
                ItemsCompleted = itemsCompleted
            },
            0);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("Scanning for work", ReconcilePreviewPhase.Scanning, "Scanning for work")]
    [InlineData("Applying reconcile changes...", ReconcilePreviewPhase.Reconciling, "Opening selected offline changes into the target changelist.")]
    [InlineData(null, ReconcilePreviewPhase.Matching, "Comparing add and delete candidates for move pairing.")]
    [InlineData(null, ReconcilePreviewPhase.Completed, "")]
    public void BuildReconcileProgressDetails_UsesDescriptionOrFallback(
        string? description,
        ReconcilePreviewPhase phase,
        string expected)
    {
        string result = InvokePrivateStatic<string>(
            "BuildReconcileProgressDetails",
            new ReconcilePreviewProgress
            {
                Phase = phase,
                Description = description
            });

        Assert.Equal(expected, result);
    }
}
