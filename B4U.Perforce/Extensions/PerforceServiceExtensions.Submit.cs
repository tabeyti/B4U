using System.Text.Json;
using System.Text.RegularExpressions;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

public static partial class PerforceServiceExtensions
{
    private const int SubmitProgressTypeSendFile = 1;
    private const int SubmitProgressTypeFiles = 3;
    private const int SubmitProgressTypeComputation = 4;

    private const int SubmitProgressUnitsPercent = 1;
    private const int SubmitProgressUnitsFiles = 2;
    private const int SubmitProgressUnitsKBytes = 3;
    private const int SubmitProgressUnitsMBytes = 4;
    private const int SubmitProgressUnitsItems = 6;

    internal sealed class SubmitProgressState
    {
        public SubmitPhase Phase { get; set; } = SubmitPhase.Preparing;
        public int FilesTotal { get; set; }
        public int FilesCompleted { get; set; }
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
        public bool HasWholeOperationCounts { get; set; }
    }

    /// <summary>
    /// Submits a numbered pending changelist with native progress callbacks.
    /// </summary>
    public static async Task<SubmitResult> SubmitWithAccumulatorAsync(
        this PerforceService svc,
        string changeId,
        SubmitProgressAccumulator accumulator,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(SubmitWithAccumulatorAsync));

        if (string.IsNullOrWhiteSpace(changeId))
        {
            accumulator.MarkCompleted();
            return new SubmitResult
            {
                Success = false,
                Message = "No changelist provided."
            };
        }

        accumulator.Update(
            SubmitPhase.Preparing,
            filesTotal: 0,
            filesCompleted: 0,
            bytesTotal: 0,
            bytesTransferred: 0,
            currentFileBytesTransferred: 0,
            currentFileBytesTotal: 0,
            currentFile: null,
            currentAction: $"Preparing changelist {changeId} for submit...");

        string[] args = ["-c", changeId];
        var state = new SubmitProgressState();

        Action<PerforceProgressUpdate> directCallback = update =>
        {
            UpdateSubmitAccumulatorFromNative(update, state, accumulator);
        };

        string? output = !string.IsNullOrEmpty(svc.Port)
            && !string.IsNullOrEmpty(svc.User)
            && !string.IsNullOrEmpty(svc.Client)
                ? await svc.RunNativeWithProgressCallbackAsync("submit", args, directCallback, cancellationToken).ConfigureAwait(false)
                : await svc.RunRawAsync("submit", args).ConfigureAwait(false);

