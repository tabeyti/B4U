namespace B4U.Services.Base;

/// <summary>
/// Opens Swarm resources in the user's browser.
/// </summary>
public interface ISwarmBrowserService
{
    /// <summary>
    /// Opens Swarm review in browser.
    /// </summary>
    void OpenReviewInBrowser(int reviewId);

    /// <summary>
    /// Opens Swarm changelist view in browser.
    /// </summary>
    void OpenChangeInBrowser(string changeId);

    /// <summary>
    /// Opens a depot file or folder in the Swarm file browser.
    /// </summary>
    void OpenFileInBrowser(string depotPath);
}
