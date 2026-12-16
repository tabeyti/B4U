namespace B4U.Services.Base;

/// <summary>
/// Coordinates connection/session lifecycle reactions across tools and shared state.
/// </summary>
public interface IConnectionSessionCoordinator
{
    /// <summary>
    /// Starts the session subscriptions for connection and workspace lifecycle events.
    /// </summary>
    void Start();
}