        accumulator.MarkCompleted();
        return ParseSubmitResult(output, changeId);
    }

    internal static SubmitProgress MapNativeSubmitProgress(PerforceProgressUpdate update, SubmitProgressState state)
    {
        ApplyNativeSubmitUpdate(update, state);
        return BuildSubmitProgress(state);
    }

    internal static SubmitResult ParseSubmitResult(string? output, string requestedChangeId)
    {
        string rawOutput = output ?? string.Empty;
        string submittedChangeId = requestedChangeId;
        string message = string.Empty;

        foreach (string line in rawOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string parsed = ExtractSubmitMessage(line);
            if (string.IsNullOrWhiteSpace(parsed))
            {
                continue;
            }

            if (message.Length == 0)
            {
                message = parsed.Trim();
            }

            Match match = Regex.Match(parsed, @"\bChange\s+(\d+)\s+submitted\b", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                submittedChangeId = match.Groups[1].Value;
            }
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            message = $"Submitted changelist {submittedChangeId}.";
        }

        return new SubmitResult
        {
            Success = true,
            SubmittedChangeId = submittedChangeId,
            Message = message,
            RawOutput = rawOutput
        };
    }

    private static void UpdateSubmitAccumulatorFromNative(
        PerforceProgressUpdate update,
        SubmitProgressState state,
        SubmitProgressAccumulator accumulator)
    {
        ApplyNativeSubmitUpdate(update, state);
        SubmitProgress progress = BuildSubmitProgress(state);
        accumulator.Update(
            progress.Phase,
            progress.FilesTotal,
            progress.FilesCompleted,
            progress.BytesTotal,
            progress.BytesTransferred,
            progress.CurrentFileBytesTransferred,
            progress.CurrentFileBytesTotal,
            progress.CurrentFile,
            progress.CurrentAction);
    }

    private static SubmitProgress BuildSubmitProgress(SubmitProgressState state)
    {
        return new SubmitProgress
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

    private static void ApplyNativeSubmitUpdate(PerforceProgressUpdate update, SubmitProgressState state)
    {
        SubmitPhase nextPhase = DetermineSubmitPhase(update);
        if (nextPhase != state.Phase)
        {
            state.Phase = nextPhase;
            state.CurrentFile = null;
            state.CurrentAction = null;
        }

        if (!string.IsNullOrWhiteSpace(update.Description))
        {
            state.CurrentAction = update.Description.Trim();
            state.CurrentFile = LooksLikeSubmitPath(update.Description) ? update.Description.Trim() : null;
        }

        long totalValue = update.Total;
        long currentValue = update.Done && update.Total > 0 ? update.Total : update.Current;

        if (update.Units is SubmitProgressUnitsFiles or SubmitProgressUnitsItems)
        {
            state.HasWholeOperationCounts = true;
            if (totalValue > 0)
            {
                state.FilesTotal = Math.Max(state.FilesTotal, (int)Math.Min(totalValue, int.MaxValue));
            }

            if (currentValue > 0)
            {
                state.FilesCompleted = Math.Max(state.FilesCompleted, (int)Math.Min(currentValue, int.MaxValue));
            }
        }
        else if (update.Units is SubmitProgressUnitsKBytes or SubmitProgressUnitsMBytes)
        {
            long multiplier = update.Units == SubmitProgressUnitsMBytes ? 1024L * 1024L : 1024L;
            if (update.Type == SubmitProgressTypeSendFile)
            {
                UpdateSubmitTransferProgress(update, state, totalValue, currentValue, multiplier);
            }
            else
            {
                if (totalValue > 0)
                {
                    state.BytesTotal = Math.Max(state.BytesTotal, totalValue * multiplier);
                }

                if (currentValue > 0)
                {
                    state.BytesTransferred = Math.Max(state.BytesTransferred, currentValue * multiplier);
                }
            }
        }

        if (update.Units == SubmitProgressUnitsPercent && currentValue > 0)
        {
            state.FilesTotal = Math.Max(state.FilesTotal, 100);
            state.FilesCompleted = Math.Max(state.FilesCompleted, (int)Math.Min(currentValue, 100));
        }

        if (update.Type == SubmitProgressTypeSendFile && update.FileSize > 0)
        {
            state.CurrentFileBytesTotal = Math.Max(state.CurrentFileBytesTotal, update.FileSize);
            state.BytesTotal = Math.Max(state.BytesTotal, state.CompletedTransferBytes + state.CurrentFileBytesTotal);
        }

        if (update.Type == SubmitProgressTypeSendFile && update.Done)
        {
            CompleteSubmitTransferFileIfNeeded(state);
        }

        long totalTransferred = state.CompletedTransferBytes + state.CurrentFileBytesTransferred;
        if (state.BytesTotal > 0)
        {
            totalTransferred = Math.Min(totalTransferred, state.BytesTotal);
        }

        state.BytesTransferred = Math.Max(state.BytesTransferred, totalTransferred);

        if (update.Done && update.Fail == 0 && update.Type == SubmitProgressTypeComputation)
        {
            state.Phase = SubmitPhase.Completed;
        }
    }

    private static SubmitPhase DetermineSubmitPhase(PerforceProgressUpdate update)
    {
        return update.Type switch
        {
            SubmitProgressTypeSendFile or SubmitProgressTypeFiles => SubmitPhase.Transferring,
            SubmitProgressTypeComputation => SubmitPhase.Committing,
            _ when update.Units == SubmitProgressUnitsPercent => SubmitPhase.Committing,
            _ => SubmitPhase.Preparing
        };
    }

    private static void UpdateSubmitTransferProgress(
        PerforceProgressUpdate update,
        SubmitProgressState state,
        long totalValue,
        long currentValue,
        long multiplier)
    {
        string transferKey = BuildSubmitTransferKey(update, state);
        bool isNewTransfer = !string.Equals(state.ActiveTransferKey, transferKey, StringComparison.Ordinal)
            || (currentValue > 0 && currentValue * multiplier < state.CurrentFileBytesTransferred);

        if (isNewTransfer)
        {
            state.ActiveTransferKey = transferKey;
            state.ActiveTransferDoneCounted = false;
            state.CurrentFileBytesTransferred = 0;
            state.CurrentFileBytesTotal = 0;
        }

        long fileTotalBytes = totalValue > 0 ? totalValue * multiplier : 0;
        if (update.FileSize > 0)
        {
            fileTotalBytes = Math.Max(fileTotalBytes, update.FileSize);
        }

        if (fileTotalBytes > 0)
        {
            state.CurrentFileBytesTotal = Math.Max(state.CurrentFileBytesTotal, fileTotalBytes);
            state.BytesTotal = Math.Max(state.BytesTotal, state.CompletedTransferBytes + state.CurrentFileBytesTotal);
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
    }

    private static void CompleteSubmitTransferFileIfNeeded(SubmitProgressState state)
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

        if (!state.HasWholeOperationCounts)
        {
            state.TransferFilesCompleted++;
            state.FilesCompleted = Math.Max(state.FilesCompleted, state.TransferFilesCompleted);
            state.FilesTotal = Math.Max(state.FilesTotal, state.FilesCompleted);
        }

        state.ActiveTransferDoneCounted = true;
        state.CurrentFileBytesTransferred = 0;
        state.CurrentFileBytesTotal = 0;
    }

    private static string BuildSubmitTransferKey(PerforceProgressUpdate update, SubmitProgressState state)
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

        return $"submit:{update.Type}:{update.Total}";
    }

    private static bool LooksLikeSubmitPath(string value) =>
        value.Contains("//", StringComparison.Ordinal)
        || value.Contains('\\', StringComparison.Ordinal)
        || value.Contains('/', StringComparison.Ordinal);

    private static string ExtractSubmitMessage(string line)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            return root.ValueKind switch
            {
                JsonValueKind.String => root.GetString() ?? string.Empty,
                JsonValueKind.Object when root.TryGetProperty("data", out JsonElement data) => data.GetString() ?? string.Empty,
                JsonValueKind.Object when root.TryGetProperty("message", out JsonElement message) => message.GetString() ?? string.Empty,
                JsonValueKind.Object when root.TryGetProperty("submittedChange", out JsonElement submittedChange) => $"Change {submittedChange.GetString()} submitted.",
                JsonValueKind.Object when root.TryGetProperty("change", out JsonElement change) => $"Change {change.GetString()} submitted.",
                _ => string.Empty
            };
        }
        catch (JsonException)
        {
            return line;
        }
    }
}
