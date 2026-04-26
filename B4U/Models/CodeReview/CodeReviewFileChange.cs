namespace B4U.Models.CodeReview;

/// <summary>
/// A file in the review (depot path, action, type, revision, comment count).
/// </summary>
public sealed class CodeReviewFileChange
{
    public string DepotPath { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string FileType { get; init; } = string.Empty;
    public int Revision { get; init; }
    public string Digest { get; init; } = string.Empty;
    public int CommentCount { get; set; }
    public bool IsBinary { get; init; }

    /// <summary>
    /// Path relative to the common prefix of all files in the review.
    /// Computed during mapping, not from the API.
    /// </summary>
    public string RelativePath { get; set; } = string.Empty;
}
