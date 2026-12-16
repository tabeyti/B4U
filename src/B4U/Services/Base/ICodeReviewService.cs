using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Models.CodeReview;

namespace B4U.Services.Base;

/// <summary>
/// High-level code review service that aggregates Swarm API data into
/// desktop-friendly domain models. Handles caching, threading, and
/// version-to-changelist mapping.
/// </summary>
public interface ICodeReviewService
{
    /// <summary>
    /// Lists review summaries for the discovery view using a preset filter.
    /// </summary>
    Task<IReadOnlyList<CodeReviewSummary>> ListReviewsAsync(CodeReviewListFilter filter);

    /// <summary>
    /// Lists review summaries with advanced query parameters (user, status, date filters).
    /// </summary>
    Task<IReadOnlyList<CodeReviewSummary>> ListReviewsAsync(CodeReviewListQuery query);

    /// <summary>
    /// Loads a complete review detail by ID (metadata, participants, threads, versions).
    /// </summary>
    Task<CodeReviewDetail?> GetReviewDetailAsync(int reviewId);

    /// <summary>
    /// Gets the file list for a review version pair.
    /// </summary>
    Task<CodeReviewFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null);

    /// <summary>
    /// Sets the authenticated user's read marker for a review file.
    /// </summary>
    Task<bool> SetReviewFileReadAsync(int reviewId, CodeReviewFileChange file, bool isRead, int version);

    /// <summary>
    /// Gets the activity feed for a review.
    /// </summary>
    Task<IReadOnlyList<CodeReviewActivity>> GetReviewActivityAsync(int reviewId);

    /// <summary>
    /// Builds a version pair descriptor from review versions.
    /// </summary>
    CodeReviewVersionPair? BuildVersionPair(IReadOnlyList<CodeReviewVersion> versions, int fromVersion, int toVersion);

    /// <summary>
    /// Builds a <see cref="DiffRequest"/> for a file within a review version pair.
    /// Returns null if the file is binary or the version pair is invalid.
    /// </summary>
    DiffRequest? BuildDiffRequest(CodeReviewVersionPair versionPair, CodeReviewFileChange file);

    /// <summary>
    /// Posts a review-level comment.
    /// </summary>
    Task<CodeReviewComment?> PostReviewCommentAsync(int reviewId, string body);

    /// <summary>
    /// Posts a file-level comment anchored to a depot path and optionally a line number + version.
    /// </summary>
    Task<CodeReviewComment?> PostFileCommentAsync(
        int reviewId,
        string body,
        string depotFile,
        int? rightLine = null,
        int? version = null,
        CodeReviewLineSide lineSide = CodeReviewLineSide.Right,
        string? content = null);

    /// <summary>
    /// Replies to an existing comment thread.
    /// </summary>
    Task<CodeReviewComment?> ReplyToCommentAsync(int reviewId, int parentCommentId, string body);

    /// <summary>
    /// Edits the body of an existing comment (own comments only).
    /// </summary>
    Task<bool> EditCommentAsync(int commentId, string body);

    /// <summary>
    /// Deletes a comment (own comments only).
    /// </summary>
    Task<bool> DeleteCommentAsync(int commentId);

    /// <summary>
    /// Toggles the task state of a comment (open → addressed → verified).
    /// </summary>
    Task<bool> UpdateTaskStateAsync(int commentId, CommentTaskState newState);

    /// <summary>
    /// Adds a reaction to a comment (current user).
    /// </summary>
    /// <param name="commentId">The comment to react to.</param>
    /// <param name="emoji">The Swarm emoji reaction key (e.g. "1f44d", "1fae1").</param>
    Task<bool> AddReactionAsync(int commentId, string emoji);

    /// <summary>
    /// Removes a reaction from a comment (current user).
    /// </summary>
    /// <param name="commentId">The comment to remove the reaction from.</param>
    /// <param name="emoji">The Swarm emoji reaction key (e.g. "1f44d", "1fae1").</param>
    Task<bool> RemoveReactionAsync(int commentId, string emoji);

    /// <summary>
    /// Gets the current Perforce user name for ownership checks.
    /// </summary>
    string? CurrentUser { get; }

    // ──────────────────────────────────────────────────────────────
    // Review state actions (Milestone 6)
    // ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Approves a review. Requires <see cref="CodeReviewTransitions.CanApprove"/>.
    /// </summary>
    Task<bool> ApproveReviewAsync(int reviewId, string? comment = null);

    /// <summary>
    /// Rejects a review. Requires <see cref="CodeReviewTransitions.CanReject"/>.
    /// </summary>
    Task<bool> RejectReviewAsync(int reviewId);

    /// <summary>
    /// Requests revisions on a review with an optional comment.
    /// Requires <see cref="CodeReviewTransitions.CanNeedsRevision"/>.
    /// </summary>
    Task<bool> RequestRevisionsAsync(int reviewId, string? comment = null);

    /// <summary>
    /// Archives a review. Requires <see cref="CodeReviewTransitions.CanArchive"/>.
    /// </summary>
    Task<bool> ArchiveReviewAsync(int reviewId);

    /// <summary>
    /// Votes on a review. Pass "up" for upvote, "down" for downvote, or "clear" to remove vote.
    /// </summary>
    Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null);

    // ──────────────────────────────────────────────────────────────
    // Participation actions
    // ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Joins a review as a participant.
    /// </summary>
    Task<bool> JoinReviewAsync(int reviewId);

    /// <summary>
    /// Leaves a review.
    /// </summary>
    Task<bool> LeaveReviewAsync(int reviewId);

    /// <summary>
    /// Adds participants (reviewers) to a review.
    /// </summary>
    Task<bool> AddReviewersAsync(int reviewId, List<string> users, bool required = false);

    /// <summary>
    /// Removes participants from a review.
    /// </summary>
    Task<bool> RemoveReviewersAsync(int reviewId, List<string> users);

    // ──────────────────────────────────────────────────────────────
    // Review mutation
    // ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Updates a review's description.
    /// </summary>
    Task<bool> UpdateDescriptionAsync(int reviewId, string description);

    /// <summary>
    /// Appends a changelist to a review.
    /// </summary>
    Task<bool> AppendChangeAsync(int reviewId, string changeId);

    /// <summary>
    /// Replaces the review's change with a new changelist.
    /// </summary>
    Task<bool> ReplaceChangeAsync(int reviewId, string changeId);
}

/// <summary>
/// Filter for review listing queries.
/// </summary>
public enum CodeReviewListFilter
{
    MyReviews,
    NeedsMyReview,
    Recent
}

/// <summary>
/// Advanced query parameters for review listing with user, date, and status filters.
/// </summary>
public sealed class CodeReviewListQuery
{
    /// <summary>
    /// Quick-filter preset. When set, overrides individual filters with preset values.
    /// </summary>
    public CodeReviewListFilter? Preset { get; init; }

    /// <summary>
    /// Filter by author username (exact match via keywords+keywordsFields=author).
    /// </summary>
    public string? Author { get; init; }

    /// <summary>
    /// Filter by participant username (via keywords+keywordsFields=participants).
    /// </summary>
    public string? Participant { get; init; }

    /// <summary>
    /// Filter by review state(s). Empty means no state filter (all states).
    /// </summary>
    public IReadOnlyList<string>? States { get; init; }

    /// <summary>
    /// Maximum number of results.
    /// </summary>
    public int Max { get; init; } = 50;
}

/// <summary>
/// Result of a review files query with file list and metadata.
/// </summary>
public sealed class CodeReviewFilesResult
{
    public IReadOnlyList<CodeReviewFileChange> Files { get; init; } = [];
    public bool Limited { get; init; }
}
