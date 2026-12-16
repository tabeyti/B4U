using System;

namespace B4U.Models;

/// <summary>
/// Represents a single command log entry shown in the command log tool.
/// </summary>
public sealed record CommandLogEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTime StartedAtUtc { get; init; } = DateTime.UtcNow;
    public string Status { get; init; } = "Success";
    public long DurationMs { get; init; }
    public string ConnectionKey { get; init; } = string.Empty;
    public string CommandGroupId { get; init; } = string.Empty;
    public string CommandGroupName { get; init; } = string.Empty;
    public string CommandText { get; init; } = string.Empty;
    public bool HasDetail { get; init; }
    public string DetailText { get; init; } = string.Empty;

    /// <summary>
    /// Indicates whether this command can be cancelled (only true for Running commands).
    /// </summary>
    public bool IsCancellable { get; init; }

    /// <summary>
    /// Returns true if this command is currently running.
    /// </summary>
    public bool IsRunning => string.Equals(Status, "Running", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the current elapsed time in milliseconds. For running commands, this calculates
    /// the elapsed time since start. For completed commands, returns the stored DurationMs.
    /// </summary>
    public long CurrentElapsedMs => IsRunning
        ? (long)(DateTime.UtcNow - StartedAtUtc).TotalMilliseconds
        : DurationMs;
}
