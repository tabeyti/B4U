using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media.Imaging;
using B4U.Perforce;
using B4U.Services.Avatars;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Service that manages user avatar retrieval across multiple providers with caching.
/// Always returns an avatar - either from a provider or a generated fallback with initials.
/// </summary>
public class UserAvatarService : IUserAvatarService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly HttpClient _httpClient;
    private readonly List<IUserAvatarProvider> _providers = [];
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new();
    private readonly SemaphoreSlim _fetchLock = new(1, 1);

    private static readonly TimeSpan CacheExpiration = TimeSpan.FromHours(1);

    // User info cache: avoids repeated p4 users calls when resolving email/fullName per avatar request.
    // The full user list is fetched once and cached for UserInfoCacheTtl; individual lookups are O(1).
    private readonly SemaphoreSlim _userInfoLock = new(1, 1);
    private Dictionary<string, (string? Email, string? FullName)> _userInfoCache = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _userInfoCacheExpiry = DateTime.MinValue;
    private static readonly TimeSpan UserInfoCacheTtl = TimeSpan.FromMinutes(15);

    public UserAvatarService(
        ILogger logger,
        PerforceService perforceService,
        ISwarmConnectionState swarmConnection,
        ISwarmDirectoryService swarmDirectory)
    {
        _logger = logger;
        _perforceService = perforceService;
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("B4U/1.0");

        // Register providers in priority order (lower number = tried first).
        // Swarm (priority 50) is preferred because it respects the server admin's avatar configuration.
        // Gravatar (priority 100) is the universal fallback for users without Swarm.
        RegisterProvider(new SwarmAvatarProvider(logger, swarmConnection, swarmDirectory, _httpClient));
        RegisterProvider(new GravatarAvatarProvider(logger, _httpClient));
    }

    public void RegisterProvider(IUserAvatarProvider provider)
    {
        _providers.Add(provider);
        _providers.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        _logger.Debug("Registered avatar provider: {ProviderId} (priority {Priority})",
            provider.ProviderId, provider.Priority);
    }

    public async Task<Bitmap> GetAvatarAsync(
        string? email,
        string? username,
        string? fullName = null,
        int size = 64,
        CancellationToken cancellationToken = default)
    {
        // When email is missing but username is available, resolve user info from Perforce
        // so that all providers (Gravatar needs email, Swarm needs username) can participate.
        if (string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(username))
        {
            var userInfo = await GetUserInfoAsync(username, cancellationToken).ConfigureAwait(false);
            email = userInfo.Email;
            fullName ??= userInfo.FullName;
        }

        string cacheKey = BuildCacheKey(email, username, size);

        // Check cache first
        if (_cache.TryGetValue(cacheKey, out CacheEntry? entry))
        {
            if (!entry.IsExpired)
            {
                return entry.Avatar;
            }

            _cache.TryRemove(cacheKey, out _);
        }

        // Fetch from providers
        await _fetchLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Double-check cache after acquiring lock
            if (_cache.TryGetValue(cacheKey, out entry) && !entry.IsExpired)
            {
                return entry.Avatar;
            }

            Bitmap? providerAvatar = await FetchFromProvidersAsync(email, username, size, cancellationToken)
                .ConfigureAwait(false);

            // Some providers can return a syntactically valid image that is fully transparent
            // (for example, Gravatar/Swarm "blank" defaults). Treat those as "no avatar"
            // so we still display a usable initials fallback.
            if (providerAvatar != null && IsFullyTransparent(providerAvatar))
            {
                _logger.Debug("Provider avatar for {User} was fully transparent; using initials fallback",
                    username ?? email ?? "unknown");
                providerAvatar = null;
            }

            // Use provider avatar or generate fallback with initials
            Bitmap avatar = providerAvatar ?? InitialsAvatarGenerator.Generate(username, fullName, size);

            // Cache the result (always cache for full duration since we always have a valid avatar)
            _cache[cacheKey] = new CacheEntry(avatar, DateTime.UtcNow.Add(CacheExpiration));

            return avatar;
        }
        finally
        {
            _fetchLock.Release();
        }
    }

    public async Task<Bitmap> GetCurrentUserAvatarAsync(
        int size = 64,
        CancellationToken cancellationToken = default)
    {
        string? currentUser = _perforceService.User;
        if (string.IsNullOrWhiteSpace(currentUser))
        {
            // Even with no user, return a fallback avatar
            return InitialsAvatarGenerator.Generate(null, null, size);
        }

        // Try to get user info from Perforce
        var userInfo = await GetUserInfoAsync(currentUser, cancellationToken).ConfigureAwait(false);

        return await GetAvatarAsync(userInfo.Email, currentUser, userInfo.FullName, size, cancellationToken)
            .ConfigureAwait(false);
    }

    public void ClearCache()
    {
        _cache.Clear();
        _userInfoCache = new Dictionary<string, (string? Email, string? FullName)>(StringComparer.OrdinalIgnoreCase);
        _userInfoCacheExpiry = DateTime.MinValue;
        _logger.Debug("Avatar cache cleared (bitmaps + user info)");
    }

    public void InvalidateCache(string? email, string? username)
    {
        // Remove all cache entries that match the email or username
        var keysToRemove = _cache.Keys
            .Where(k => k.Contains(email ?? string.Empty, StringComparison.OrdinalIgnoreCase) ||
                        k.Contains(username ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (string key in keysToRemove)
        {
            _cache.TryRemove(key, out _);
        }
    }

    private async Task<Bitmap?> FetchFromProvidersAsync(
        string? email,
        string? username,
        int size,
        CancellationToken cancellationToken)
    {
        foreach (IUserAvatarProvider provider in _providers)
        {
            if (!provider.IsEnabled)
            {
                continue;
            }

            try
            {
                Bitmap? avatar = await provider
                    .GetAvatarAsync(email, username, size, cancellationToken)
                    .ConfigureAwait(false);

                if (avatar != null)
                {
                    _logger.Debug("Avatar found via provider {ProviderId} for user {Username}",
                        provider.ProviderId, username ?? email ?? "unknown");
                    return avatar;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Avatar provider {ProviderId} failed", provider.ProviderId);
            }
        }

        return null;
    }

    private async Task<(string? Email, string? FullName)> GetUserInfoAsync(
        string username,
        CancellationToken cancellationToken)
    {
        // Fast path: check cached dictionary first (no lock needed for read on a snapshot reference)
        Dictionary<string, (string? Email, string? FullName)> snapshot = _userInfoCache;
        if (DateTime.UtcNow < _userInfoCacheExpiry && snapshot.TryGetValue(username, out var cached))
        {
            return cached;
        }

        // Slow path: refresh the full user list (coalesced via semaphore)
        await _userInfoLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Double-check after acquiring lock
            if (DateTime.UtcNow < _userInfoCacheExpiry && _userInfoCache.TryGetValue(username, out cached))
            {
                return cached;
            }

            // Rebuild cache if expired
            if (DateTime.UtcNow >= _userInfoCacheExpiry)
            {
                try
                {
                    var users = await _perforceService.UsersAsync(cancellationToken).ConfigureAwait(false);
                    var dict = new Dictionary<string, (string? Email, string? FullName)>(StringComparer.OrdinalIgnoreCase);
                    foreach (var u in users)
                    {
                        if (!string.IsNullOrWhiteSpace(u.User))
                        {
                            dict[u.User] = (u.Email, u.FullName);
                        }
                    }

                    _userInfoCache = dict;
                    _userInfoCacheExpiry = DateTime.UtcNow.Add(UserInfoCacheTtl);
                    _logger.Debug("UserAvatarService refreshed user info cache ({Count} users)", dict.Count);
                }
                catch (Exception ex)
                {
                    _logger.Warning(ex, "Failed to refresh user info cache");
                    // Keep stale data if we have it; set short retry so we don't hammer on failure
                    _userInfoCacheExpiry = DateTime.UtcNow.AddMinutes(1);
                }
            }

            return _userInfoCache.TryGetValue(username, out cached) ? cached : (null, null);
        }
        finally
        {
            _userInfoLock.Release();
        }
    }

    private static string BuildCacheKey(string? email, string? username, int size)
    {
        return $"{email?.ToLowerInvariant() ?? string.Empty}|{username?.ToLowerInvariant() ?? string.Empty}|{size}";
    }

    private static bool IsFullyTransparent(Bitmap bitmap)
    {
        int width = bitmap.PixelSize.Width;
        int height = bitmap.PixelSize.Height;
        if (width <= 0 || height <= 0)
        {
            return true;
        }

        int stride = checked(width * 4);
        int bufferSize = checked(stride * height);
        byte[] buffer = new byte[bufferSize];
        GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, width, height), handle.AddrOfPinnedObject(), bufferSize, stride);

            // BGRA/RGBA layouts both place alpha at every 4th byte index 3.
            for (int i = 3; i < buffer.Length; i += 4)
            {
                if (buffer[i] != 0)
                {
                    return false;
                }
            }

            return true;
        }
        finally
        {
            handle.Free();
        }
    }

    private sealed class CacheEntry
    {
        public Bitmap Avatar { get; }
        public DateTime ExpiresAt { get; }
        public bool IsExpired => DateTime.UtcNow >= ExpiresAt;

        public CacheEntry(Bitmap avatar, DateTime expiresAt)
        {
            Avatar = avatar;
            ExpiresAt = expiresAt;
        }
    }
}
