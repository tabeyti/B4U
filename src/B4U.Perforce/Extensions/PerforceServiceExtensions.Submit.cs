using System.Text.Json;
using System.Text.RegularExpressions;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

public static partial class PerforceServiceExtensions
{
    internal sealed class SubmitProgressState : INativeTransferProgressState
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
        object progressStateGate = new();

        Action<PerforceProgressUpdate> directCallback = update =>
        {
            lock (progressStateGate)
            {
                UpdateSubmitAccumulatorFromNative(update, state, accumulator);
            }
        };

        string? output = !string.IsNullOrEmpty(svc.Port)
            && !string.IsNullOrEmpty(svc.User)
            && !string.IsNullOrEmpty(svc.Client)
                ? await svc.RunNativeWithProgressCallbackAsync("submit", args, directCallback, cancellationToken: cancellationToken).ConfigureAwait(false)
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

        if (update.Units is NativeProgressConstants.UnitsFiles or NativeProgressConstants.UnitsItems)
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
        else if (update.Units is NativeProgressConstants.UnitsKBytes or NativeProgressConstants.UnitsMBytes)
        {
            long multiplier = NativeTransferProgressMapper.GetBytesUnitMultiplier(update.Units);
            if (update.Type == NativeProgressConstants.TypeSendFile)
            {
                state.BytesTotal = NativeTransferProgressMapper.UpdateTransferProgress(
                    update,
                    state,
                    totalValue,
                    currentValue,
                    multiplier,
                    state.CurrentFile,
                    transferKeyPrefix: "submit",
                    updateBytesTotal: true,
                    state.BytesTotal);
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

        if (update.Units == NativeProgressConstants.UnitsPercent && currentValue > 0)
        {
            state.FilesTotal = Math.Max(state.FilesTotal, 100);
            state.FilesCompleted = Math.Max(state.FilesCompleted, (int)Math.Min(currentValue, 100));
        }

        if (update.Type == NativeProgressConstants.TypeSendFile && update.Done)
        {
            if (NativeTransferProgressMapper.CompleteTransferFileIfNeeded(state) && !state.HasWholeOperationCounts)
            {
                state.TransferFilesCompleted++;
                state.FilesCompleted = Math.Max(state.FilesCompleted, state.TransferFilesCompleted);
                state.FilesTotal = Math.Max(state.FilesTotal, state.FilesCompleted);
            }
        }

        state.BytesTransferred = NativeTransferProgressMapper.UpdateOverallTransferredBytes(
            state,
            clampToTotal: true,
            state.BytesTotal,
            state.BytesTransferred);

        if (update.Done && update.Fail == 0 && update.Type == NativeProgressConstants.TypeComputation)
        {
            state.Phase = SubmitPhase.Completed;
        }
    }

    private static SubmitPhase DetermineSubmitPhase(PerforceProgressUpdate update)
    {
        return update.Type switch
        {
            NativeProgressConstants.TypeSendFile or NativeProgressConstants.TypeFiles => SubmitPhase.Transferring,
            NativeProgressConstants.TypeComputation => SubmitPhase.Committing,
            _ when update.Units == NativeProgressConstants.UnitsPercent => SubmitPhase.Committing,
            _ => SubmitPhase.Preparing
        };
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
