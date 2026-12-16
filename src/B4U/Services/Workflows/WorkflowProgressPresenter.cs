using B4U.Perforce.Models;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using System;
using System.Collections.Generic;
using System.IO;

namespace B4U.Services.Workflows;

internal static class WorkflowProgressPresenter
{
    internal static string BuildQueuedPathSummary(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return "No paths queued";
        }

        return paths.Count == 1
            ? paths[0]
            : $"{paths.Count} paths queued";
    }

    internal static void ApplySyncProgress(ProgressViewModel progressViewModel, SyncProgress syncUpdate)
    {
        bool isIndeterminate = syncUpdate.BytesTotal <= 0 && syncUpdate.FilesTotal <= 0;

        progressViewModel.Title = BuildSyncProgressTitle(syncUpdate);
        progressViewModel.Details = BuildSyncProgressDetails(syncUpdate);
        progressViewModel.Indeterminate = isIndeterminate;
        progressViewModel.Transferring = !isIndeterminate;

        if (isIndeterminate)
        {
            return;
        }

        if (syncUpdate.FilesTotal > 0)
        {
            long percent = (long)Math.Clamp(
                syncUpdate.FilesCompleted * 100.0 / syncUpdate.FilesTotal,
                0,
                100);
            progressViewModel.StandardProgress.Report(percent);
        }
    }

    internal static string BuildSyncProgressTitle(SyncProgress syncUpdate) =>
        syncUpdate.Phase switch
        {
            SyncPhase.Scanning => "Scanning sync targets",
            SyncPhase.Deleting when syncUpdate.FilesTotal > 0
                => $"Deleting {syncUpdate.FilesCompleted} of {syncUpdate.FilesTotal} files",
            SyncPhase.Transferring when syncUpdate.FilesTotal > 0
                => $"Copying {syncUpdate.FilesCompleted} of {syncUpdate.FilesTotal} files",
            SyncPhase.Deleting => "Deleting files",
            SyncPhase.Transferring => "Copying files",
            SyncPhase.Completed => "Sync complete",
            _ => "Syncing files"
        };

    internal static string BuildSyncProgressDetails(SyncProgress syncUpdate)
    {
        if (syncUpdate.Phase == SyncPhase.Transferring)
        {
            string? transferTarget = !string.IsNullOrWhiteSpace(syncUpdate.CurrentFile)
                ? syncUpdate.CurrentFile
                : syncUpdate.CurrentAction;
            string transferProgress = BuildCurrentFileTransferDetails(syncUpdate);

            if (!string.IsNullOrWhiteSpace(transferTarget) && !string.IsNullOrWhiteSpace(transferProgress))
            {
                return $"{transferTarget} ({transferProgress})";
            }

            if (!string.IsNullOrWhiteSpace(transferTarget))
            {
                return transferTarget;
            }

            if (!string.IsNullOrWhiteSpace(transferProgress))
            {
                return transferProgress;
            }
        }

        if (!string.IsNullOrWhiteSpace(syncUpdate.CurrentFile))
        {
            return syncUpdate.CurrentFile;
        }

        if (!string.IsNullOrWhiteSpace(syncUpdate.CurrentAction))
        {
            return syncUpdate.CurrentAction;
        }

        return syncUpdate.Phase switch
        {
            SyncPhase.Scanning when syncUpdate.FilesTotal > 0
                => $"Planned {syncUpdate.FilesTotal} file(s) ({FormatByteCount(syncUpdate.BytesTotal)})",
            SyncPhase.Scanning => "Scanning for files to sync...",
            SyncPhase.Deleting => "Removing files to be replaced...",
            SyncPhase.Transferring => "Transferring files...",
            SyncPhase.Completed => "Sync finished",
            _ => string.Empty
        };
    }

    internal static string BuildCurrentFileTransferDetails(SyncProgress syncUpdate)
    {
        if (syncUpdate.CurrentFileBytesTotal <= 0)
        {
            return string.Empty;
        }

        long transferred = Math.Clamp(syncUpdate.CurrentFileBytesTransferred, 0, syncUpdate.CurrentFileBytesTotal);
        return $"{FormatByteCount(transferred)} / {FormatByteCount(syncUpdate.CurrentFileBytesTotal)}";
    }

    internal static string FormatByteCount(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 B";
        }

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024d && unit < units.Length - 1)
        {
            value /= 1024d;
            unit++;
        }

        return unit == 0 ? $"{value:0} {units[unit]}" : $"{value:0.0} {units[unit]}";
    }

    internal static string BuildSubmitProgressTitle(SubmitProgress progress)
    {
        if (progress.Phase == SubmitPhase.Completed)
        {
            return "Submit complete";
        }

        if (progress.Phase == SubmitPhase.Transferring && progress.FilesTotal > 0)
        {
            return $"Submitting files {progress.FilesCompleted} of {progress.FilesTotal}";
        }

        return progress.Phase switch
        {
            SubmitPhase.Transferring => "Transferring submit content",
            SubmitPhase.Committing => "Committing changelist",
            _ => "Preparing submit"
        };
    }

    internal static string BuildSubmitProgressDetails(SubmitProgress progress)
    {
        string transferProgress = progress.CurrentFileBytesTotal > 0
            ? $"{FormatByteCount(progress.CurrentFileBytesTransferred)} / {FormatByteCount(progress.CurrentFileBytesTotal)}"
            : string.Empty;

        string? transferTarget = !string.IsNullOrWhiteSpace(progress.CurrentFile)
            ? progress.CurrentFile
            : progress.CurrentAction;

        if (!string.IsNullOrWhiteSpace(transferTarget) && !string.IsNullOrWhiteSpace(transferProgress))
        {
            return $"{transferTarget} ({transferProgress})";
        }

        if (!string.IsNullOrWhiteSpace(transferTarget))
        {
            return transferTarget;
        }

        return progress.Phase switch
        {
            SubmitPhase.Transferring => "Uploading file content to Perforce.",
            SubmitPhase.Committing => "Finalizing the changelist on the server.",
            SubmitPhase.Completed => string.Empty,
            _ => "Preparing changelist for submit."
        };
    }

    internal static void ApplySubmitProgress(ProgressViewModel progressViewModel, SubmitProgress progress)
    {
        progressViewModel.Title = BuildSubmitProgressTitle(progress);
        progressViewModel.Details = BuildSubmitProgressDetails(progress);

        bool hasByteProgress = progress.BytesTotal > 0;
        bool hasFileProgress = progress.FilesTotal > 0;
        progressViewModel.Indeterminate = !hasByteProgress && !hasFileProgress;
        progressViewModel.Transferring = hasByteProgress || hasFileProgress;

        if (hasByteProgress)
        {
            long percent = (long)Math.Clamp(progress.BytesTransferred * 100.0 / progress.BytesTotal, 0, 100);
            progressViewModel.StandardProgress.Report(percent);
            return;
        }

        if (hasFileProgress)
        {
            long percent = (long)Math.Clamp(progress.FilesCompleted * 100.0 / progress.FilesTotal, 0, 100);
            progressViewModel.StandardProgress.Report(percent);
        }
    }

    internal static bool IsDefaultChangeId(string changeId) =>
        string.Equals(changeId, "default", StringComparison.OrdinalIgnoreCase)
        || string.Equals(changeId, "0", StringComparison.Ordinal);

    internal static int CountNonEmptyLines(string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return 0;
        }

        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
    }

    internal static string BuildQueuedUndoTitle(ChangeUndoRequest request)
    {
        if (request.SourceKind == ChangeUndoSourceKind.DepotFile)
        {
            return string.IsNullOrWhiteSpace(request.SourceDepotFile)
                ? "Undo file"
                : $"Undo {Path.GetFileName(request.SourceDepotFile)}";
        }

        return $"Undo CL {request.SourceChange.Change}";
    }

    internal static string BuildQueuedUndoSummary(ChangeUndoRequest request)
    {
        string targetChangeId = string.IsNullOrWhiteSpace(request.TargetChangeId)
            ? "default"
            : request.TargetChangeId;

        if (request.PreviewCount > 0)
        {
            return $"Opening {request.PreviewCount} undo file(s) into CL {targetChangeId}.";
        }

        if (request.SourceKind == ChangeUndoSourceKind.DepotFile)
        {
            return $"Opening undo results for {request.SourceSpec} into CL {targetChangeId}.";
        }

        if (request.SourceFileCount > 0)
        {
            return $"Opening undo results from {request.SourceFileCount} submitted file(s) into CL {targetChangeId}.";
        }

        return $"Opening undo results into CL {targetChangeId}.";
    }

    internal static string BuildQueuedReconcileSummary(ReconcileRequest request)
    {
        if (request.LocalPaths.Count == 0)
        {
            return "No reconcile targets queued";
        }

        return request.LocalPaths.Count == 1
            ? request.LocalPaths[0]
            : $"{request.LocalPaths.Count} paths queued";
    }

    internal static void ApplyReconcileProgress(
        ProgressViewModel progressViewModel,
        ReconcilePreviewProgress progress,
        int selectedCount)
    {
        progressViewModel.Title = BuildReconcileProgressTitle(progress, selectedCount);
        progressViewModel.Details = BuildReconcileProgressDetails(progress);

        if (progress.ItemsTotal > 0)
        {
            progressViewModel.Indeterminate = false;
            progressViewModel.Transferring = true;
            long percent = (long)Math.Clamp(progress.ItemsCompleted * 100.0 / progress.ItemsTotal, 0, 100);
            progressViewModel.StandardProgress.Report(percent);
            return;
        }

        progressViewModel.Indeterminate = true;
        progressViewModel.Transferring = false;
    }

    internal static string BuildReconcileProgressTitle(ReconcilePreviewProgress progress, int selectedCount)
    {
        if (progress.Phase == ReconcilePreviewPhase.Completed)
        {
            return "Reconcile complete";
        }

        if (progress.ItemsTotal > 0)
        {
            return progress.Phase == ReconcilePreviewPhase.Matching
                ? $"Matching files {progress.ItemsCompleted} of {progress.ItemsTotal}"
                : $"Reconciling files {progress.ItemsCompleted} of {progress.ItemsTotal}";
        }

        return progress.Phase switch
        {
            ReconcilePreviewPhase.Matching => "Matching moved files",
            ReconcilePreviewPhase.Reconciling when selectedCount > 0 => $"Reconciling {selectedCount} selected item(s)",
            ReconcilePreviewPhase.Reconciling => "Applying reconcile changes",
            _ => "Scanning reconcile targets"
        };
    }

    internal static string BuildReconcileProgressDetails(ReconcilePreviewProgress progress)
    {
        string description = progress.Description?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(description)
            && !string.Equals(description, "Applying reconcile changes...", StringComparison.Ordinal))
        {
            return description;
        }

        return progress.Phase switch
        {
            ReconcilePreviewPhase.Matching => "Comparing add and delete candidates for move pairing.",
            ReconcilePreviewPhase.Completed => string.Empty,
            _ => "Opening selected offline changes into the target changelist."
        };
    }
}
