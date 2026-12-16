namespace B4U.Models.CodeReview;

/// <summary>
/// A single version entry within a review (version number, changelist, pending flag).
/// </summary>
public sealed class CodeReviewVersion
{
    public int VersionNumber { get; init; }
    public int Change { get; init; }
    public int? ArchiveChange { get; init; }
    public string Stream { get; init; } = string.Empty;
    public string AddChangeMode { get; init; } = string.Empty;
    public bool Pending { get; init; }
}
