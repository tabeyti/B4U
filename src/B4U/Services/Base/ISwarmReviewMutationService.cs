using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models.Swarm;

namespace B4U.Services.Base;

/// <summary>
/// Mutates Swarm reviews and review participants.
/// </summary>
public interface ISwarmReviewMutationService
{
    /// <summary>
    /// Creates a new review for a changelist.
    /// </summary>
    Task<SwarmReview?> CreateReviewAsync(string changeId, string description, List<string>? reviewers = null);

    /// <summary>
    /// Updates an existing review with a new changelist.
    /// </summary>
    Task<SwarmReview?> UpdateReviewAsync(int reviewId, string changeId, string? description = null);

    /// <summary>
    /// Adds reviewers to an existing review.
    /// </summary>
    Task<bool> AddReviewersAsync(int reviewId, List<string> reviewers, bool required = false);

    /// <summary>
    /// Approves a review.
    /// </summary>
    Task<bool> ApproveReviewAsync(int reviewId, string? comment = null);

    /// <summary>
    /// Rejects a review.
    /// </summary>
    Task<bool> RejectReviewAsync(int reviewId);

    /// <summary>
    /// Requests revisions for a review.
    /// </summary>
    Task<bool> RequestRevisionsAsync(int reviewId, string comment);

    /// <summary>
    /// Archives a review.
    /// </summary>
    Task<bool> ArchiveReviewAsync(int reviewId);

    /// <summary>
    /// Votes on a review. Pass "up" for upvote, "down" for downvote, or "clear" to remove vote.
    /// </summary>
    Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null);

    /// <summary>
    /// Updates a review's description.
    /// </summary>
    Task<bool> UpdateReviewDescriptionAsync(int reviewId, string description);

    /// <summary>
    /// Updates participants on a review.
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
}
