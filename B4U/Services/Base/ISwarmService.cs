using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models.Swarm;

namespace B4U.Services.Base;

/// <summary>
/// Service for interacting with Helix Swarm API
/// </summary>
public interface ISwarmService
{
    /// <summary>
    /// Clears connection-scoped Swarm state so the next operation re-resolves configuration.
    /// </summary>
    Task ResetForConnectionChangeAsync();

    /// <summary>
    /// Refreshes Swarm connection settings for the current active Perforce connection.
    /// </summary>
    Task RefreshConfigurationAsync();

    /// <summary>
    /// Checks if Swarm is configured and available
    /// </summary>
    bool IsConfigured { get; }
    
    /// <summary>
    /// Gets the configured Swarm server URL
    /// </summary>
    string? ServerUrl { get; }
    
    /// <summary>
    /// Gets review status for a specific changelist
    /// </summary>
    Task<SwarmReviewStatus?> GetReviewStatusForChangeAsync(string changeId);
    
    /// <summary>
    /// Gets all reviews associated with a changelist
    /// </summary>
    Task<List<SwarmReview>> GetReviewsForChangeAsync(string changeId);
    
    /// <summary>
    /// Gets review status for multiple changelists (batch operation).
    /// Uses the current Perforce user as the author for optimized batching.
    /// </summary>
    Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesAsync(IEnumerable<string> changeIds);
    
    /// <summary>
    /// Gets review status for multiple changelists by querying reviews for a specific author.
    /// This is more efficient than per-change queries when viewing another user's changes.
    /// </summary>
    /// <param name="changeIds">The changelist IDs to get review statuses for</param>
    /// <param name="author">The author to query reviews for (typically the CL owner)</param>
    Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesForAuthorAsync(
        IEnumerable<string> changeIds,
        string? author);
    
    /// <summary>
    /// Creates a new review for a changelist
    /// </summary>
    Task<SwarmReview?> CreateReviewAsync(string changeId, string description, List<string>? reviewers = null);
    
    /// <summary>
    /// Updates an existing review with a new changelist
    /// </summary>
    Task<SwarmReview?> UpdateReviewAsync(int reviewId, string changeId, string? description = null);
    
    /// <summary>
    /// Adds reviewers to an existing review
    /// </summary>
    Task<bool> AddReviewersAsync(int reviewId, List<string> reviewers, bool required = false);
    
    /// <summary>
    /// Approves a review.
    /// </summary>
    Task<bool> ApproveReviewAsync(int reviewId, string? comment = null);
    
    /// <summary>
    /// Rejects a review
    /// </summary>
    Task<bool> RejectReviewAsync(int reviewId);
    
    /// <summary>
    /// Requests revisions for a review
    /// </summary>
    Task<bool> RequestRevisionsAsync(int reviewId, string comment);
    
    /// <summary>
    /// Archives a review
    /// </summary>
    Task<bool> ArchiveReviewAsync(int reviewId);

