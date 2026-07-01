using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Exposes connection-scoped Helix Swarm configuration state.
/// </summary>
public interface ISwarmConnectionState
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
    /// Checks if Swarm is configured and available.
    /// </summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Gets the configured Swarm server URL.
    /// </summary>
    string? ServerUrl { get; }
}
