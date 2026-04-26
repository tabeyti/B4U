using System;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Models.CodeReview;

/// <summary>
/// A single comment (body, author, timestamp, taskState, edited flag).
/// </summary>
public sealed class CodeReviewComment
{
    public int CommentId { get; init; }
    public string Body { get; init; } = string.Empty;
    public string Author { get; init; } = string.Empty;
    public DateTime CreatedUtc { get; init; }
    public DateTime UpdatedUtc { get; init; }
    public bool Edited { get; init; }
    public CommentTaskState TaskState { get; init; } = CommentTaskState.Comment;

    /// <summary>
    /// The parent comment ID if this is a reply, null otherwise.
    /// </summary>
    public int? ParentCommentId { get; init; }

    /// <summary>
    /// All reactions on this comment, keyed by emoji (e.g. "thumbsup" → ["alice", "bob"]).
    /// </summary>
    public IReadOnlyList<CommentReaction> Reactions { get; init; } = [];

    /// <summary>
    /// Total number of reactions across all emoji types.
    /// </summary>
    public int ReactionCount => Reactions.Sum(r => r.Users.Count);

    /// <summary>
    /// Whether the current user has reacted with any emoji.
    /// </summary>
    public bool HasCurrentUserReaction => Reactions.Any(r => r.HasCurrentUser);

    /// <summary>
    /// Whether the current user is the author of this comment.
    /// Set during mapping by comparing against the active user.
    /// </summary>
    public bool IsOwnComment { get; set; }
}

/// <summary>
/// Task state of a Swarm comment.
/// </summary>
public enum CommentTaskState
{
    Comment,
    Open,
    Addressed,
    Verified
}
