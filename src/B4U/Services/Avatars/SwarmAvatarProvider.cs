using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Serilog;
using B4U.Models.Swarm;
using B4U.Services.Base;

namespace B4U.Services.Avatars;

/// <summary>
/// Avatar provider that fetches user avatars from Helix Swarm.
/// Swarm may delegate to Gravatar or a custom avatar provider depending on its configuration.
/// This provider is preferred over the direct Gravatar provider (lower priority number = tried first)
/// because Swarm respects the server admin's chosen avatar provider.
/// </summary>
public class SwarmAvatarProvider : IUserAvatarProvider
{
    private readonly ILogger _logger;
    private readonly ISwarmConnectionState _swarmConnection;
    private readonly ISwarmDirectoryService _swarmDirectory;
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Cache of username → avatar URL resolved from Swarm.
    /// Entries are populated on first request and expire with the provider instance.
    /// </summary>
    private readonly ConcurrentDictionary<string, string?> _avatarUrlCache = new(StringComparer.OrdinalIgnoreCase);

    public string ProviderId => "swarm";
    public string DisplayName => "Helix Swarm";
    public int Priority => 50;
    public bool IsEnabled => _swarmConnection.IsConfigured;

    public SwarmAvatarProvider(ILogger logger, ISwarmService swarmService, HttpClient httpClient)
        : this(logger, swarmService, swarmService, httpClient)
    {
    }

    public SwarmAvatarProvider(
        ILogger logger,
        ISwarmConnectionState swarmConnection,
        ISwarmDirectoryService swarmDirectory,
        HttpClient httpClient)
    {
        _logger = logger;
        _swarmConnection = swarmConnection;
        _swarmDirectory = swarmDirectory;
        _httpClient = httpClient;
    }

    public async Task<Bitmap?> GetAvatarAsync(
        string? email,
        string? username,
        int size = 64,
        CancellationToken cancellationToken = default)
    {
        string? url = await GetAvatarUrlAsync(username, size, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrEmpty(url))
        {
            return null;
        }

        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync(url, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.Debug(
                    "Swarm avatar URL returned {StatusCode} for user {Username}",
                    response.StatusCode, username);
                return null;
            }

            string? contentType = response.Content.Headers.ContentType?.MediaType;
            if (contentType != null && !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                _logger.Debug(
                    "Swarm avatar response for {Username} was not an image (Content-Type: {ContentType})",
                    username, contentType);
                return null;
            }

            await using Stream stream = await response.Content
                .ReadAsStreamAsync(cancellationToken)
                .ConfigureAwait(false);

            return new Bitmap(stream);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to fetch Swarm avatar for user {Username}", username);
            return null;
        }
    }

    public string? GetAvatarUrl(string? email, string? username, int size = 64)
    {
        // Synchronous URL lookup from cache only — the actual resolution is async.
        if (string.IsNullOrWhiteSpace(username))
        {
            return null;
        }

        return _avatarUrlCache.TryGetValue(username, out string? cachedUrl) ? cachedUrl : null;
    }

    /// <summary>
    /// Resolves the avatar URL for a user from Swarm, using the cached value if available.
    /// </summary>
    private async Task<string?> GetAvatarUrlAsync(string? username, int size, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(username) || !_swarmConnection.IsConfigured)
        {
            return null;
        }

        // Check cache first
        if (_avatarUrlCache.TryGetValue(username, out string? cachedUrl))
        {
            return cachedUrl;
        }

        // Fetch from Swarm users API
        SwarmUserInfo? userInfo = await _swarmDirectory.GetUserInfoAsync(username).ConfigureAwait(false);
        string? avatarUrl = userInfo?.Avatar;

        // Swarm may return a relative URL — resolve against the server base
        if (!string.IsNullOrEmpty(avatarUrl) && !Uri.IsWellFormedUriString(avatarUrl, UriKind.Absolute))
        {
            string? serverUrl = _swarmConnection.ServerUrl;
            if (!string.IsNullOrWhiteSpace(serverUrl))
            {
                avatarUrl = serverUrl.TrimEnd('/') + "/" + avatarUrl.TrimStart('/');
            }
        }

        // Append size parameter if the URL supports it (Gravatar-style URLs)
        if (!string.IsNullOrEmpty(avatarUrl) && avatarUrl.Contains("gravatar.com", StringComparison.OrdinalIgnoreCase))
        {
            char separator = avatarUrl.Contains('?') ? '&' : '?';
            if (!avatarUrl.Contains("s=", StringComparison.OrdinalIgnoreCase))
            {
                avatarUrl = $"{avatarUrl}{separator}s={size}";
            }
        }

        // Cache the result (even null to avoid repeated lookups for users without avatars)
        _avatarUrlCache[username] = avatarUrl;

        return avatarUrl;
    }

    /// <summary>
    /// Clears the internal avatar URL cache. Call when Swarm connection changes.
    /// </summary>
    public void ClearCache()
    {
        _avatarUrlCache.Clear();
    }
}
