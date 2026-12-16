namespace B4U.Services.Base;

/// <summary>
/// Compatibility facade for the complete Helix Swarm integration surface.
/// Prefer narrower Swarm interfaces for new dependencies.
/// </summary>
public interface ISwarmService :
    ISwarmConnectionState,
    ISwarmBrowserService,
    ISwarmReviewStatusService,
    ISwarmReviewQueryService,
    ISwarmReviewFileService,
    ISwarmReviewCommentService,
    ISwarmReviewMutationService,
    ISwarmDirectoryService
{
}
