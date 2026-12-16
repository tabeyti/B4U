using B4U.Perforce.Native;

namespace B4U.Perforce;

internal static class NativeProgressConstants
{
    public const int TypeSendFile = 1;
    public const int TypeReceiveFile = 2;
    public const int TypeFiles = 3;
    public const int TypeComputation = 4;
    public const int TypeItems = 5;
    public const int TypeDirs = 6;
    public const int TypeDeleteFile = 7;

    public const int UnitsPercent = 1;
    public const int UnitsFiles = 2;
    public const int UnitsKBytes = 3;
    public const int UnitsMBytes = 4;
    public const int UnitsItems = 6;
    public const int UnitsDirs = 7;
}

internal interface INativeTransferProgressState
{
    string? ActiveTransferKey { get; set; }
    bool ActiveTransferDoneCounted { get; set; }
    long CompletedTransferBytes { get; set; }
    long CurrentFileBytesTotal { get; set; }
    long CurrentFileBytesTransferred { get; set; }
}

internal static class NativeTransferProgressMapper
{
    public static long GetBytesUnitMultiplier(int units) =>
        units == NativeProgressConstants.UnitsMBytes ? 1024L * 1024L : 1024L;

    public static long UpdateTransferProgress(
        PerforceProgressUpdate update,
        INativeTransferProgressState state,
        long totalValue,
        long currentValue,
        long multiplier,
        string? currentFile,
        string transferKeyPrefix,
        bool updateBytesTotal,
        long bytesTotal)
    {
        string transferKey = BuildTransferKey(update, currentFile, transferKeyPrefix);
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
            if (updateBytesTotal)
            {
                bytesTotal = Math.Max(bytesTotal, state.CompletedTransferBytes + state.CurrentFileBytesTotal);
            }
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

        return bytesTotal;
    }

    public static bool CompleteTransferFileIfNeeded(INativeTransferProgressState state)
    {
        if (state.ActiveTransferDoneCounted)
        {
            return false;
        }

        long completedFileBytes = state.CurrentFileBytesTotal > 0
            ? state.CurrentFileBytesTotal
            : state.CurrentFileBytesTransferred;

        if (completedFileBytes > 0)
        {
            state.CompletedTransferBytes += completedFileBytes;
        }

        state.ActiveTransferDoneCounted = true;
        state.CurrentFileBytesTransferred = 0;
        state.CurrentFileBytesTotal = 0;
        return true;
    }

    public static long UpdateOverallTransferredBytes(
        INativeTransferProgressState state,
        bool clampToTotal,
        long bytesTotal,
        long bytesTransferred)
    {
        long totalTransferred = state.CompletedTransferBytes + state.CurrentFileBytesTransferred;
        if (clampToTotal && bytesTotal > 0)
        {
            totalTransferred = Math.Min(totalTransferred, bytesTotal);
        }

        return Math.Max(bytesTransferred, totalTransferred);
    }

    private static string BuildTransferKey(
        PerforceProgressUpdate update,
        string? currentFile,
        string transferKeyPrefix)
    {
        if (!string.IsNullOrWhiteSpace(currentFile))
        {
            return currentFile;
        }

        if (!string.IsNullOrWhiteSpace(update.Description))
        {
            return update.Description.Trim();
        }

        if (update.FileSize > 0)
        {
            return $"filesize:{update.FileSize}";
        }

        return $"{transferKeyPrefix}:{update.Type}:{update.Total}";
    }
}
