namespace B4U.Models.Swarm;

/// <summary>
/// Request payload for posting a new comment on a review.
/// </summary>
public sealed class SwarmPostCommentRequest
{
    /// <summary>
    /// Comment body text.
    /// </summary>
    public string Body { get; init; } = string.Empty;

    /// <summary>
    /// File depot path for file-level or line-level comments (null for review-level).
    /// </summary>
    public string? File { get; init; }

    /// <summary>
    /// Left-side line number for line comments.
    /// </summary>
    public int? LeftLine { get; init; }

    /// <summary>
    /// Right-side line number for line comments.
    /// </summary>
    public int? RightLine { get; init; }

    /// <summary>
    /// Swarm version number for version-scoped comments.
    /// </summary>
    public int? Version { get; init; }

    /// <summary>
    /// Start line of the comment context range.
    /// For single-line comments, same as the line number.
    /// </summary>
    public int? StartLine { get; init; }

    /// <summary>
    /// End line of the comment context range.
    /// For single-line comments, same as StartLine.
    /// </summary>
    public int? EndLine { get; init; }

    /// <summary>
    /// Base64-encoded JSON array of surrounding line content for context anchoring.
    /// </summary>
    public string? Content { get; init; }

    /// <summary>
    /// Task state for the comment (null = regular comment, "open" = task).
    /// </summary>
    public string? TaskState { get; init; }

    /// <summary>
    /// Optional delayed/immediate notification mode query value.
    /// </summary>
    public string? Notify { get; init; }
}
