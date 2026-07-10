using System.Text.Json;
using System.Text.RegularExpressions;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Sync operation Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    internal sealed class SyncProgressState : INativeTransferProgressState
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
        public int PlannedTransferFiles { get; set; }
        public int PlannedDeleteFiles { get; set; }
        public int PlannedFiles => PlannedTransferFiles + PlannedDeleteFiles;
        public int LiveOutputRecords { get; set; }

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

        List<string>? args = await BuildSyncArgsAsync(svc, paths, revision, options, cancellationToken)
            .ConfigureAwait(false);
        if (args is null)
        {
            return results;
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
                object progressStateGate = new();
                nativeProgress = new Progress<PerforceProgressUpdate>(update =>
                {
                    SyncProgress mapped;
                    lock (progressStateGate)
                    {
                        mapped = MapNativeSyncProgress(update, progressState);
                    }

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

        List<string>? args = await BuildSyncArgsAsync(svc, paths, revision, options, cancellationToken)
            .ConfigureAwait(false);
        if (args is null)
        {
            accumulator.MarkCompleted();
            return results;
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

            object progressStateGate = new();
            var streamedResults = new List<SyncRecord>();

            void PublishLiveSyncRecord(JsonElement element)
            {
                lock (progressStateGate)
                {
                    if (TryApplyLiveSyncOutput(svc, element, progressState, accumulator, out SyncRecord? record))
                    {
                        streamedResults.Add(record!);
                    }
                }
            }

            // Direct callback - runs on worker thread, updates accumulator without UI marshaling
            Action<PerforceProgressUpdate> directCallback = update =>
            {
                lock (progressStateGate)
                {
                    UpdateAccumulatorFromNative(update, progressState, accumulator);
                }
            };

            string? output = await svc
                .RunNativeWithProgressCallbackAsync(
                    "sync",
                    syncArgs,
                    directCallback,
                    PublishLiveSyncRecord,
                    collectOutput: false,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            lock (progressStateGate)
            {
                results = [.. streamedResults];
            }

            if (results.Count == 0)
            {
                results = ParseSyncOutputInternal(svc, output);
            }

            if (results.Count > 0)
            {
                progressState.FilesTotal = Math.Max(progressState.FilesTotal, results.Count);
                progressState.FilesCompleted = Math.Max(progressState.FilesCompleted, results.Count);
                progressState.BytesTransferred = NativeTransferProgressMapper.UpdateOverallTransferredBytes(
                    progressState,
                    clampToTotal: progressState.TotalsSeededFromPreview,
                    progressState.BytesTotal,
                    progressState.BytesTransferred);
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

    internal static bool TryApplyLiveSyncOutput(
        PerforceService svc,
        JsonElement element,
        SyncProgressState state,
        SyncProgressAccumulator accumulator,
        out SyncRecord? record)
    {
        record = null;
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty("depotFile", out _))
        {
            return false;
        }

        record = JsonSerializer.Deserialize<SyncRecord>(element.GetRawText(), svc.SerializerOptions);
        if (record is null)
        {
            return false;
        }

        state.LiveOutputRecords++;
        SyncActionKind actionKind = ClassifySyncAction(record.Action);
        if (actionKind == SyncActionKind.Delete)
        {
            state.PlannedDeleteFiles++;
        }
        else if (actionKind == SyncActionKind.Transfer)
        {
            state.PlannedTransferFiles++;
            state.TransferFilesTotal = Math.Max(state.TransferFilesTotal, state.PlannedTransferFiles);
            if (!state.TotalsSeededFromPreview && record.FileSize > 0)
            {
                state.BytesTotal += record.FileSize;
            }
        }

        int filesTotal = state.Phase switch
        {
            SyncPhase.Deleting => Math.Max(state.PlannedDeleteFiles, state.DeletesCompleted),
            SyncPhase.Transferring => Math.Max(state.TransferFilesTotal, state.TransferFilesCompleted),
            _ => state.PlannedFiles
        };

        int filesCompleted = state.Phase switch
        {
            SyncPhase.Deleting => state.DeletesCompleted,
            SyncPhase.Transferring => state.TransferFilesCompleted,
            _ => state.PlannedFiles
        };

        int accumulatorFilesTotal = filesTotal;
        int accumulatorFilesCompleted = filesCompleted;
        if (state.Phase == SyncPhase.Scanning)
        {
            state.CurrentAction = BuildLiveSyncPlanningAction(state.PlannedFiles, state.PlannedDeleteFiles, state.PlannedTransferFiles);
            state.CurrentFile = record.DepotFile;
            accumulatorFilesTotal = 0;
            accumulatorFilesCompleted = 0;
        }
        else
        {
            state.FilesTotal = Math.Max(state.FilesTotal, filesTotal);
        }

        accumulator.Update(
            state.Phase,
            accumulatorFilesTotal,
            accumulatorFilesCompleted,
            state.BytesTotal,
            state.BytesTransferred,
            state.CurrentFileBytesTransferred,
            state.CurrentFileBytesTotal,
            state.CurrentFile,
            state.CurrentAction,
            state.DeletesCompleted);

        if (state.LiveOutputRecords <= 10 || state.LiveOutputRecords % 1000 == 0)
        {
            svc.Logger.Debug(
                "Live sync output records={OutputRecords}; latest {Action} {DepotFile}; planned delete={DeleteFiles} transfer={TransferFiles} bytes={BytesTotal}",
                state.LiveOutputRecords,
                record.Action,
                record.DepotFile,
                state.PlannedDeleteFiles,
                state.PlannedTransferFiles,
                state.BytesTotal);
        }

        return true;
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

        IReadOnlyList<SyncRecord> parsed = PerforceJsonRecordParser.ParseRecords<SyncRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(ParseSyncOutputInternal),
            element => element.ValueKind == JsonValueKind.Object && element.TryGetProperty("depotFile", out _));
        results.AddRange(parsed);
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

        IReadOnlyList<SyncRecord> parsed = PerforceJsonRecordParser.ParseRecords<SyncRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(ParseSyncOutput),
            element => element.ValueKind == JsonValueKind.Object && element.TryGetProperty("depotFile", out _));
        results.AddRange(parsed);

        int fileCount = 0;
        foreach (SyncRecord record in parsed)
        {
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
                    state.FilesTotal = Math.Max(state.TransferFilesTotal, state.PlannedTransferFiles);
                    state.FilesCompleted = state.TransferFilesCompleted;
                }
            }
            else if (nextPhase == SyncPhase.Deleting)
            {
                state.FilesCompleted = state.DeletesCompleted;
                if (!state.TotalsSeededFromPreview)
                {
                    state.FilesTotal = Math.Max(state.PlannedDeleteFiles, state.DeletesCompleted);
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
            case NativeProgressConstants.UnitsFiles:
            case NativeProgressConstants.UnitsItems:
            case NativeProgressConstants.UnitsDirs:
                if (state.Phase == SyncPhase.Transferring || update.Type == NativeProgressConstants.TypeFiles)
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
                        state.FilesTotal = Math.Max(state.TransferFilesTotal, state.PlannedTransferFiles);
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

            case NativeProgressConstants.UnitsKBytes:
            case NativeProgressConstants.UnitsMBytes:
                long multiplier = NativeTransferProgressMapper.GetBytesUnitMultiplier(update.Units);
                if (update.Type == NativeProgressConstants.TypeReceiveFile || update.Type == NativeProgressConstants.TypeSendFile)
                {
                    state.BytesTotal = NativeTransferProgressMapper.UpdateTransferProgress(
                        update,
                        state,
                        totalValue,
                        currentValue,
                        multiplier,
                        state.CurrentFile,
                        transferKeyPrefix: "transfer",
                        updateBytesTotal: !state.TotalsSeededFromPreview,
                        state.BytesTotal);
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

        if (update.Type == NativeProgressConstants.TypeFiles && totalValue > 0)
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
                state.FilesTotal = Math.Max(state.TransferFilesTotal, state.PlannedTransferFiles);
                state.FilesCompleted = state.TransferFilesCompleted;
            }
        }

        if ((update.Type == NativeProgressConstants.TypeReceiveFile || update.Type == NativeProgressConstants.TypeSendFile) && update.Done)
        {
            if (NativeTransferProgressMapper.CompleteTransferFileIfNeeded(state) && !state.HasWholeOperationTransferCounts)
            {
                state.TransferFilesCompleted++;
                if (state.TotalsSeededFromPreview)
                {
                    state.FilesCompleted = Math.Min(state.FilesTotal, state.DeletesCompleted + state.TransferFilesCompleted);
                }
                else
                {
                    state.FilesCompleted = state.TransferFilesCompleted;
                    state.FilesTotal = Math.Max(
                        Math.Max(state.FilesTotal, state.PlannedTransferFiles),
                        state.TransferFilesCompleted);
                }
            }
        }

        // Delete callbacks report one file at a time and reuse Total=1 each time.
        if (update.Type == NativeProgressConstants.TypeDeleteFile)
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
                    state.FilesTotal = Math.Max(state.PlannedDeleteFiles, state.DeletesCompleted);
                }
            }
        }

        state.BytesTransferred = NativeTransferProgressMapper.UpdateOverallTransferredBytes(
            state,
            clampToTotal: state.TotalsSeededFromPreview,
            state.BytesTotal,
            state.BytesTransferred);
    }

    private static SyncPhase DeterminePhase(PerforceProgressUpdate update)
    {
        return update.Type switch
        {
            NativeProgressConstants.TypeDeleteFile => SyncPhase.Deleting,
            NativeProgressConstants.TypeReceiveFile or NativeProgressConstants.TypeSendFile or NativeProgressConstants.TypeFiles => SyncPhase.Transferring,
            NativeProgressConstants.TypeComputation or NativeProgressConstants.TypeItems or NativeProgressConstants.TypeDirs => SyncPhase.Scanning,
            _ when update.Units == NativeProgressConstants.UnitsPercent => SyncPhase.Transferring,
            _ => SyncPhase.Scanning
        };
    }

    private static bool LooksLikePath(string value) =>
        value.Contains("//", StringComparison.Ordinal)
        || value.Contains('\\', StringComparison.Ordinal)
        || value.Contains('/', StringComparison.Ordinal);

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
    /// Computes a sync preview summary while publishing native preview output records to an accumulator.
    /// </summary>
    /// <param name="svc">Perforce service instance.</param>
    /// <param name="paths">Depot paths to preview.</param>
    /// <param name="revision">Optional revision specifier.</param>
    /// <param name="options">Sync options to mirror for preview.</param>
    /// <param name="accumulator">Accumulator updated as preview records arrive.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Aggregated preview summary.</returns>
    public static async Task<SyncPreviewSummary> GetSyncPreviewSummaryWithAccumulatorAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        string? revision,
        SyncOptions? options,
        SyncProgressAccumulator accumulator,
        CancellationToken cancellationToken = default)
    {
        if (paths.Count == 0)
        {
            return new SyncPreviewSummary();
        }

        if (string.IsNullOrEmpty(svc.Port)
            || string.IsNullOrEmpty(svc.User)
            || string.IsNullOrEmpty(svc.Client))
        {
            return await svc.GetSyncPreviewSummaryAsync(paths, revision, options, cancellationToken).ConfigureAwait(false);
        }

        var previewOptions = options is null
            ? new SyncOptions { Preview = true }
            : new SyncOptions
            {
                Force = options.Force,
                SafeUpdate = options.SafeUpdate,
                ChangelistFilter = options.ChangelistFilter,
                Preview = true
            };

        List<string>? args = await BuildSyncArgsAsync(svc, paths, revision, previewOptions, cancellationToken)
            .ConfigureAwait(false);
        if (args is null)
        {
            return new SyncPreviewSummary();
        }

        var previewRecords = new List<SyncRecord>();
        int transferFiles = 0;
        int deleteFiles = 0;
        long transferBytes = 0;
        object gate = new();

        void PublishPreviewRecord(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty("depotFile", out _))
            {
                return;
            }

            SyncRecord? record = JsonSerializer.Deserialize<SyncRecord>(element.GetRawText(), svc.SerializerOptions);
            if (record is null)
            {
                return;
            }

            lock (gate)
            {
                previewRecords.Add(record);
                SyncActionKind actionKind = ClassifySyncAction(record.Action);
                if (actionKind == SyncActionKind.Delete)
                {
                    deleteFiles++;
                }
                else if (actionKind == SyncActionKind.Transfer)
                {
                    transferFiles++;
                    if (record.FileSize > 0)
                    {
                        transferBytes += record.FileSize;
                    }
                }

                int plannedCount = previewRecords.Count;
                accumulator.Update(
                    SyncPhase.Scanning,
                    filesTotal: plannedCount + 1,
                    filesCompleted: plannedCount,
                    bytesTotal: transferBytes,
                    bytesTransferred: 0,
                    currentFileBytesTransferred: 0,
                    currentFileBytesTotal: 0,
                    currentFile: record.DepotFile,
                    currentAction: BuildStreamingPreviewAction(plannedCount, deleteFiles, transferFiles),
                    deletesCompleted: 0);
            }
        }

        string? output = await svc.RunNativeWithProgressCallbackAsync(
            "sync",
            args.ToArray(),
            progressCallback: null,
            outputCallback: PublishPreviewRecord,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        if (previewRecords.Count == 0)
        {
            IReadOnlyList<SyncRecord> parsed = ParseSyncOutputInternal(svc, output);
            previewRecords.AddRange(parsed);
        }

        return BuildSyncPreviewSummary(previewRecords);
    }

    private static string BuildStreamingPreviewAction(int plannedCount, int deleteFiles, int transferFiles)
    {
        if (deleteFiles > 0 && transferFiles > 0)
        {
            return $"Planning sync: found {plannedCount} file(s), {deleteFiles} remove, {transferFiles} copy.";
        }

        if (deleteFiles > 0)
        {
            return $"Planning sync: found {plannedCount} file(s), {deleteFiles} remove.";
        }

        if (transferFiles > 0)
        {
            return $"Planning sync: found {plannedCount} file(s), {transferFiles} copy.";
        }

        return $"Planning sync: found {plannedCount} file(s).";
    }

    private static string BuildLiveSyncPlanningAction(int plannedCount, int deleteFiles, int transferFiles)
    {
        if (deleteFiles > 0 && transferFiles > 0)
        {
            return $"Preparing sync: found {plannedCount} file(s), {deleteFiles} remove, {transferFiles} copy.";
        }

        if (deleteFiles > 0)
        {
            return $"Preparing sync: found {plannedCount} file(s), {deleteFiles} remove.";
        }

        if (transferFiles > 0)
        {
            return $"Preparing sync: found {plannedCount} file(s), {transferFiles} copy.";
        }

        return $"Preparing sync: found {plannedCount} file(s).";
    }

    private static async Task<List<string>?> BuildSyncArgsAsync(
        PerforceService svc,
        IReadOnlyList<string> paths,
        string? revision,
        SyncOptions? options,
        CancellationToken cancellationToken)
    {
        List<string> targetPaths = await ResolveSyncTargetPathsAsync(svc, paths, options, cancellationToken)
            .ConfigureAwait(false);
        if (targetPaths.Count == 0)
        {
            return null;
        }

        var args = new List<string>(targetPaths.Count + 3);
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

        foreach (string path in targetPaths)
        {
            args.Add(string.IsNullOrEmpty(revision) ? path : $"{path}{revision}");
        }

        return args;
    }

    private static async Task<List<string>> ResolveSyncTargetPathsAsync(
        PerforceService svc,
        IReadOnlyList<string> paths,
        SyncOptions? options,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options?.ChangelistFilter))
        {
            return [.. paths];
        }

        IReadOnlyList<DescribeRecord> describeRecords = await svc.DescribeAsync(
            [options.ChangelistFilter],
            numFiles: 0,
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (describeRecords.Count == 0)
        {
            return [];
        }

        var filtered = new List<string>();
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (DescribeFile file in describeRecords.SelectMany(static record => record.Files))
        {
            if (string.IsNullOrWhiteSpace(file.DepotFile))
            {
                continue;
            }

            bool matchesRequestedPath = paths.Any(path => SyncTargetContainsDepotFile(path, file.DepotFile));
            if (matchesRequestedPath && seen.Add(file.DepotFile))
            {
                filtered.Add(file.DepotFile);
            }
        }

        return filtered;
    }

    internal static bool SyncTargetContainsDepotFile(string targetPath, string depotFile)
    {
        if (string.IsNullOrWhiteSpace(targetPath) || string.IsNullOrWhiteSpace(depotFile))
        {
            return false;
        }

        string normalizedTarget = StripRevisionSpecifier(targetPath).Replace('\\', '/');
        string normalizedDepotFile = StripRevisionSpecifier(depotFile).Replace('\\', '/');
        if (string.Equals(normalizedTarget, normalizedDepotFile, StringComparison.Ordinal))
        {
            return true;
        }

        int recursiveWildcardIndex = normalizedTarget.IndexOf("...", StringComparison.Ordinal);
        if (recursiveWildcardIndex >= 0)
        {
            string prefix = normalizedTarget[..recursiveWildcardIndex];
            return normalizedDepotFile.StartsWith(prefix, StringComparison.Ordinal);
        }

        if (normalizedTarget.Contains('*', StringComparison.Ordinal))
        {
            string pattern = "^" + Regex.Escape(normalizedTarget)
                .Replace("\\*", "[^/]*", StringComparison.Ordinal) + "$";
            return Regex.IsMatch(normalizedDepotFile, pattern, RegexOptions.CultureInvariant);
        }

        return false;
    }

    private static string StripRevisionSpecifier(string path)
    {
        int revisionIndex = path.IndexOfAny(['#', '@']);
        return revisionIndex > 0 ? path[..revisionIndex] : path;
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
