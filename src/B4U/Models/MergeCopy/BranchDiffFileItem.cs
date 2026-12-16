namespace B4U.Models.MergeCopy;

/// <summary>
/// Represents a single file entry in a branch diff comparison (p4 diff2 -b).
/// Each item corresponds to one ==== line in the diff2 output.
/// </summary>
public sealed class BranchDiffFileItem
{
    /// <summary>
    /// Left-side depot file path (source side of the branch mapping).
    /// Empty when the file only exists on the right side.
    /// </summary>
    public string LeftFile { get; init; } = string.Empty;

    /// <summary>
    /// Right-side depot file path (target side of the branch mapping).
    /// Empty when the file only exists on the left side.
    /// </summary>
    public string RightFile { get; init; } = string.Empty;

    /// <summary>
    /// The diff status of this file pair.
    /// </summary>
    public BranchDiffStatus Status { get; init; }

    /// <summary>
    /// Short display name (filename without depot prefix).
    /// </summary>
    public string DisplayName => GetDisplayName();

    /// <summary>
    /// The depot path to use as the primary display identifier.
    /// Prefers the left file, falls back to right.
    /// </summary>
    public string PrimaryDepotPath => !string.IsNullOrEmpty(LeftFile) ? LeftFile : RightFile;

    private string GetDisplayName()
    {
        string path = PrimaryDepotPath;
        if (string.IsNullOrEmpty(path)) return string.Empty;

        string normalized = path.Replace('\\', '/');
        int lastSlash = normalized.LastIndexOf('/');
        return lastSlash >= 0 && lastSlash < normalized.Length - 1
            ? normalized[(lastSlash + 1)..]
            : normalized;
    }
}

/// <summary>
/// The diff status of a file in a branch diff comparison.
/// </summary>
public enum BranchDiffStatus
{
    /// <summary>Content differs between left and right sides.</summary>
    Content,

    /// <summary>Files are identical on both sides.</summary>
    Identical,

    /// <summary>File only exists on the left (source) side.</summary>
    LeftOnly,

    /// <summary>File only exists on the right (target) side.</summary>
    RightOnly,

    /// <summary>File types differ but content may be the same.</summary>
    Types
}
