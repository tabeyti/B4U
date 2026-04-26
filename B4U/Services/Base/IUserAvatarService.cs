using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;

namespace B4U.Services.Base;

/// <summary>
/// Service that manages user avatar retrieval across multiple providers with caching.
/// Always returns an avatar - either from a provider or a generated fallback with initials.
/// </summary>
public interface IUserAvatarService
{
    /// <summary>
    /// Gets the avatar for a user, trying configured providers in priority order.
    /// If no provider returns an avatar, generates a fallback with the user's initials.
    /// Results are cached to avoid repeated network requests.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="username">The user's username (used as fallback identifier).</param>
    /// <param name="fullName">Optional full name for better initials in fallback avatar.</param>
    /// <param name="size">The desired avatar size in pixels.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The avatar bitmap - always returns a valid bitmap, never null.</returns>
    Task<Bitmap> GetAvatarAsync(
        string? email,
        string? username,
        string? fullName = null,
        int size = 64,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the avatar for the current logged-in user.
    /// If no provider returns an avatar, generates a fallback with the user's initials.
    /// </summary>
    /// <param name="size">The desired avatar size in pixels.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The avatar bitmap - always returns a valid bitmap, never null.</returns>
    Task<Bitmap> GetCurrentUserAvatarAsync(
        int size = 64,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears the avatar cache. Call when connection changes or user logs out.
    /// </summary>
    void ClearCache();

    /// <summary>
    /// Registers an avatar provider with the service.
    /// </summary>
    /// <param name="provider">The provider to register.</param>
    void RegisterProvider(IUserAvatarProvider provider);

    /// <summary>
    /// Invalidates the cached avatar for a specific user.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="username">The user's username.</param>
    void InvalidateCache(string? email, string? username);
}
