namespace B4U.Perforce.Records;

/// <summary>
/// Represents a best-effort parsed preview line from <c>p4 resolve -n/-o</c>.
/// </summary>
public sealed record ResolvePreviewRecord
{
    public string DepotFile { get; init; } = string.Empty;
    public string LocalPath { get; init; } = string.Empty;
    public string RawText { get; init; } = string.Empty;
    public string Operation { get; init; } = string.Empty;
    
    /// <summary>
    /// The base (common ancestor) revision for the resolve, parsed from -o output.
    /// Format: //depot/path/file.ext#rev
    /// </summary>
    public string BaseSpec { get; init; } = string.Empty;
    
    /// <summary>
    /// The base revision number extracted from BaseSpec.
    /// </summary>
    public int BaseRevision { get; init; }
    
    /// <summary>
    /// The "theirs" revision range end (e.g., #12 from "#10,#12").
    /// </summary>
    public int TheirsRevision { get; init; }
}
