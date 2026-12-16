using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace B4U.Services.Base;

/// <summary>
/// Represents a provider that can fetch user avatar images from an external source.
/// </summary>
public interface IUserAvatarProvider
{
    /// <summary>
    /// Gets the unique identifier for this provider.
    /// </summary>
    string ProviderId { get; }

    /// <summary>
    /// Gets the display name for this provider.
    /// </summary>
    string DisplayName { get; }

    /// <summary>
    /// Gets the priority of this provider. Lower values are tried first.
    /// </summary>
    int Priority { get; }

    /// <summary>
    /// Gets whether this provider is currently enabled and configured.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Attempts to fetch an avatar for the specified user.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="username">The user's username (fallback if email not available).</param>
    /// <param name="size">The desired avatar size in pixels.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The avatar bitmap if found, null otherwise.</returns>
    Task<Bitmap?> GetAvatarAsync(
        string? email,
        string? username,
        int size = 64,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the URL for the avatar without downloading it.
    /// Useful for displaying in web contexts or for caching keys.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="username">The user's username (fallback if email not available).</param>
    /// <param name="size">The desired avatar size in pixels.</param>
    /// <returns>The avatar URL if available, null otherwise.</returns>
    string? GetAvatarUrl(string? email, string? username, int size = 64);
}
