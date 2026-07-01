using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Models.Swarm;
using B4U.Services.Base;

namespace B4U.Services.Tools;

internal sealed class SwarmRequestContext : ISwarmRequestContext
{
    private const string SwarmApiVersion = "v11";
    private readonly AppSettings _appSettings;
    private readonly ISwarmConfigurationResolver _configurationResolver;
    private readonly ISwarmApiClient _apiClient;
    private SwarmResolvedConfiguration _resolvedConfiguration = new();

    public SwarmRequestContext(
        AppSettings appSettings,
        ISwarmConfigurationResolver configurationResolver,
        ISwarmApiClient apiClient)
    {
        _appSettings = appSettings;
        _configurationResolver = configurationResolver;
        _apiClient = apiClient;
        JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
        };
    }

    public JsonSerializerOptions JsonOptions { get; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ServerUrl);

    public string? ServerUrl => _resolvedConfiguration.ServerUrl ?? _appSettings.SwarmSettings?.ServerUrl;

    public string? ResolvedAuthUser => _resolvedConfiguration.ResolvedAuthUser;

    public ConcurrentDictionary<string, (SwarmReviewStatus? status, DateTime expiry)> StatusCache { get; } = new(StringComparer.Ordinal);

    public TimeSpan CacheExpiration { get; } = TimeSpan.FromMinutes(2);

    public async Task ResetForConnectionChangeAsync()
    {
        await _configurationResolver.ResetAsync().ConfigureAwait(false);
        _resolvedConfiguration = new SwarmResolvedConfiguration();
        StatusCache.Clear();
    }

    public Task RefreshConfigurationAsync() => RefreshConfigurationAsync(force: false);

    private async Task RefreshConfigurationAsync(bool force)
    {
        SwarmResolvedConfiguration previous = _resolvedConfiguration;
        SwarmResolvedConfiguration resolved = await _configurationResolver.RefreshAsync(force).ConfigureAwait(false);
        _resolvedConfiguration = resolved;
        if (!ReferenceEquals(previous, resolved))
        {
            StatusCache.Clear();
        }
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string requestPath, HttpContent? content = null)
    {
        if (string.IsNullOrWhiteSpace(_resolvedConfiguration.ApiBaseUrl))
        {
            throw new InvalidOperationException("Swarm API base URL is not configured.");
        }

        string serverUrl = _resolvedConfiguration.RequestServerUrl ?? ServerUrl ?? string.Empty;
        return await _apiClient.SendAsync(
                method,
                requestPath,
                serverUrl,
                SwarmApiVersion,
                _resolvedConfiguration.ApiBaseUrl,
                _resolvedConfiguration.AuthorizationHeader,
                content)
            .ConfigureAwait(false);
    }
}
