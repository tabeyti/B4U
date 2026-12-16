using System.Collections.Generic;
using System.Text.Json;

namespace B4U.Perforce.Models;

/// <summary>
/// Structured native command result containing payload records and warning messages.
/// </summary>
public sealed record PerforceCommandResult
{
    public bool Success { get; init; } = true;
    public bool WasCancelled { get; init; }
    public int? ExitCode { get; init; }
    public string? Output { get; init; }
    public string? ErrorOutput { get; init; }
    public IReadOnlyList<JsonElement> Records { get; init; } = [];
    public IReadOnlyList<string> WarningMessages { get; init; } = [];
}
