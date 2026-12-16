using System.IO;
using System.Text.Json;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Reconcile and status preview Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    internal sealed class ReconcilePreviewProgressState
    {
        public ReconcilePreviewPhase Phase { get; set; } = ReconcilePreviewPhase.Scanning;
        public int ItemsTotal { get; set; }
        public int ItemsCompleted { get; set; }
        public string? Description { get; set; }
    }

    /// <summary>
    /// Runs a simple reconcile against a single path spec.
    /// </summary>
    public static Task<string?> ReconcileAsync(this PerforceService svc, string pathSpec, string? changeId = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-ead", "-M", "-f" };
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        args.Add(pathSpec);
        return svc.RunRawAsync("reconcile", args.ToArray());
    }

    /// <summary>
    /// Runs <c>p4 status</c> to preview reconcile results for the provided workspace paths.
    /// </summary>
    public static async Task<IReadOnlyList<ReconcilePreviewRecord>> StatusPreviewAsync(
        this PerforceService svc,
        IReadOnlyList<string> localPaths,
        bool includeEdits = true,
        bool includeAdds = true,
        bool includeDeletes = true,
        bool useIgnoreFile = true,
        bool detectMoves = true,
        bool minimizeDigest = true,
        int parallelism = 0,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(StatusPreviewAsync));
        var results = new List<ReconcilePreviewRecord>();

        string[] args = BuildReconcileArguments(
            previewOnly: true,
            localPaths,
            includeEdits,
            includeAdds,
            includeDeletes,
            useIgnoreFile,
            detectMoves,
            minimizeDigest,
            changeId: null,
            parallelism);

        string? output = await svc.RunAsync("status", args).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return results;
        }

        return ParseStatusPreviewOutput(output, svc.SerializerOptions, svc.Logger);
    }

    /// <summary>
    /// Runs <c>p4 status</c> with native progress callbacks and updates the provided accumulator.
    /// </summary>
    public static async Task<IReadOnlyList<ReconcilePreviewRecord>> StatusPreviewWithAccumulatorAsync(
        this PerforceService svc,
        IReadOnlyList<string> localPaths,
        ReconcilePreviewProgressAccumulator accumulator,
        bool includeEdits = true,
        bool includeAdds = true,
        bool includeDeletes = true,
        bool useIgnoreFile = true,
        bool detectMoves = true,
        bool minimizeDigest = true,
        int parallelism = 0,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(StatusPreviewWithAccumulatorAsync));

        if (localPaths == null || localPaths.Count == 0)
        {
            accumulator.MarkCompleted();
            return [];
        }

        accumulator.Update(
            ReconcilePreviewPhase.Scanning,
            itemsTotal: 0,
            itemsCompleted: 0,
            description: "Reconciling workspace...");

        string[] args = BuildReconcileArguments(
            previewOnly: true,
            localPaths,
            includeEdits,
            includeAdds,
            includeDeletes,
            useIgnoreFile,
            detectMoves,
            minimizeDigest,
            changeId: null,
            parallelism);

        string? output;
        if (!string.IsNullOrEmpty(svc.Port)
            && !string.IsNullOrEmpty(svc.User)
            && !string.IsNullOrEmpty(svc.Client))
        {
            var progressState = new ReconcilePreviewProgressState();
            object progressStateGate = new();
            Action<PerforceProgressUpdate> directCallback = update =>
            {
                lock (progressStateGate)
                {
                    UpdateReconcileAccumulatorFromNative(update, progressState, accumulator);
                }
            };

            output = await svc
                .RunNativeWithProgressCallbackAsync("status", args, directCallback, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            output = await svc.RunAsync("status", args).ConfigureAwait(false);
        }

        accumulator.MarkCompleted();
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        return ParseStatusPreviewOutput(output, svc.SerializerOptions, svc.Logger);
    }

    /// <summary>
    /// Applies reconcile to the provided workspace paths using the requested action categories.
    /// </summary>
    public static Task<string?> ReconcileAsync(
        this PerforceService svc,
        IReadOnlyList<string> localPaths,
        bool includeEdits,
        bool includeAdds,
        bool includeDeletes,
        bool useIgnoreFile = true,
        bool detectMoves = true,
        bool minimizeDigest = true,
        string? changeId = null,
        int parallelism = 0,
        CancellationToken cancellationToken = default)
    {
        string[] args = BuildReconcileArguments(
            previewOnly: false,
            localPaths,
            includeEdits,
            includeAdds,
            includeDeletes,
            useIgnoreFile,
            detectMoves,
            minimizeDigest,
            changeId,
            parallelism);

        return svc.RunRawAsync("reconcile", args);
    }

    /// <summary>
    /// Applies reconcile while updating the provided accumulator from native progress callbacks when available.
    /// </summary>
    public static async Task<string?> ReconcileWithAccumulatorAsync(
        this PerforceService svc,
        IReadOnlyList<string> localPaths,
        ReconcilePreviewProgressAccumulator accumulator,
        bool includeEdits,
        bool includeAdds,
        bool includeDeletes,
        bool useIgnoreFile = true,
        bool detectMoves = true,
        bool minimizeDigest = true,
        string? changeId = null,
        int parallelism = 0,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(ReconcileWithAccumulatorAsync));

        if (localPaths == null || localPaths.Count == 0)
        {
            accumulator.MarkCompleted();
            return null;
        }

        accumulator.Update(
            ReconcilePreviewPhase.Reconciling,
            itemsTotal: 0,
            itemsCompleted: 0,
            description: "Applying reconcile changes...");

        string[] args = BuildReconcileArguments(
            previewOnly: false,
            localPaths,
            includeEdits,
            includeAdds,
            includeDeletes,
            useIgnoreFile,
            detectMoves,
            minimizeDigest,
            changeId,
            parallelism);

        string? output;
        if (!string.IsNullOrEmpty(svc.Port)
            && !string.IsNullOrEmpty(svc.User)
            && !string.IsNullOrEmpty(svc.Client))
        {
            var progressState = new ReconcilePreviewProgressState
            {
                Phase = ReconcilePreviewPhase.Reconciling
            };

            object progressStateGate = new();
            Action<PerforceProgressUpdate> directCallback = update =>
            {
                lock (progressStateGate)
                {
                    UpdateReconcileAccumulatorFromNative(update, progressState, accumulator);
                }
            };

            output = await svc
                .RunNativeWithProgressCallbackAsync("reconcile", args, directCallback, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            output = await svc.RunRawAsync("reconcile", args).ConfigureAwait(false);
        }

        accumulator.MarkCompleted();
        return output;
    }

    private static string[] BuildReconcileArguments(
        bool previewOnly,
        IReadOnlyList<string> localPaths,
        bool includeEdits,
        bool includeAdds,
        bool includeDeletes,
        bool useIgnoreFile,
        bool detectMoves,
        bool minimizeDigest,
        string? changeId,
        int parallelism)
    {
        var args = new List<string>();

        if (includeEdits)
        {
            args.Add("-e");
        }

        if (includeAdds)
        {
            args.Add("-a");
            args.Add("-f");
        }

        if (includeDeletes)
        {
            args.Add("-d");
        }

        if (!includeEdits && !includeAdds && !includeDeletes)
        {
            args.Add("-e");
            args.Add("-a");
            args.Add("-d");
            args.Add("-f");
        }

        if (!previewOnly && !string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        if (!useIgnoreFile)
        {
            args.Add("-I");
        }

        if (minimizeDigest)
        {
            args.Add("-m");
        }

        if (detectMoves && includeAdds && includeDeletes)
        {
            args.Add("-M");
        }

        if (parallelism > 0)
        {
            args.Add($"--parallel={parallelism}");
        }

        foreach (string localPath in localPaths.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            args.Add(NormalizeReconcilePathSpec(localPath));
        }

        return args.ToArray();
    }

    private static string NormalizeReconcilePathSpec(string path)
    {
        string trimmed = path.Trim();
        if (trimmed.Length == 0)
        {
            return trimmed;
        }

        if (trimmed.EndsWith("/...", StringComparison.Ordinal)
            || trimmed.EndsWith("\\...", StringComparison.Ordinal))
        {
            return trimmed;
        }

        if (trimmed.StartsWith("//", StringComparison.Ordinal)
            || trimmed.Contains('*')
            || trimmed.Contains('@')
            || trimmed.Contains('#'))
        {
            return trimmed;
        }

        return Directory.Exists(trimmed)
            ? Path.Combine(trimmed, "...")
            : trimmed;
    }

    internal static IReadOnlyList<ReconcilePreviewRecord> ParseStatusPreviewOutput(
        string output,
        JsonSerializerOptions serializerOptions,
        Serilog.ILogger logger)
    {
        var results = new List<ReconcilePreviewRecord>();
        if (string.IsNullOrWhiteSpace(output))
        {
            return results;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                ReconcilePreviewRecord? record = JsonSerializer.Deserialize<ReconcilePreviewRecord>(line, serializerOptions);
                if (record == null || string.IsNullOrWhiteSpace(record.LocalPath))
                {
                    continue;
                }

                results.Add(record);
            }
            catch (Exception ex)
            {
                logger.Warning(ex, "Skipping non-record reconcile preview line: {PreviewLine}", line);
            }
        }

        return results;
    }

    internal static ReconcilePreviewProgress MapNativeReconcileProgress(
        PerforceProgressUpdate update,
        ReconcilePreviewProgressState state)
    {
        ApplyNativeReconcileUpdate(update, state);
        return new ReconcilePreviewProgress
        {
            Phase = state.Phase,
            ItemsTotal = state.ItemsTotal,
            ItemsCompleted = state.ItemsCompleted,
            Description = state.Description
        };
    }

    private static void UpdateReconcileAccumulatorFromNative(
        PerforceProgressUpdate update,
        ReconcilePreviewProgressState state,
        ReconcilePreviewProgressAccumulator accumulator)
    {
        ReconcilePreviewProgress progress = MapNativeReconcileProgress(update, state);
        accumulator.Update(
            progress.Phase,
            progress.ItemsTotal,
            progress.ItemsCompleted,
            progress.Description);
    }

    internal static void ApplyNativeReconcileUpdate(
        PerforceProgressUpdate update,
        ReconcilePreviewProgressState state)
    {
        if (!string.IsNullOrWhiteSpace(update.Description))
        {
            state.Description = update.Description.Trim();
            state.Phase = DetermineReconcilePhase(update.Description, update.Type, state.Phase);
        }

        long totalValue = update.Total;
        long currentValue = update.Done && update.Total > 0 ? update.Total : update.Current;

        if (update.Units is NativeProgressConstants.UnitsFiles or NativeProgressConstants.UnitsItems or NativeProgressConstants.UnitsDirs)
        {
            if (totalValue > 0)
            {
                state.ItemsTotal = Math.Max(state.ItemsTotal, (int)Math.Min(totalValue, int.MaxValue));
            }

            if (currentValue > 0)
            {
                state.ItemsCompleted = Math.Max(state.ItemsCompleted, (int)Math.Min(currentValue, int.MaxValue));
            }
        }

        if (update.Done)
        {
            if (state.ItemsTotal > 0)
            {
                state.ItemsCompleted = Math.Max(state.ItemsCompleted, state.ItemsTotal);
            }

            if (update.Fail == 0)
            {
                state.Phase = ReconcilePreviewPhase.Completed;
            }
        }
    }

    internal static ReconcilePreviewPhase DetermineReconcilePhase(
        string? description,
        int progressType,
        ReconcilePreviewPhase currentPhase)
    {
        if (!string.IsNullOrWhiteSpace(description))
        {
            if (description.Contains("match", StringComparison.OrdinalIgnoreCase)
                || description.Contains("move", StringComparison.OrdinalIgnoreCase))
            {
                return ReconcilePreviewPhase.Matching;
            }

            if (description.Contains("scan", StringComparison.OrdinalIgnoreCase))
            {
                return ReconcilePreviewPhase.Scanning;
            }

            if (description.Contains("reconcil", StringComparison.OrdinalIgnoreCase)
                || description.Contains("add", StringComparison.OrdinalIgnoreCase)
                || description.Contains("edit", StringComparison.OrdinalIgnoreCase)
                || description.Contains("delete", StringComparison.OrdinalIgnoreCase)
                || description.Contains("change", StringComparison.OrdinalIgnoreCase))
            {
                return ReconcilePreviewPhase.Reconciling;
            }
        }

        return progressType switch
        {
            NativeProgressConstants.TypeDirs => ReconcilePreviewPhase.Scanning,
            NativeProgressConstants.TypeFiles or NativeProgressConstants.TypeItems => currentPhase == ReconcilePreviewPhase.Matching
                ? ReconcilePreviewPhase.Matching
                : ReconcilePreviewPhase.Reconciling,
            _ => currentPhase
        };
    }
}
