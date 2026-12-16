using System.Collections.Generic;

namespace B4U.Models;

/// <summary>
/// Represents a single unresolved file in the resolve workflow.
/// </summary>
public sealed record ResolveItem
{
    public string DepotFile { get; init; } = string.Empty;
    public string ClientFile { get; init; } = string.Empty;
    public string LocalPath { get; init; } = string.Empty;
    public string ChangeId { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string FileType { get; init; } = string.Empty;
    public string BaseSpec { get; init; } = string.Empty;
    public string TheirsSpec { get; init; } = string.Empty;
    public int BaseRevision { get; init; }
    public int HeadRevision { get; init; }
    public bool IsContentResolve { get; init; } = true;
    public string RawPreviewText { get; init; } = string.Empty;
    public string RawBaseText { get; init; } = string.Empty;

    /// <summary>
    /// Number of diff chunks that are only in "yours" (your local changes).
    /// </summary>
    public int DiffChunksYours { get; init; }

    /// <summary>
    /// Number of diff chunks that are only in "theirs" (incoming changes).
    /// </summary>
    public int DiffChunksTheirs { get; init; }

    /// <summary>
    /// Number of diff chunks that are in both (non-conflicting changes).
    /// </summary>
    public int DiffChunksBoth { get; init; }

    /// <summary>
    /// Number of conflicting diff chunks that require manual resolution.
    /// </summary>
    public int DiffChunksConflicting { get; init; }

    /// <summary>
    /// Whether this file has conflicts that require manual resolution.
    /// </summary>
    public bool HasConflicts => DiffChunksConflicting > 0;

    /// <summary>
    /// Total number of diff chunks.
    /// </summary>
    public int TotalDiffChunks => DiffChunksYours + DiffChunksTheirs + DiffChunksBoth + DiffChunksConflicting;

    /// <summary>
    /// Summary text for the diff chunks (e.g., "1 conflict, 2 yours, 3 theirs").
    /// </summary>
    public string DiffChunkSummary
    {
        get
        {
            if (TotalDiffChunks == 0)
                return string.Empty;

            var parts = new List<string>();
            if (DiffChunksConflicting > 0)
                parts.Add($"{DiffChunksConflicting} conflict{(DiffChunksConflicting != 1 ? "s" : "")}");
            if (DiffChunksYours > 0)
                parts.Add($"{DiffChunksYours} yours");
            if (DiffChunksTheirs > 0)
                parts.Add($"{DiffChunksTheirs} theirs");
            if (DiffChunksBoth > 0)
                parts.Add($"{DiffChunksBoth} both");

            return string.Join(", ", parts);
        }
    }
}
