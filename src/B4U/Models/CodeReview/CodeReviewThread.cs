using System.Collections.Generic;

namespace B4U.Models.CodeReview;

/// <summary>
/// A comment thread with parent + replies, anchored to file/line or review-level.
/// </summary>
public sealed class CodeReviewThread
{
    public int ThreadId { get; init; }
    public CodeReviewComment RootComment { get; init; } = null!;
    public IReadOnlyList<CodeReviewComment> Replies { get; init; } = [];

    /// <summary>
    /// File path this thread is anchored to (null for review-level or description comments).
    /// </summary>
    public string? FilePath { get; init; }

    /// <summary>
    /// Left-side line number (null if not a line comment).
    /// </summary>
    public int? LeftLine { get; init; }

    /// <summary>
    /// Right-side line number (null if not a line comment).
    /// </summary>          
    public int? RightLine { get; init; }

    /// <summary>
    /// Best line number to show or navigate to for this thread.
    /// Swarm can return file comments with only leftLine populated.
    /// </summary>
    public int? DisplayLine => RightLine ?? LeftLine;

    /// <summary>
    /// Side-aware diff anchor for this thread, if it is line-anchored.
    /// </summary>
    public CodeReviewLineAnchor? LineAnchor => RightLine.HasValue
        ? new CodeReviewLineAnchor(CodeReviewLineSide.Right, RightLine.Value)
        : LeftLine.HasValue
            ? new CodeReviewLineAnchor(CodeReviewLineSide.Left, LeftLine.Value)
            : null;

    /// <summary>
    /// Swarm version the comment was made on.
    /// </summary>
    public int? Version { get; init; }

    /// <summary>
    /// Whether this thread is anchored to the review description context.
    /// </summary>
    public bool IsDescriptionComment { get; init; }

    /// <summary>
    /// Whether this is a review-level thread (no file/line anchor).
    /// </summary>
    public bool IsReviewLevel => FilePath == null && !IsDescriptionComment;

    /// <summary>
    /// Whether any comment in this thread is an unresolved task.
    /// </summary>
    public bool HasUnresolvedTask { get; init; }
}
