namespace B4U.Models.CodeReview;

/// <summary>
/// Selected from/to version for diff rendering.
/// </summary>
public sealed class CodeReviewVersionPair
{
    /// <summary>
    /// The "from" version number (0 = base).
    /// </summary>
    public int FromVersion { get; init; }

    /// <summary>
    /// The "to" version number.
    /// </summary>
    public int ToVersion { get; init; }

    /// <summary>
    /// The Perforce changelist number for the "from" side (null if base).
    /// </summary>
    public int? FromChange { get; init; }

    /// <summary>
    /// The Perforce changelist number for the "to" side.
    /// </summary>
    public int ToChange { get; init; }

    /// <summary>
    /// Whether the "from" change is pending/shelved.
    /// </summary>
    public bool FromPending { get; init; }

    /// <summary>
    /// Whether the "to" change is pending/shelved.
    /// </summary>
    public bool ToPending { get; init; }

    /// <summary>
    /// Display label, e.g., "v1 → v3" or "Base → v2".
    /// </summary>
    public string DisplayLabel =>
        FromVersion == 0
            ? $"Base → v{ToVersion}"
            : $"v{FromVersion} → v{ToVersion}";
}
