using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace B4U.Models.CodeReview;

/// <summary>
/// Review context attached to a diff document when it is showing a file from a code review.
/// Provides the comment threads for the file and a callback to post new line-anchored comments.
/// </summary>
public sealed class DiffReviewContext
{
    /// <summary>
    /// The Swarm review ID.
    /// </summary>
    public int ReviewId { get; init; }

    /// <summary>
    /// Depot path of the file being diffed.
    /// </summary>
    public string DepotFile { get; init; } = string.Empty;

    /// <summary>
    /// Swarm version number for anchoring comments.
    /// </summary>
    public int? Version { get; init; }

    /// <summary>
    /// Comment threads anchored to this file.
    /// </summary>
    public IReadOnlyList<CodeReviewThread> FileThreads { get; init; } = [];

    /// <summary>
    /// Callback to post a new line-anchored comment. Parameters: (body, side-aware anchor).
    /// Returns the created comment or null on failure.
    /// </summary>
    public Func<string, CodeReviewLineAnchor?, Task<CodeReviewComment?>>? PostCommentAsync { get; init; }

    /// <summary>
    /// Callback invoked after a comment mutation to refresh threads.
    /// </summary>
    public Func<Task>? RefreshAsync { get; init; }

    /// <summary>
    /// Callback to scroll the diff to a specific side-aware line and expand the comment overlay.
    /// </summary>
    public Func<CodeReviewLineAnchor, Task>? NavigateToCommentLineAsync { get; init; }
}
