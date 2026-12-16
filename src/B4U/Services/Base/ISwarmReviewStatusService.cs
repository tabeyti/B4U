using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models.Swarm;

namespace B4U.Services.Base;

/// <summary>
/// Reads Swarm review status associated with Perforce changelists.
/// </summary>
public interface ISwarmReviewStatusService
{
    /// <summary>
    /// Gets review status for a specific changelist.
    /// </summary>
    Task<SwarmReviewStatus?> GetReviewStatusForChangeAsync(string changeId);

    /// <summary>
    /// Gets all reviews associated with a changelist.
    /// </summary>
    Task<List<SwarmReview>> GetReviewsForChangeAsync(string changeId);

    /// <summary>
    /// Gets review status for multiple changelists using the current Perforce user as author.
    /// </summary>
    Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesAsync(IEnumerable<string> changeIds);

    /// <summary>
    /// Gets review status for multiple changelists by querying reviews for a specific author.
    /// </summary>
    Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesForAuthorAsync(
        IEnumerable<string> changeIds,
        string? author);
}
