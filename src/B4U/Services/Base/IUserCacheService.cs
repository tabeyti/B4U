using System.Collections.Generic;
using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Provides centralized caching and access to Perforce user information
/// for autocomplete boxes and user lookups throughout the application.
/// </summary>
public interface IUserCacheService
{
    /// <summary>
    /// Gets the list of cached user names for autocomplete suggestions.
    /// </summary>
    IReadOnlyList<string> UserNames { get; }

    /// <summary>
    /// Gets whether the user cache has been loaded.
    /// </summary>
    bool IsLoaded { get; }

    /// <summary>
    /// Ensures the user cache is loaded. If already loaded, returns immediately.
    /// </summary>
    Task EnsureLoadedAsync();

    /// <summary>
    /// Forces a refresh of the user cache from the server.
    /// </summary>
    Task RefreshAsync();

    /// <summary>
    /// Clears the cached user data. Called when connection changes.
    /// </summary>
    void Clear();

    /// <summary>
    /// Gets the current user name from the active connection.
    /// </summary>
    string? CurrentUser { get; }
}
