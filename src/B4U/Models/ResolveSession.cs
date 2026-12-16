using System.Collections.Generic;

namespace B4U.Models;

/// <summary>
/// Represents the loaded state of a resolve workspace.
/// </summary>
public sealed record ResolveSession
{
    public IReadOnlyList<ResolveItem> Items { get; init; } = [];
    public IReadOnlyList<string> RequestedDepotFiles { get; init; } = [];
    public IReadOnlyList<string> SkippedDepotFiles { get; init; } = [];
    public string SummaryPreviewText { get; init; } = string.Empty;
    public string PreviewText { get; init; } = string.Empty;
    public string SourceLabel { get; init; } = string.Empty;
}
