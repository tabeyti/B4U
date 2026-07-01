namespace B4U.Diagnostics.Core.Models;

/// <summary>
/// Represents one parsed B4U log event or continuation line.
/// </summary>
public sealed record DiagnosticLogEntry(
    long Sequence,
    DateTimeOffset? Timestamp,
    DiagnosticLogLevel Level,
    string SourceContext,
    string Message,
    string RawText,
    string FilePath,
    bool IsContinuation)
{
    /// <summary>
    /// Gets a compact local timestamp for UI display.
    /// </summary>
    public string TimeText => Timestamp?.LocalDateTime.ToString("HH:mm:ss.fff") ?? string.Empty;

    /// <summary>
    /// Gets a compact level name for UI display.
    /// </summary>
    public string LevelText => Level == DiagnosticLogLevel.Unknown ? string.Empty : Level.ToString();
}