    /// <summary>
    /// Votes on a review. Pass "up" for upvote, "down" for downvote, or "clear" to remove vote.
    /// </summary>
    Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null);
    
    /// <summary>
    /// Opens Swarm review in browser
    /// </summary>
    void OpenReviewInBrowser(int reviewId);
    
    /// <summary>
    /// Opens Swarm changelist view in browser
    /// </summary>
    void OpenChangeInBrowser(string changeId);

    /// <summary>
    /// Opens a depot file or folder in the Swarm file browser.
    /// </summary>
    void OpenFileInBrowser(string depotPath);
    
    /// <summary>
    /// Gets Swarm projects available to the user
    /// </summary>
    Task<List<string>> GetProjectsAsync();
    
    /// <summary>
    /// Gets Swarm groups available to the user
    /// </summary>
    Task<List<string>> GetGroupsAsync();

    // ──────────────────────────────────────────────────────────────
    // Code Review Tool — raw Swarm API operations
    // ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Lists reviews with optional filters (author, participant, state, keywords, etc.).
    /// </summary>
    Task<SwarmReviewListResult> ListReviewsAsync(SwarmReviewListQuery query);

    /// <summary>
    /// Gets the full review detail by ID (including versions, participantsData, transitions).
    /// </summary>
    Task<SwarmApiReviewDetail?> GetReviewDetailAsync(int reviewId);

    /// <summary>
    /// Gets the file list for a review version pair.
    /// </summary>
    Task<SwarmFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null);

    /// <summary>
    /// Gets the file read state for a review.
    /// </summary>
    Task<List<string>> GetReviewFileReadByAsync(int reviewId);

    /// <summary>
    /// Gets detailed per-file read state for a review.
    /// </summary>
    Task<IReadOnlyList<SwarmFileReadState>> GetReviewFileReadStatesAsync(int reviewId);

    /// <summary>
    /// Marks a review file as read for the authenticated user.
    /// </summary>
    Task<bool> MarkReviewFileReadAsync(int reviewId, string depotFile, int version, string digest);

    /// <summary>
    /// Marks a review file as unread for the authenticated user.
    /// </summary>
    Task<bool> MarkReviewFileUnreadAsync(int reviewId, string depotFile, int version, string digest);

    /// <summary>
    /// Gets the activity feed for a review.
    /// </summary>
    Task<List<SwarmApiActivity>> GetReviewActivityAsync(int reviewId);

    /// <summary>
    /// Gets comments for a review.
    /// </summary>
    Task<List<SwarmApiComment>> GetReviewCommentsAsync(int reviewId);

    /// <summary>
    /// Posts a new comment on a review.
    /// </summary>
    Task<SwarmApiComment?> PostReviewCommentAsync(int reviewId, SwarmPostCommentRequest request);

    /// <summary>
    /// Replies to an existing comment on a review.
    /// </summary>
    Task<SwarmApiComment?> ReplyToCommentAsync(int reviewId, int parentCommentId, string body);

    /// <summary>
    /// Edits an existing comment.
    /// </summary>
    Task<bool> EditCommentAsync(int commentId, string? body, string? taskState = null);

    /// <summary>
    /// Deletes an existing comment.
    /// </summary>
    Task<bool> DeleteCommentAsync(int commentId);

    /// <summary>
    /// Adds a reaction to a comment. POST /api/v11/comments/{id}/addReaction
    /// </summary>
    /// <param name="commentId">The comment to react to.</param>
    /// <param name="emoji">The Swarm emoji reaction key (e.g. "1f44d").</param>
    /// <param name="username">The Perforce username adding the reaction.</param>
    Task<bool> AddCommentReactionAsync(int commentId, string emoji, string username);

    /// <summary>
    /// Removes a reaction from a comment. DELETE /api/v11/comments/{id}/removeReaction
    /// </summary>
    /// <param name="commentId">The comment to remove the reaction from.</param>
    /// <param name="emoji">The Swarm emoji reaction key (e.g. "1f44d").</param>
    /// <param name="username">The Perforce username removing the reaction.</param>
    Task<bool> RemoveCommentReactionAsync(int commentId, string emoji, string username);

    /// <summary>
    /// Gets allowed transitions for a review.
    /// </summary>
    Task<List<SwarmApiTransition>> GetReviewTransitionsAsync(int reviewId);

    /// <summary>
    /// Updates a review's description.
    /// </summary>
    Task<bool> UpdateReviewDescriptionAsync(int reviewId, string description);

    /// <summary>
    /// Updates participants on a review (add or remove, with required flag).
    /// </summary>
    Task<bool> UpdateReviewParticipantsAsync(int reviewId, List<string> addUsers, List<string>? removeUsers = null, bool required = false);

    /// <summary>
    /// Appends a changelist to a review.
    /// </summary>
    Task<bool> AppendChangeToReviewAsync(int reviewId, string changeId);

    /// <summary>
    /// Replaces the review's change with a new changelist.
    /// </summary>
    Task<bool> ReplaceReviewChangeAsync(int reviewId, string changeId);

    /// <summary>
    /// Joins a review as a participant.
    /// </summary>
    Task<bool> JoinReviewAsync(int reviewId);

    /// <summary>
    /// Leaves a review.
    /// </summary>
    Task<bool> LeaveReviewAsync(int reviewId);

    // ──────────────────────────────────────────────────────────────
    // User / Avatar operations
    // ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Gets user info (including avatar URL) from the Swarm users API.
    /// Uses api/v11/users/{username}?fields[]=avatar&amp;fields[]=User&amp;fields[]=FullName&amp;fields[]=Email.
    /// </summary>
    /// <param name="username">The Perforce username to look up.</param>
    /// <returns>User info with avatar URL, or null if not found or Swarm is not configured.</returns>
    Task<SwarmUserInfo?> GetUserInfoAsync(string username);
}
