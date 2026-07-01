using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models.Swarm;

namespace B4U.Services.Base;

/// <summary>
/// Reads raw Swarm review data for the code review workflow.
/// </summary>
public interface ISwarmReviewQueryService
{
    /// <summary>
    /// Lists reviews with optional filters.
    /// </summary>
    Task<SwarmReviewListResult> ListReviewsAsync(SwarmReviewListQuery query);

    /// <summary>
    /// Gets the full review detail by ID.
    /// </summary>
    Task<SwarmApiReviewDetail?> GetReviewDetailAsync(int reviewId);

    /// <summary>
    /// Gets the activity feed for a review.
    /// </summary>
    Task<List<SwarmApiActivity>> GetReviewActivityAsync(int reviewId);

    /// <summary>
    /// Gets allowed transitions for a review.
    /// </summary>
    Task<List<SwarmApiTransition>> GetReviewTransitionsAsync(int reviewId);
}
