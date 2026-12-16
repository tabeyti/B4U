namespace B4U.Models.CodeReview;

/// <summary>
/// Identifies which side of a diff a review comment is anchored to.
/// </summary>
public enum CodeReviewLineSide
{
    Left,
    Right
}

/// <summary>
/// A side-aware line anchor for comments in a unified diff.
/// </summary>
public readonly record struct CodeReviewLineAnchor(CodeReviewLineSide Side, int Line);
