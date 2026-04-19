using System.Collections.Generic;
using System.Text.Json;

namespace B4U.Perforce.Models;

/// <summary>
/// Structured native command result containing payload records and warning messages.
/// </summary>
public sealed record PerforceCommandResult
{
    public IReadOnlyList<JsonElement> Records { get; init; } = [];
    public IReadOnlyList<string> WarningMessages { get; init; } = [];
}
