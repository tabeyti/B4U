using System;
using System.Collections.Generic;

namespace B4U.Models;

/// <summary>
/// Represents one row in the grouped command log tree.
/// </summary>
public sealed record CommandLogGroupRow
{
    public CommandLogGroupEntry? Group { get; init; }
    public CommandLogEntry? Command { get; init; }
    public IReadOnlyList<CommandLogGroupRow> Children { get; init; } = [];

    public bool IsGroup => Group is not null;
    public bool HasChildren => Children.Count > 0;
    public bool IsExpanded { get; init; } = true;
    public bool IsCancellable => Command is { IsCancellable: true };
    public DateTime StartedAtUtc => Command?.StartedAtUtc ?? Group?.StartedAtUtc ?? DateTime.UtcNow;
    public string TimeText => StartedAtUtc.ToLocalTime().ToString("HH:mm:ss.fff");
    public string Status => Command?.Status ?? Group?.Status ?? string.Empty;
    public string DurationSortText => CurrentElapsedMs.ToString("D12");
    public string ConnectionKey => Command?.ConnectionKey ?? Group?.ConnectionKey ?? string.Empty;
    public string CommandText => Command?.CommandText ?? Group?.Name ?? string.Empty;
    public string CountText => Group?.CommandCountText ?? string.Empty;
    public string DetailText => Command?.DetailText ?? Group?.DetailText ?? string.Empty;
    public bool IsRunning => Command?.IsRunning ?? Group?.IsRunning ?? false;

    public long CurrentElapsedMs => Command?.CurrentElapsedMs ?? Group?.CurrentElapsedMs ?? 0;
    public long DurationMs => Command?.DurationMs ?? Group?.DurationMs ?? 0;
}
