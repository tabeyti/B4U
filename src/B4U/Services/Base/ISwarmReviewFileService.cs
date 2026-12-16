using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models.Swarm;

namespace B4U.Services.Base;

/// <summary>
/// Reads and updates Swarm review file state.
/// </summary>
public interface ISwarmReviewFileService
{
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
}
