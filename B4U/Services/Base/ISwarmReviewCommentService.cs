using System.Threading.Tasks;
using System.Collections.Generic;
using B4U.Models.Swarm;

namespace B4U.Services.Base;

/// <summary>
/// Reads and mutates Swarm review comments.
/// </summary>
public interface ISwarmReviewCommentService
{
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
    /// Adds a reaction to a comment.
    /// </summary>
    Task<bool> AddCommentReactionAsync(int commentId, string emoji, string username);

    /// <summary>
    /// Removes a reaction from a comment.
    /// </summary>
    Task<bool> RemoveCommentReactionAsync(int commentId, string emoji, string username);
}
