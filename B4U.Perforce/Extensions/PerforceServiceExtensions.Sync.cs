using System.Text.Json;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Sync operation Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    private const int ProgressTypeSendFile = 1;
    private const int ProgressTypeReceiveFile = 2;
    private const int ProgressTypeFiles = 3;
    private const int ProgressTypeComputation = 4;
    private const int ProgressTypeItems = 5;
    private const int ProgressTypeDirs = 6;
    private const int ProgressTypeDeleteFile = 7;

    private const int ProgressUnitsPercent = 1;
    private const int ProgressUnitsFiles = 2;
    private const int ProgressUnitsKBytes = 3;
    private const int ProgressUnitsMBytes = 4;
    private const int ProgressUnitsItems = 6;
    private const int ProgressUnitsDirs = 7;

    internal sealed class SyncProgressState
    {
        public SyncPhase Phase { get; set; } = SyncPhase.Scanning;
        public int FilesTotal { get; set; }
        public int FilesCompleted { get; set; }
        public int TransferFilesTotal { get; set; }
        public int TransferFilesCompleted { get; set; }
        public long BytesTotal { get; set; }
        public long BytesTransferred { get; set; }
        public long CompletedTransferBytes { get; set; }
        public long CurrentFileBytesTotal { get; set; }
        public long CurrentFileBytesTransferred { get; set; }
        public string? CurrentFile { get; set; }
        public string? CurrentAction { get; set; }
        public string? ActiveTransferKey { get; set; }
        public bool ActiveTransferDoneCounted { get; set; }

        /// <summary>
        /// Tracks file deletions incrementally since P4 API sends one callback per deleted file
        /// with Total=1 each time, rather than a cumulative total.
        /// </summary>
        public int DeletesCompleted { get; set; }

        /// <summary>
        /// True when totals were seeded from a preview plan and should be treated as authoritative.
        /// </summary>
        public bool TotalsSeededFromPreview { get; set; }

        /// <summary>
        /// Tracks whether the native stream has provided whole-operation transfer file counts.
        /// When true, file completion should not also be inferred from per-file done callbacks.
        /// </summary>
        public bool HasWholeOperationTransferCounts { get; set; }
    }

    internal enum SyncActionKind
    {
        Unknown = 0,
        Delete = 1,
        Transfer = 2
    }

    /// <summary>
    /// Syncs files to the specified revision.
    /// </summary>
    /// <param name="svc">Perforce service instance</param>
    /// <param name="paths">Depot paths to sync (supports wildcards like //depot/...)</param>
    /// <param name="revision">Revision specifier (#head, #none, @changelist, @label, etc.)</param>
    /// <param name="options">Sync options (force, safe, preview)</param>
    /// <param name="progress">Progress callback for UI updates</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of sync records for each file affected</returns>
    public static async Task<IReadOnlyList<SyncRecord>> SyncAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        string? revision = null,
        SyncOptions? options = null,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(SyncAsync));
        var results = new List<SyncRecord>();

        if (paths == null || paths.Count == 0)
        {
            return results;
        }

        var args = new List<string>();

        // Add option flags
        if (options?.Force == true)
        {
            args.Add("-f");
        }

        if (options?.SafeUpdate == true)
        {
            args.Add("-s");
        }

        if (options?.Preview == true)
        {
            args.Add("-n");
        }

        // Add paths with optional revision specifier
        foreach (var path in paths)
        {
            var pathWithRev = string.IsNullOrEmpty(revision) ? path : $"{path}{revision}";
            args.Add(pathWithRev);
        }

        // Report initial scanning phase
        progress?.Report(new SyncProgress
        {
            Phase = SyncPhase.Scanning,
            CurrentAction = "Scanning for files to sync..."
        });

        string[] syncArgs = args.ToArray();
        if (!string.IsNullOrEmpty(svc.Port)
            && !string.IsNullOrEmpty(svc.User)
            && !string.IsNullOrEmpty(svc.Client))
        {
            var progressState = progress == null ? null : new SyncProgressState();
            IProgress<PerforceProgressUpdate>? nativeProgress = null;
            if (progressState != null)
            {
                nativeProgress = new Progress<PerforceProgressUpdate>(update =>
                {
                    SyncProgress mapped = MapNativeSyncProgress(update, progressState);
                    progress!.Report(mapped);
                });
            }

            string? output = await svc
                .RunNativeWithProgressAsync("sync", syncArgs, nativeProgress, cancellationToken)
                .ConfigureAwait(false);
            return ParseSyncOutput(svc, output, progress, progressState);
        }

        string? fallbackOutput = await svc.RunAsync("sync", syncArgs).ConfigureAwait(false);
        if (fallbackOutput is null)
        {
            return results;
        }

        return ParseSyncOutput(svc, fallbackOutput, progress, null);
    }

    /// <summary>
    /// Syncs files using a decoupled accumulator pattern.
    /// Native progress callbacks update the accumulator directly on the worker thread,
    /// avoiding UI thread flooding. The caller should sample the accumulator on a timer.
    /// </summary>
    /// <param name="svc">Perforce service instance</param>
    /// <param name="paths">Depot paths to sync</param>
    /// <param name="revision">Revision specifier</param>
    /// <param name="options">Sync options</param>
    /// <param name="accumulator">Thread-safe accumulator updated by native callbacks</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of sync records for each file affected</returns>
    public static async Task<IReadOnlyList<SyncRecord>> SyncWithAccumulatorAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        string? revision,
        SyncOptions? options,
        SyncProgressAccumulator accumulator,
        CancellationToken cancellationToken = default,
        SyncPreviewSummary? previewSummary = null)
    {
        using var _ = svc.Logger.TimeOperation(nameof(SyncWithAccumulatorAsync));
        var results = new List<SyncRecord>();

        if (paths == null || paths.Count == 0)
        {
            accumulator.MarkCompleted();
            return results;
        }

        var args = new List<string>();

        if (options?.Force == true)
            args.Add("-f");

        if (options?.SafeUpdate == true)
            args.Add("-s");

        if (options?.Preview == true)
            args.Add("-n");

        foreach (var path in paths)
        {
            var pathWithRev = string.IsNullOrEmpty(revision) ? path : $"{path}{revision}";
            args.Add(pathWithRev);
        }

        int seededFilesTotal = previewSummary?.TotalFiles ?? 0;
        long seededBytesTotal = previewSummary?.TotalTransferBytes ?? 0;

        // Initialize accumulator with scanning phase.
        accumulator.Update(
            SyncPhase.Scanning,
            filesTotal: seededFilesTotal,
            filesCompleted: 0,
            bytesTotal: seededBytesTotal,
            bytesTransferred: 0,
            currentFileBytesTransferred: 0,
            currentFileBytesTotal: 0,
            currentFile: null,
            currentAction: seededFilesTotal > 0
                ? $"Sync plan ready: {seededFilesTotal} file(s)"
                : "Scanning for files to sync...",
            deletesCompleted: 0);

        string[] syncArgs = args.ToArray();
        if (!string.IsNullOrEmpty(svc.Port)
            && !string.IsNullOrEmpty(svc.User)
            && !string.IsNullOrEmpty(svc.Client))
        {
            var progressState = new SyncProgressState
            {
                FilesTotal = seededFilesTotal,
                BytesTotal = seededBytesTotal,
                TotalsSeededFromPreview = previewSummary is not null
            };

            // Direct callback - runs on worker thread, updates accumulator without UI marshaling
            Action<PerforceProgressUpdate> directCallback = update =>
            {
                UpdateAccumulatorFromNative(update, progressState, accumulator);
            };

            string? output = await svc
                .RunNativeWithProgressCallbackAsync("sync", syncArgs, directCallback, cancellationToken)
                .ConfigureAwait(false);

            results = ParseSyncOutputInternal(svc, output);
            if (results.Count > 0)
            {
                progressState.FilesTotal = Math.Max(progressState.FilesTotal, results.Count);
                progressState.FilesCompleted = Math.Max(progressState.FilesCompleted, results.Count);
                UpdateOverallTransferredBytes(progressState);
                accumulator.Update(
                    progressState.Phase,
                    progressState.FilesTotal,
                    progressState.FilesCompleted,
                    progressState.BytesTotal,
                    progressState.BytesTransferred,
                    progressState.CurrentFileBytesTransferred,
                    progressState.CurrentFileBytesTotal,
                    progressState.CurrentFile,
                    progressState.CurrentAction,
                    progressState.DeletesCompleted);
            }
            accumulator.MarkCompleted();
            return results;
        }

        // Fallback path without progress
        string? fallbackOutput = await svc.RunAsync("sync", syncArgs).ConfigureAwait(false);
        if (fallbackOutput is not null)
        {
            results = ParseSyncOutputInternal(svc, fallbackOutput);
        }

        accumulator.MarkCompleted();
        return results;
    }

    /// <summary>
    /// Updates the accumulator from a native progress callback.
    /// Called on worker thread - must be thread-safe.
    /// </summary>
    private static void UpdateAccumulatorFromNative(
        PerforceProgressUpdate update,
        SyncProgressState state,
        SyncProgressAccumulator accumulator)
    {
        ApplyNativeUpdate(update, state);

        // Push to accumulator (thread-safe)
        accumulator.Update(
            state.Phase,
            state.FilesTotal,
            state.FilesCompleted,
            state.BytesTotal,
            state.BytesTransferred,
            state.CurrentFileBytesTransferred,
            state.CurrentFileBytesTotal,
            state.CurrentFile,
            state.CurrentAction,
            state.DeletesCompleted);
    }

    /// <summary>
    /// Parse sync output without progress reporting (for accumulator path).
    /// </summary>
    private static List<SyncRecord> ParseSyncOutputInternal(PerforceService svc, string? output)
    {
        var results = new List<SyncRecord>();
        if (string.IsNullOrWhiteSpace(output))
            return results;

        try
        {
            foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                using JsonDocument doc = JsonDocument.Parse(line);
                if (doc.RootElement.ValueKind != JsonValueKind.Object
                    || !doc.RootElement.TryGetProperty("depotFile", out _))
                {
                    continue;
                }

                SyncRecord? record = doc.RootElement.Deserialize<SyncRecord>(svc.SerializerOptions);
                if (record is not null)
                    results.Add(record);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing sync records");
        }

        return results;
    }

    private static IReadOnlyList<SyncRecord> ParseSyncOutput(
        PerforceService svc,
        string? output,
        IProgress<SyncProgress>? progress,
        SyncProgressState? progressState)
    {
        var results = new List<SyncRecord>();
        if (string.IsNullOrWhiteSpace(output))
        {
            progress?.Report(new SyncProgress
            {
                Phase = SyncPhase.Completed,
                FilesCompleted = 0,
                FilesTotal = progressState?.FilesTotal ?? 0,
                BytesTransferred = progressState?.BytesTransferred ?? 0,
                BytesTotal = progressState?.BytesTotal ?? 0
            });
            return results;
        }

        try
        {
            int fileCount = 0;
            foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                using JsonDocument doc = JsonDocument.Parse(line);
                if (doc.RootElement.ValueKind != JsonValueKind.Object
                    || !doc.RootElement.TryGetProperty("depotFile", out _))
                {
                    continue;
                }

                SyncRecord? record = doc.RootElement.Deserialize<SyncRecord>(svc.SerializerOptions);
                if (record is null)
                {
                    continue;
                }

                results.Add(record);
                fileCount++;

                // Report progress for each file
                progress?.Report(new SyncProgress
                {
                    Phase = SyncPhase.Transferring,
                    FilesCompleted = Math.Max(fileCount, progressState?.FilesCompleted ?? 0),
                    FilesTotal = Math.Max(fileCount, progressState?.FilesTotal ?? 0),
                    BytesTransferred = progressState?.BytesTransferred ?? 0,
                    BytesTotal = progressState?.BytesTotal ?? 0,
                    CurrentFile = record.DepotFile,
                    CurrentAction = record.Action
                });
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing sync records");
            return [];
        }

        // Report completion
        progress?.Report(new SyncProgress
        {
            Phase = SyncPhase.Completed,
            FilesCompleted = results.Count,
            FilesTotal = Math.Max(results.Count, progressState?.FilesTotal ?? 0),
            BytesTransferred = progressState?.BytesTransferred ?? 0,
            BytesTotal = progressState?.BytesTotal ?? 0
        });

        return results;
    }

    internal static SyncProgress MapNativeSyncProgress(PerforceProgressUpdate update, SyncProgressState state)
    {
        ApplyNativeUpdate(update, state);

        return new SyncProgress
        {
            Phase = state.Phase,
            FilesTotal = state.FilesTotal,
            FilesCompleted = state.FilesCompleted,
            BytesTotal = state.BytesTotal,
            BytesTransferred = state.BytesTransferred,
            CurrentFileBytesTransferred = state.CurrentFileBytesTransferred,
            CurrentFileBytesTotal = state.CurrentFileBytesTotal,
            CurrentFile = state.CurrentFile,
            CurrentAction = state.CurrentAction
        };
    }

    private static void ApplyNativeUpdate(PerforceProgressUpdate update, SyncProgressState state)
    {
        // Preview-derived totals are authoritative for operation-level denominators.
        // Native callback totals remain useful for phase and completion progression.
        SyncPhase nextPhase = DeterminePhase(update);
        if (nextPhase != state.Phase)
        {
            state.Phase = nextPhase;
            state.CurrentFile = null;
            state.CurrentAction = null;

            if (nextPhase == SyncPhase.Transferring)
            {
                if (state.TotalsSeededFromPreview)
                {
                    state.FilesCompleted = Math.Min(state.FilesTotal, state.DeletesCompleted + state.TransferFilesCompleted);
                }
                else
                {
                    state.FilesTotal = state.TransferFilesTotal;
                    state.FilesCompleted = state.TransferFilesCompleted;
                }
            }
            else if (nextPhase == SyncPhase.Deleting)
            {
                state.FilesCompleted = state.DeletesCompleted;
                if (!state.TotalsSeededFromPreview)
                {
                    state.FilesTotal = Math.Max(state.FilesTotal, state.DeletesCompleted);
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(update.Description))
        {
            state.CurrentAction = update.Description;
            state.CurrentFile = LooksLikePath(update.Description) ? update.Description : null;
        }

        long totalValue = update.Total;
        long currentValue = update.Done && update.Total > 0 ? update.Total : update.Current;

        switch (update.Units)
        {
            case ProgressUnitsFiles:
            case ProgressUnitsItems:
            case ProgressUnitsDirs:
                if (state.Phase == SyncPhase.Transferring || update.Type == ProgressTypeFiles)
                {
                    state.HasWholeOperationTransferCounts = true;
                    if (totalValue > 0)
                    {
                        state.TransferFilesTotal = Math.Max(state.TransferFilesTotal, (int)Math.Min(totalValue, int.MaxValue));
                    }

                    if (currentValue > 0)
                    {
                        state.TransferFilesCompleted = Math.Max(state.TransferFilesCompleted, (int)Math.Min(currentValue, int.MaxValue));
                    }

                    if (state.TotalsSeededFromPreview)
                    {
                        state.FilesCompleted = Math.Min(state.FilesTotal, state.DeletesCompleted + state.TransferFilesCompleted);
                    }
                    else
                    {
                        state.FilesTotal = state.TransferFilesTotal;
                        state.FilesCompleted = state.TransferFilesCompleted;
                    }
                }
                else if (totalValue > 0)
                {
                    if (!state.TotalsSeededFromPreview)
                    {
                        state.FilesTotal = Math.Max(state.FilesTotal, (int)Math.Min(totalValue, int.MaxValue));
                    }

                    if (currentValue > 0)
                    {
                        state.FilesCompleted = Math.Max(state.FilesCompleted, (int)Math.Min(currentValue, int.MaxValue));
                    }
                }
                break;

            case ProgressUnitsKBytes:
            case ProgressUnitsMBytes:
                long multiplier = update.Units == ProgressUnitsMBytes ? 1024L * 1024L : 1024L;
                if (update.Type == ProgressTypeReceiveFile || update.Type == ProgressTypeSendFile)
                {
                    UpdateTransferSubProgress(update, state, totalValue, currentValue, multiplier);
                    break;
                }

                if (!state.TotalsSeededFromPreview && totalValue > 0)
                {
                    state.BytesTotal = Math.Max(state.BytesTotal, totalValue * multiplier);
                }

                if (currentValue > 0)
                {
                    state.BytesTransferred = Math.Max(state.BytesTransferred, currentValue * multiplier);
                }
                break;
        }

        if ((update.Type == ProgressTypeReceiveFile || update.Type == ProgressTypeSendFile)
            && update.FileSize > 0)
        {
            if (state.CurrentFileBytesTotal <= 0)
            {
                state.CurrentFileBytesTotal = update.FileSize;
            }

            if (!state.TotalsSeededFromPreview)
            {
                state.BytesTotal = Math.Max(state.BytesTotal, state.CompletedTransferBytes + state.CurrentFileBytesTotal);
            }
        }

        if (update.Type == ProgressTypeFiles && totalValue > 0)
        {
            state.HasWholeOperationTransferCounts = true;
            state.TransferFilesTotal = Math.Max(state.TransferFilesTotal, (int)Math.Min(totalValue, int.MaxValue));
            state.TransferFilesCompleted = Math.Max(state.TransferFilesCompleted, (int)Math.Min(currentValue, int.MaxValue));
            if (state.TotalsSeededFromPreview)
            {
                state.FilesCompleted = Math.Min(state.FilesTotal, state.DeletesCompleted + state.TransferFilesCompleted);
            }
            else
            {
                state.FilesTotal = state.TransferFilesTotal;
                state.FilesCompleted = state.TransferFilesCompleted;
            }
        }

        if ((update.Type == ProgressTypeReceiveFile || update.Type == ProgressTypeSendFile) && update.Done)
        {
            CompleteTransferFileIfNeeded(state);
        }

        // Delete callbacks report one file at a time and reuse Total=1 each time.
        if (update.Type == ProgressTypeDeleteFile)
        {
            if (update.Done)
            {
                state.DeletesCompleted++;
            }

            if (state.Phase == SyncPhase.Deleting)
            {
                state.FilesCompleted = state.DeletesCompleted;
                if (!state.TotalsSeededFromPreview)
                {
                    state.FilesTotal = Math.Max(state.FilesTotal, state.DeletesCompleted);
                }
            }
        }

        UpdateOverallTransferredBytes(state);
    }

    private static SyncPhase DeterminePhase(PerforceProgressUpdate update)
    {
        return update.Type switch
        {
            ProgressTypeDeleteFile => SyncPhase.Deleting,
            ProgressTypeReceiveFile or ProgressTypeSendFile or ProgressTypeFiles => SyncPhase.Transferring,
            ProgressTypeComputation or ProgressTypeItems or ProgressTypeDirs => SyncPhase.Scanning,
            _ when update.Units == ProgressUnitsPercent => SyncPhase.Transferring,
            _ => SyncPhase.Scanning
        };
    }

    private static bool LooksLikePath(string value) =>
        value.Contains("//", StringComparison.Ordinal)
        || value.Contains('\\', StringComparison.Ordinal)
        || value.Contains('/', StringComparison.Ordinal);

    private static void UpdateTransferSubProgress(
        PerforceProgressUpdate update,
        SyncProgressState state,
        long totalValue,
        long currentValue,
        long multiplier)
    {
        string transferKey = BuildTransferKey(update, state);
        bool isNewTransfer = !string.Equals(state.ActiveTransferKey, transferKey, StringComparison.Ordinal)
            || (currentValue > 0 && currentValue * multiplier < state.CurrentFileBytesTransferred);

        if (isNewTransfer)
        {
            state.ActiveTransferKey = transferKey;
            state.ActiveTransferDoneCounted = false;
            state.CurrentFileBytesTransferred = 0;
            state.CurrentFileBytesTotal = 0;
        }

        long fileTotalBytes = 0;
        if (totalValue > 0)
        {
            fileTotalBytes = totalValue * multiplier;
        }

        if (update.FileSize > 0)
        {
            fileTotalBytes = Math.Max(fileTotalBytes, update.FileSize);
        }

        if (fileTotalBytes > 0)
        {
            state.CurrentFileBytesTotal = Math.Max(state.CurrentFileBytesTotal, fileTotalBytes);
        }

        long currentBytes = currentValue > 0 ? currentValue * multiplier : 0;
        if (state.CurrentFileBytesTotal > 0)
        {
            currentBytes = Math.Min(currentBytes, state.CurrentFileBytesTotal);
        }

        if (currentBytes > 0)
        {
            state.CurrentFileBytesTransferred = Math.Max(state.CurrentFileBytesTransferred, currentBytes);
        }

        if (!state.TotalsSeededFromPreview && state.CurrentFileBytesTotal > 0)
        {
            state.BytesTotal = Math.Max(state.BytesTotal, state.CompletedTransferBytes + state.CurrentFileBytesTotal);
        }
    }

    private static void CompleteTransferFileIfNeeded(SyncProgressState state)
    {
        if (state.ActiveTransferDoneCounted)
        {
            return;
        }

        long completedFileBytes = state.CurrentFileBytesTotal > 0
            ? state.CurrentFileBytesTotal
            : state.CurrentFileBytesTransferred;

        if (completedFileBytes > 0)
        {
            state.CompletedTransferBytes += completedFileBytes;
        }

        if (!state.HasWholeOperationTransferCounts)
        {
            state.TransferFilesCompleted++;
            if (state.TotalsSeededFromPreview)
            {
                state.FilesCompleted = Math.Min(state.FilesTotal, state.DeletesCompleted + state.TransferFilesCompleted);
            }
            else
            {
                state.FilesCompleted = state.TransferFilesCompleted;
                state.FilesTotal = Math.Max(state.FilesTotal, state.TransferFilesCompleted);
            }
        }

        state.ActiveTransferDoneCounted = true;
        state.CurrentFileBytesTransferred = 0;
        state.CurrentFileBytesTotal = 0;
    }

    private static void UpdateOverallTransferredBytes(SyncProgressState state)
    {
        long totalTransferred = state.CompletedTransferBytes + state.CurrentFileBytesTransferred;
        if (state.TotalsSeededFromPreview && state.BytesTotal > 0)
        {
            totalTransferred = Math.Min(totalTransferred, state.BytesTotal);
        }

        state.BytesTransferred = Math.Max(state.BytesTransferred, totalTransferred);
    }

    private static string BuildTransferKey(PerforceProgressUpdate update, SyncProgressState state)
    {
        if (!string.IsNullOrWhiteSpace(state.CurrentFile))
        {
            return state.CurrentFile;
        }

        if (!string.IsNullOrWhiteSpace(update.Description))
        {
            return update.Description.Trim();
        }

        if (update.FileSize > 0)
        {
            return $"filesize:{update.FileSize}";
        }

        return $"transfer:{update.Type}:{update.Total}";
    }

    /// <summary>
    /// Preview sync operation without actually syncing files.
    /// Returns list of files that would be affected.
    /// </summary>
    /// <param name="svc">Perforce service instance</param>
    /// <param name="paths">Depot paths to preview sync</param>
    /// <param name="revision">Revision specifier</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of files that would be synced</returns>
    public static Task<IReadOnlyList<SyncRecord>> SyncPreviewAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        string? revision = null,
        CancellationToken cancellationToken = default)
    {
        return SyncAsync(svc, paths, revision, new SyncOptions { Preview = true }, null, cancellationToken);
    }

    /// <summary>
    /// Computes a deterministic preview summary for an upcoming sync operation.
    /// </summary>
    /// <param name="svc">Perforce service instance.</param>
    /// <param name="paths">Depot paths to preview.</param>
    /// <param name="revision">Optional revision specifier.</param>
    /// <param name="options">Sync options to mirror for preview.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Aggregated preview summary.</returns>
    public static async Task<SyncPreviewSummary> GetSyncPreviewSummaryAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        string? revision = null,
        SyncOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var previewOptions = options is null
            ? new SyncOptions { Preview = true }
            : new SyncOptions
            {
                Force = options.Force,
                SafeUpdate = options.SafeUpdate,
                ChangelistFilter = options.ChangelistFilter,
                Preview = true
            };

        IReadOnlyList<SyncRecord> previewRecords = await SyncAsync(
            svc,
            paths,
            revision,
            previewOptions,
            progress: null,
            cancellationToken).ConfigureAwait(false);

        return BuildSyncPreviewSummary(previewRecords);
    }

    /// <summary>
    /// Builds a preview summary from sync preview records.
    /// </summary>
    /// <param name="records">Preview records.</param>
    /// <returns>Preview summary.</returns>
    internal static SyncPreviewSummary BuildSyncPreviewSummary(IReadOnlyList<SyncRecord> records)
    {
        int transferFiles = 0;
        int deleteFiles = 0;
        long totalTransferBytes = 0;

        foreach (SyncRecord record in records)
        {
            SyncActionKind actionKind = ClassifySyncAction(record.Action);
            if (actionKind == SyncActionKind.Delete)
            {
                deleteFiles++;
                continue;
            }

            if (actionKind == SyncActionKind.Transfer)
            {
                transferFiles++;
                if (record.FileSize > 0)
                {
                    totalTransferBytes += record.FileSize;
                }
            }
        }

        return new SyncPreviewSummary
        {
            TotalFiles = records.Count,
            TransferFiles = transferFiles,
            DeleteFiles = deleteFiles,
            TotalTransferBytes = totalTransferBytes,
            Records = records
        };
    }

    internal static SyncActionKind ClassifySyncAction(string? action)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            return SyncActionKind.Unknown;
        }

        if (action.Contains("deleted", StringComparison.OrdinalIgnoreCase)
            || action.Contains("delete", StringComparison.OrdinalIgnoreCase)
            || action.Contains("removed", StringComparison.OrdinalIgnoreCase))
        {
            return SyncActionKind.Delete;
        }

        if (action.Contains("added", StringComparison.OrdinalIgnoreCase)
            || action.Contains("updated", StringComparison.OrdinalIgnoreCase)
            || action.Contains("refresh", StringComparison.OrdinalIgnoreCase)
            || action.Contains("replaced", StringComparison.OrdinalIgnoreCase))
        {
            return SyncActionKind.Transfer;
        }

        return SyncActionKind.Unknown;
    }

    /// <summary>
    /// Quick sync to head revision.
    /// </summary>
    /// <param name="svc">Perforce service instance</param>
    /// <param name="paths">Depot paths to sync</param>
    /// <param name="progress">Progress callback</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of synced files</returns>
    public static Task<IReadOnlyList<SyncRecord>> SyncToHeadAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return SyncAsync(svc, paths, "#head", null, progress, cancellationToken);
    }

    /// <summary>
    /// Sync to a specific changelist.
    /// </summary>
    /// <param name="svc">Perforce service instance</param>
    /// <param name="paths">Depot paths to sync</param>
    /// <param name="changelistNumber">Changelist number to sync to</param>
    /// <param name="options">Sync options</param>
    /// <param name="progress">Progress callback</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of synced files</returns>
    public static Task<IReadOnlyList<SyncRecord>> SyncToChangelistAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        string changelistNumber,
        SyncOptions? options = null,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return SyncAsync(svc, paths, $"@{changelistNumber}", options, progress, cancellationToken);
    }

    /// <summary>
    /// Sync to a specific revision number.
    /// </summary>
    /// <param name="svc">Perforce service instance</param>
    /// <param name="paths">Depot paths to sync</param>
    /// <param name="revisionNumber">Revision number to sync to</param>
    /// <param name="options">Sync options</param>
    /// <param name="progress">Progress callback</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of synced files</returns>
    public static Task<IReadOnlyList<SyncRecord>> SyncToRevisionAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        int revisionNumber,
        SyncOptions? options = null,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return SyncAsync(svc, paths, $"#{revisionNumber}", options, progress, cancellationToken);
    }

    /// <summary>
    /// Force sync files even if already at the specified revision.
    /// </summary>
    /// <param name="svc">Perforce service instance</param>
    /// <param name="paths">Depot paths to sync</param>
    /// <param name="revision">Revision specifier</param>
    /// <param name="progress">Progress callback</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of synced files</returns>
    public static Task<IReadOnlyList<SyncRecord>> ForceSyncAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        string? revision = null,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return SyncAsync(svc, paths, revision, new SyncOptions { Force = true }, progress, cancellationToken);
    }
}
