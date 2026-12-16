using System.Collections.Generic;

namespace B4U.Models;

/// <summary>
/// Captures the result of applying a resolve action to one or more files.
/// </summary>
public sealed record ResolveApplyResult
{
    public CommandResult CommandResult { get; init; } = new();
    public IReadOnlyList<string> ResolvedDepotFiles { get; init; } = [];
    public IReadOnlyList<string> RemainingDepotFiles { get; init; } = [];
    public string RawOutput { get; init; } = string.Empty;
}
