using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Models.Swarm;
using B4U.Perforce;
using B4U.Services.Base;

namespace B4U.Services.Tools;

/// <summary>
/// Implementation of Helix Swarm API integration
/// </summary>
public class SwarmService : ISwarmService
{
    private const string SwarmApiVersion = "v11";
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly AppSettings _appSettings;
    private readonly UserSettings _userSettings;
    private readonly PerforceService _perforceService;
    private readonly ISwarmCommandLogService _commandLog;
    private readonly HttpClient _httpClient;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly SemaphoreSlim _configurationSemaphore = new(1, 1);
    
    private string? _discoveredServerUrl;
    private string? _apiBaseUrl;
    private string? _requestServerUrl;
    private AuthenticationHeaderValue? _authorizationHeader;
    private string? _configuredConnectionKey;
    private string? _resolvedAuthUser;
    private string? _resolvedAuthTicket;
    private string? _resolvedAuthTicketSource;
    
    // Cache for review statuses with expiration
    private readonly ConcurrentDictionary<string, (SwarmReviewStatus? status, DateTime expiry)> _statusCache = new(StringComparer.Ordinal);
    private readonly TimeSpan _cacheExpiration = TimeSpan.FromMinutes(2);
    
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ServerUrl);
    public string? ServerUrl => !string.IsNullOrWhiteSpace(_discoveredServerUrl)
        ? _discoveredServerUrl
        : _appSettings.SwarmSettings?.ServerUrl;
    
    public SwarmService(
        Serilog.ILogger logger,
        INotificationService notificationService,
        AppSettings appSettings,
        UserSettings userSettings,
        PerforceService perforceService,
        ISwarmCommandLogService commandLog)
    {
        _logger = logger;
        _notificationService = notificationService;
        _appSettings = appSettings;
        _userSettings = userSettings;
        _perforceService = perforceService;
        _commandLog = commandLog;
        
        _httpClient = new HttpClient();
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
        };
    }

    public async Task ResetForConnectionChangeAsync()
    {
        await _configurationSemaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            _discoveredServerUrl = null;
            _apiBaseUrl = null;
            _requestServerUrl = null;
            _authorizationHeader = null;
            _configuredConnectionKey = null;
            _resolvedAuthUser = null;
            _resolvedAuthTicket = null;
            _resolvedAuthTicketSource = null;
            _statusCache.Clear();
        }
        finally
        {
            _configurationSemaphore.Release();
        }
    }

    public Task RefreshConfigurationAsync() => RefreshConfigurationAsync(force: false);

    private async Task RefreshConfigurationAsync(bool force)
    {
        string currentConnectionKey = BuildConnectionKey();
        await _configurationSemaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!force && string.Equals(currentConnectionKey, _configuredConnectionKey, StringComparison.Ordinal))
            {
                return;
            }
            
            _configuredConnectionKey = currentConnectionKey;
            _discoveredServerUrl = null;
            _resolvedAuthUser = null;
            _resolvedAuthTicket = null;
            _resolvedAuthTicketSource = null;

            SwarmSettings? appSwarmSettings = _appSettings.SwarmSettings;
            SwarmSettings? userSwarmSettings = _userSettings.SwarmSettings;
            _resolvedAuthUser = !string.IsNullOrWhiteSpace(_perforceService.User)
                ? _perforceService.User
                : (!string.IsNullOrWhiteSpace(userSwarmSettings?.Username)
                    ? userSwarmSettings.Username
                    : appSwarmSettings?.Username);

            string? configuredOverrideTicket = userSwarmSettings?.Ticket?.Trim();
            if (!string.IsNullOrWhiteSpace(configuredOverrideTicket))
            {
                _resolvedAuthTicket = configuredOverrideTicket;
                _resolvedAuthTicketSource = "UserSettings.SwarmSettings.Ticket";
            }

            if (string.IsNullOrWhiteSpace(_resolvedAuthTicket))
            {
                configuredOverrideTicket = appSwarmSettings?.Ticket?.Trim();
            }
            if (!string.IsNullOrWhiteSpace(configuredOverrideTicket))
            {
                _resolvedAuthTicket = configuredOverrideTicket;
                _resolvedAuthTicketSource = "SwarmSettings.Ticket";
            }
            
            if (!string.IsNullOrWhiteSpace(currentConnectionKey))
            {
                _discoveredServerUrl = await _perforceService.GetSwarmUrlAsync().ConfigureAwait(false);

                if (string.IsNullOrWhiteSpace(_resolvedAuthTicket))
                {
                    string? hostUnlockedTicket = await _perforceService.GetHostUnlockedLoginTicketAsync().ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(hostUnlockedTicket))
                    {
                        _resolvedAuthTicket = hostUnlockedTicket;
                        _resolvedAuthTicketSource = "p4 login -ap";
                    }
                }

                if (string.IsNullOrWhiteSpace(_resolvedAuthTicket))
                {
                    string? loginTicket = await _perforceService.GetLoginTicketAsync().ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(loginTicket))
                    {
                        _resolvedAuthTicket = loginTicket;
                        _resolvedAuthTicketSource = "p4 ticket file";
                    }
                }
            }
            
            ConfigureRequestSettings(ServerUrl);
            _statusCache.Clear();
            
            if (!string.IsNullOrWhiteSpace(_discoveredServerUrl))
            {
                _logger.Information("Resolved Swarm URL from Perforce property: {ServerUrl}", _discoveredServerUrl);
            }

            if (!string.IsNullOrWhiteSpace(_resolvedAuthUser) && !string.IsNullOrWhiteSpace(_resolvedAuthTicket))
            {
                _logger.Debug(
                    "Configured Swarm auth for user {User} using ticket source {TicketSource}",
                    _resolvedAuthUser,
                    _resolvedAuthTicketSource ?? "<unknown>");
            }
        }
        finally
        {
            _configurationSemaphore.Release();
        }
    }

    private string BuildConnectionKey()
    {
        if (string.IsNullOrWhiteSpace(_perforceService.Port)
            || string.IsNullOrWhiteSpace(_perforceService.User)
            || string.IsNullOrWhiteSpace(_perforceService.Client))
        {
            return string.Empty;
        }
        
        return $"{_perforceService.Port}|{_perforceService.User}|{_perforceService.Client}";
    }

    private void ConfigureRequestSettings(string? serverUrl)
    {
        _apiBaseUrl = null;
        _requestServerUrl = null;
        _authorizationHeader = null;

        if (string.IsNullOrWhiteSpace(serverUrl))
        {
            return;
        }
        
        string requestServerUrl = NormalizeLoopbackServerUrl(serverUrl);
        _requestServerUrl = requestServerUrl;
        _apiBaseUrl = requestServerUrl.TrimEnd('/') + $"/api/{SwarmApiVersion}/";

        if (!string.IsNullOrWhiteSpace(_resolvedAuthUser) && !string.IsNullOrWhiteSpace(_resolvedAuthTicket))
        {
            var authValue = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{_resolvedAuthUser}:{_resolvedAuthTicket}"));
            _authorizationHeader = new AuthenticationHeaderValue("Basic", authValue);
        }
    }

    private static string NormalizeLoopbackServerUrl(string serverUrl)
    {
        string trimmedServerUrl = serverUrl.Trim().TrimEnd('/');
        if (!Uri.TryCreate(trimmedServerUrl, UriKind.Absolute, out Uri? uri))
        {
            return trimmedServerUrl;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return trimmedServerUrl;
        }

        var builder = new UriBuilder(uri)
        {
            Host = "127.0.0.1"
        };

        return builder.Uri.ToString().TrimEnd('/');
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string requestPath, HttpContent? content = null)
    {
        if (string.IsNullOrWhiteSpace(_apiBaseUrl))
        {
            throw new InvalidOperationException("Swarm API base URL is not configured.");
        }

        var request = new HttpRequestMessage(method, new Uri(new Uri(_apiBaseUrl), requestPath))
        {
            Content = content
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (_authorizationHeader != null)
        {
            request.Headers.Authorization = _authorizationHeader;
        }

        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string requestPath, HttpContent? content = null)
    {
        string serverUrl = _requestServerUrl ?? ServerUrl ?? string.Empty;
        Guid logId = _commandLog.RecordRequestStart(method.Method, requestPath, serverUrl, SwarmApiVersion);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using HttpRequestMessage request = CreateRequest(method, requestPath, content);
            HttpResponseMessage response = await _httpClient.SendAsync(request).ConfigureAwait(false);
            stopwatch.Stop();

            string? responseBody = null;
            try
            {
                responseBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            }
            catch
            {
                // Best-effort capture; don't fail the real operation.
            }

            _commandLog.RecordRequestComplete(logId, (int)response.StatusCode, stopwatch.ElapsedMilliseconds, responseBody, null);

            // Re-wrap the response body so callers can still read it.
            if (responseBody != null)
            {
                response.Content = new StringContent(responseBody, Encoding.UTF8, "application/json");
            }

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _commandLog.RecordRequestComplete(logId, null, stopwatch.ElapsedMilliseconds, null, ex.Message);
            throw;
        }
    }

    public async Task<SwarmReviewStatus?> GetReviewStatusForChangeAsync(string changeId)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            return null;
        }

        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured)
        {
            return null;
        }

        return await GetReviewStatusForChangeInternalAsync(changeId.Trim()).ConfigureAwait(false);
    }
    
    public async Task<List<SwarmReview>> GetReviewsForChangeAsync(string changeId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return new List<SwarmReview>();
        
        try
        {
            string requestPath = BuildReviewsForChangeQuery(changeId, statusOnly: false);
            var response = await SendAsync(HttpMethod.Get, requestPath).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning($"Failed to get Swarm reviews for change {changeId}: {response.StatusCode}");
                return new List<SwarmReview>();
            }
            
            var json = await response.Content.ReadAsStringAsync();
            var reviewsResponse = JsonSerializer.Deserialize<SwarmReviewsResponse>(json, _jsonOptions);
            var reviews = GetReviewsFromResponse(reviewsResponse);
            return reviews.Select(ConvertToSwarmReview).ToList();
        }
        catch (Exception ex)
        {
            _logger.Error($"Error getting Swarm reviews for change {changeId}", ex);
            return new List<SwarmReview>();
        }
    }
    
    public async Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesAsync(IEnumerable<string> changeIds)
    {
        // Use the current Perforce user as the author for batched query
        string? author = _resolvedAuthUser ?? _perforceService.User;
        return await GetReviewStatusesForAuthorAsync(changeIds, author).ConfigureAwait(false);
    }
    
    public async Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesForAuthorAsync(
        IEnumerable<string> changeIds,
        string? author)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        var result = new Dictionary<string, SwarmReviewStatus?>(StringComparer.Ordinal);
        
        var requestedChangeIds = changeIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);
        
        if (!IsConfigured || requestedChangeIds.Count == 0)
        {
            foreach (string changeId in requestedChangeIds)
                result[changeId] = null;
            return result;
        }

        // Initialize all requested changeIds with null (no review)
        foreach (string changeId in requestedChangeIds)
            result[changeId] = null;

        // If we have an author, batch query all reviews by that author in a single call
        if (!string.IsNullOrWhiteSpace(author))
        {
            try
            {
                List<SwarmApiReview> authorReviews = await GetReviewsByAuthorInternalAsync(author).ConfigureAwait(false);
                
                // Map reviews to their associated changes
                foreach (SwarmApiReview review in authorReviews)
                {
                    if (review.Changes == null) continue;
                    
                    foreach (int changeNum in review.Changes)
                    {
                        string changeId = changeNum.ToString();
                        if (!requestedChangeIds.Contains(changeId)) continue;
                        
                        // If we already have a status for this change, keep the most recently updated one
                        if (result.TryGetValue(changeId, out SwarmReviewStatus? existing) && existing != null)
                        {
                            DateTime existingUpdated = existing.LastUpdated;
                            DateTime reviewUpdated = DateTimeOffset.FromUnixTimeSeconds(review.Updated ?? review.Created).DateTime;
                            if (reviewUpdated <= existingUpdated) continue;
                        }
                        
                        result[changeId] = ConvertToSwarmReviewStatus(review);
                    }
                }
                
                _logger.Debug(
                    "Batched Swarm query for author {Author}: {ReviewCount} reviews matched {MatchedCount}/{RequestedCount} changes",
                    author,
                    authorReviews.Count,
                    result.Values.Count(v => v != null),
                    requestedChangeIds.Count);
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Failed to batch query Swarm reviews for author {Author}, falling back to per-change queries", author);
                // Fall through to per-change queries below
            }
        }
        
        // For any changes still without a status, fall back to individual queries
        // This handles cases where the review author differs from the CL author
        var missingChangeIds = result.Where(kvp => kvp.Value == null).Select(kvp => kvp.Key).ToList();
        if (missingChangeIds.Count > 0 && missingChangeIds.Count < requestedChangeIds.Count)
        {
            _logger.Debug("Falling back to per-change queries for {Count} changes not found in author batch", missingChangeIds.Count);
            foreach (string changeId in missingChangeIds)
            {
                SwarmReviewStatus? status = await GetReviewStatusForChangeInternalAsync(changeId).ConfigureAwait(false);
                result[changeId] = status;
            }
        }
        
        return result;
    }
    
    private async Task<List<SwarmApiReview>> GetReviewsByAuthorInternalAsync(string author)
    {
        // Query: /api/v11/reviews?keywords={author}&keywordsFields[]=author
        // This returns all reviews where the author matches the keyword
            string encodedAuthor = Uri.EscapeDataString(author);
        string requestPath = $"reviews?keywords={encodedAuthor}&keywordsFields[]=author";
        
        // Request only fields needed for status
        requestPath += "&fields[]=id";
        requestPath += "&fields[]=state";
        requestPath += "&fields[]=votes";
        requestPath += "&fields[]=comments";
        requestPath += "&fields[]=testStatus";
        requestPath += "&fields[]=updated";
        requestPath += "&fields[]=created";
        requestPath += "&fields[]=changes";
        
        HttpResponseMessage response = await SendAsync(HttpMethod.Get, requestPath).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            _logger.Warning("Failed to get Swarm reviews for author {Author}: {StatusCode}", author, response.StatusCode);
            return new List<SwarmApiReview>();
        }
        
        string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        SwarmReviewsResponse? reviewsResponse = JsonSerializer.Deserialize<SwarmReviewsResponse>(json, _jsonOptions);
        return GetReviewsFromResponse(reviewsResponse);
    }
    
    public async Task<SwarmReview?> CreateReviewAsync(string changeId, string description, List<string>? reviewers = null)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured)
        {
            await _notificationService.NotifyWarning("Swarm is not configured");
            return null;
        }
        
        try
        {
            // TODO: pass in required
            var requestBody = new
            {
                change = changeId,
                description = description,
                reviewers = reviewers ?? new List<string>()
            };
            
            var json = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            var response = await SendAsync(HttpMethod.Post, "reviews", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.Error($"Failed to create Swarm review: {response.StatusCode} - {error}");
                await _notificationService.NotifyError($"Failed to create review: {response.StatusCode}");
                return null;
            }
            
            var responseJson = await response.Content.ReadAsStringAsync();
            var reviewResponse = JsonSerializer.Deserialize<SwarmReviewResponse>(responseJson, _jsonOptions);
            var createdReview = GetReviewFromResponse(reviewResponse);
            
            // Clear cache for this change
            _statusCache.TryRemove(changeId, out _);
            
            await _notificationService.NotifySuccess($"Review #{createdReview?.Id} created successfully");
            
            return createdReview != null ? ConvertToSwarmReview(createdReview) : null;
        }
        catch (Exception ex)
        {
            _logger.Error($"Error creating Swarm review for change {changeId}", ex);
            await _notificationService.NotifyError($"Error creating review: {ex.Message}");
            return null;
        }
    }
    
    public async Task<SwarmReview?> UpdateReviewAsync(int reviewId, string changeId, string? description = null)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured)
        {
            await _notificationService.NotifyWarning("Swarm is not configured");
            return null;
        }
        
        try
        {
            var requestBody = new Dictionary<string, object>
            {
                ["change"] = changeId
            };
            
            if (!string.IsNullOrWhiteSpace(description))
                requestBody["description"] = description;
            
            var json = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            var response = await SendAsync(HttpMethod.Patch, $"reviews/{reviewId}", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                _logger.Error($"Failed to update Swarm review {reviewId}: {response.StatusCode} - {error}");
                await _notificationService.NotifyError($"Failed to update review: {response.StatusCode}");
                return null;
            }
            
            var responseJson = await response.Content.ReadAsStringAsync();
            var reviewResponse = JsonSerializer.Deserialize<SwarmReviewResponse>(responseJson, _jsonOptions);
            var updatedReview = GetReviewFromResponse(reviewResponse);
            
            // Clear cache for this change
            _statusCache.TryRemove(changeId, out _);
            
            await _notificationService.NotifySuccess($"Review #{reviewId} updated successfully");
            
            return updatedReview != null ? ConvertToSwarmReview(updatedReview) : null;
        }
        catch (Exception ex)
        {
            _logger.Error($"Error updating Swarm review {reviewId}", ex);
            await _notificationService.NotifyError($"Error updating review: {ex.Message}");
            return null;
        }
    }
    
    public async Task<bool> AddReviewersAsync(int reviewId, List<string> reviewers, bool required = false)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;
        
        try
        {
            var requestBody = new
            {
                reviewers = reviewers,
                required = required
            };
            
            var json = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            var response = await SendAsync(HttpMethod.Post, $"reviews/{reviewId}/reviewers", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error($"Failed to add reviewers to Swarm review {reviewId}: {response.StatusCode}");
                return false;
            }
            
            await _notificationService.NotifySuccess($"Reviewers added to review #{reviewId}");
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error($"Error adding reviewers to Swarm review {reviewId}", ex);
            return false;
        }
    }
    
    public async Task<bool> ApproveReviewAsync(int reviewId)
    {
        return await UpdateReviewStateAsync(reviewId, "approved");
    }
    
    public async Task<bool> RejectReviewAsync(int reviewId)
    {
        return await UpdateReviewStateAsync(reviewId, "rejected");
    }
    
    public async Task<bool> RequestRevisionsAsync(int reviewId, string comment)
    {
        return await UpdateReviewStateAsync(reviewId, "needsRevision", comment);
    }
    
    public async Task<bool> ArchiveReviewAsync(int reviewId)
    {
        return await UpdateReviewStateAsync(reviewId, "archived");
    }
    
    private async Task<bool> UpdateReviewStateAsync(int reviewId, string state, string? comment = null)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;
        
        try
        {
            var requestBody = new Dictionary<string, object>
            {
                ["transition"] = state
            };
            
            if (!string.IsNullOrWhiteSpace(comment))
                requestBody["comment"] = comment;
            
            var json = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            
            var response = await SendAsync(HttpMethod.Post, $"reviews/{reviewId}/transitions", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error($"Failed to update Swarm review {reviewId} state to {state}: {response.StatusCode}");
                return false;
            }
            
            // Clear cache for all changes as we don't know which one this review is for
            _statusCache.Clear();
            
            await _notificationService.NotifySuccess($"Review #{reviewId} state updated");
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error($"Error updating Swarm review {reviewId} state", ex);
            return false;
        }
    }
    
    public async Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            var body = new Dictionary<string, object>
            {
                ["vote"] = vote
            };
            if (version.HasValue)
            {
                body["version"] = version.Value;
            }

            var json = JsonSerializer.Serialize(body, _jsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await SendAsync(HttpMethod.Post, $"reviews/{reviewId}/vote", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error("Failed to vote on Swarm review {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return false;
            }

            _statusCache.Clear();
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error voting on Swarm review {ReviewId}", reviewId);
            return false;
        }
    }

    public void OpenReviewInBrowser(int reviewId)
    {
        if (!IsConfigured) return;
        
        var url = $"{ServerUrl!.TrimEnd('/')}/reviews/{reviewId}";
        OpenUrl(url);
    }
    
    public void OpenChangeInBrowser(string changeId)
    {
        if (!IsConfigured) return;
        
        var url = $"{ServerUrl!.TrimEnd('/')}/changes/{changeId}";
        OpenUrl(url);
    }

    public void OpenFileInBrowser(string depotPath)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(depotPath))
        {
            return;
        }

        string normalizedDepotPath = depotPath.Trim().TrimStart('/');
        if (string.IsNullOrWhiteSpace(normalizedDepotPath))
        {
            return;
        }

        string encodedPath = string.Join(
            "/",
            normalizedDepotPath
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(Uri.EscapeDataString));

        string url = $"{ServerUrl!.TrimEnd('/')}/files/{encodedPath}";
        OpenUrl(url);
    }
    
    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to open URL {url}", ex);
            _notificationService.NotifyError($"Failed to open browser: {ex.Message}");
        }
    }
    
    public async Task<List<string>> GetProjectsAsync()
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return new List<string>();
        
        try
        {
            var response = await SendAsync(HttpMethod.Get, "projects").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return new List<string>();
            
            var json = await response.Content.ReadAsStringAsync();
            var projectsResponse = JsonSerializer.Deserialize<SwarmProjectsResponse>(json, _jsonOptions);
            
            return projectsResponse?.Projects?.Select(p => p.Id).ToList() ?? new List<string>();
        }
        catch (Exception ex)
        {
            _logger.Error("Error getting Swarm projects", ex);
            return new List<string>();
        }
    }
    
    public async Task<List<string>> GetGroupsAsync()
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return new List<string>();
        
        try
        {
            var response = await SendAsync(HttpMethod.Get, "groups").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return new List<string>();
            
            var json = await response.Content.ReadAsStringAsync();
            var groupsResponse = JsonSerializer.Deserialize<SwarmGroupsResponse>(json, _jsonOptions);
            
            return groupsResponse?.Groups?.Select(g => g.Id).ToList() ?? new List<string>();
        }
        catch (Exception ex)
        {
            _logger.Error("Error getting Swarm groups", ex);
            return new List<string>();
        }
    }

    // ──────────────────────────────────────────────────────────────
    // Code Review Tool — raw Swarm API operations
    // ──────────────────────────────────────────────────────────────

    public async Task<SwarmReviewListResult> ListReviewsAsync(SwarmReviewListQuery query)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured)
        {
            return new SwarmReviewListResult();
        }

        try
        {
            string requestPath = BuildListReviewsQuery(query);
            HttpResponseMessage response = await SendAsync(HttpMethod.Get, requestPath).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to list Swarm reviews: {StatusCode}", response.StatusCode);
                return new SwarmReviewListResult();
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmReviewDetailListResponse? listResponse = JsonSerializer.Deserialize<SwarmReviewDetailListResponse>(json, _jsonOptions);
            List<SwarmApiReviewDetail> reviews = GetReviewDetailsFromListResponse(listResponse);

            return new SwarmReviewListResult
            {
                Reviews = reviews,
                TotalCount = reviews.Count,
                LastSeen = listResponse?.LastSeen
            };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error listing Swarm reviews");
            return new SwarmReviewListResult();
        }
    }

    public async Task<SwarmApiReviewDetail?> GetReviewDetailAsync(int reviewId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return null;

        try
        {
            HttpResponseMessage response = await SendAsync(HttpMethod.Get, $"reviews/{reviewId}").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review detail {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return null;
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            _logger.Debug("Swarm review detail raw JSON for {ReviewId} (len={Length})", reviewId, json.Length);

            // Swarm returns: {"error":null,"data":{"reviews":[{...}]}}
            SwarmReviewDetailResponse? envelope = JsonSerializer.Deserialize<SwarmReviewDetailResponse>(json, _jsonOptions);

            if (envelope?.Error != null)
            {
                _logger.Warning("Swarm returned error for review {ReviewId}: {Error}", reviewId, envelope.Error);
                return null;
            }

            SwarmApiReviewDetail? result = envelope?.Data?.Reviews?.FirstOrDefault();
            if (result == null)
            {
                _logger.Warning("Swarm review detail deserialization returned null for {ReviewId}. " +
                    "Envelope null={EnvelopeNull}, Data null={DataNull}, Reviews null={ReviewsNull}",
                    reviewId,
                    envelope == null,
                    envelope?.Data == null,
                    envelope?.Data?.Reviews == null);
            }
            return result;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review detail {ReviewId}", reviewId);
            return null;
        }
    }

    public async Task<SwarmFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return new SwarmFilesResult();

        try
        {
            var sb = new StringBuilder($"reviews/{reviewId}/files");
            bool hasParam = false;
            if (fromVersion.HasValue)
            {
                sb.Append(hasParam ? '&' : '?');
                sb.Append($"from={fromVersion.Value}");
                hasParam = true;
            }
            if (toVersion.HasValue)
            {
                sb.Append(hasParam ? '&' : '?');
                sb.Append($"to={toVersion.Value}");
            }

            HttpResponseMessage response = await SendAsync(HttpMethod.Get, sb.ToString()).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review files {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return new SwarmFilesResult();
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmFilesResponse? filesResponse = JsonSerializer.Deserialize<SwarmFilesResponse>(json, _jsonOptions);
            SwarmApiFileEntry[] files = filesResponse?.Data?.Files ?? filesResponse?.Files ?? [];

            return new SwarmFilesResult
            {
                Files = files,
                Limited = filesResponse?.Data?.Limited ?? filesResponse?.Limited ?? false
            };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review files {ReviewId}", reviewId);
            return new SwarmFilesResult();
        }
    }

    public async Task<List<string>> GetReviewFileReadByAsync(int reviewId)
    {
        IReadOnlyList<SwarmFileReadState> states = await GetReviewFileReadStatesAsync(reviewId).ConfigureAwait(false);
        string? user = _perforceService.User;
        if (string.IsNullOrWhiteSpace(user))
        {
            return new List<string>();
        }

        return states
            .Where(state => state.ReadBy?.ContainsKey(user) == true)
            .Select(state => state.DepotFile)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Cast<string>()
            .ToList();
    }

    public async Task<IReadOnlyList<SwarmFileReadState>> GetReviewFileReadStatesAsync(int reviewId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return [];

        try
        {
            HttpResponseMessage response = await SendAsync(HttpMethod.Get, $"reviews/{reviewId}/files/readby").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review file readby {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return [];
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var readByResponse = JsonSerializer.Deserialize<SwarmFileReadByResponse>(json, _jsonOptions);
            return readByResponse?.Data?.FilesInfo ?? readByResponse?.FilesInfo ?? [];
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review file readby {ReviewId}", reviewId);
            return [];
        }
    }

    public Task<bool> MarkReviewFileReadAsync(int reviewId, string depotFile, int version, string digest) =>
        SetReviewFileReadStateAsync(reviewId, "read", depotFile, version, digest);
    

    public Task<bool> MarkReviewFileUnreadAsync(int reviewId, string depotFile, int version, string digest) =>    
        SetReviewFileReadStateAsync(reviewId, "unread", depotFile, version, digest);
    

    private async Task<bool> SetReviewFileReadStateAsync(
        int reviewId,
        string state,
        string depotFile,
        int version,
        string digest)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            var body = new
            {
                version,
                depotFile,
                digest
            };
            string jsonPayload = JsonSerializer.Serialize(body, _jsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"reviews/{reviewId}/files/{state}", content).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return true;
            }

            _logger.Warning(
                "Failed to mark Swarm review file {State} {ReviewId} {DepotFile}: {StatusCode}",
                state,
                reviewId,
                depotFile,
                response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error marking Swarm review file {State} {ReviewId} {DepotFile}", state, reviewId, depotFile);
            return false;
        }
    }

    public async Task<List<SwarmApiActivity>> GetReviewActivityAsync(int reviewId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return new List<SwarmApiActivity>();

        try
        {
            HttpResponseMessage response = await SendAsync(HttpMethod.Get, $"reviews/{reviewId}/activity").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review activity {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return new List<SwarmApiActivity>();
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmActivityResponse? activityResponse = JsonSerializer.Deserialize<SwarmActivityResponse>(json, _jsonOptions);
            SwarmApiActivity[] activities = activityResponse?.Data?.Activity ?? activityResponse?.Activity ?? [];
            return activities.ToList();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review activity {ReviewId}", reviewId);
            return new List<SwarmApiActivity>();
        }
    }

    public async Task<List<SwarmApiComment>> GetReviewCommentsAsync(int reviewId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return new List<SwarmApiComment>();

        string json;
        try
        {
            HttpResponseMessage response = await SendAsync(HttpMethod.Get, $"comments/reviews/{reviewId}").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review comments {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return new List<SwarmApiComment>();
            }

            json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmCommentsResponse? commentsResponse = JsonSerializer.Deserialize<SwarmCommentsResponse>(json, _jsonOptions);
            SwarmApiComment[] comments = commentsResponse?.Data?.Comments ?? commentsResponse?.Comments ?? [];
            return comments.ToList();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review comments {ReviewId}", reviewId);
            return new List<SwarmApiComment>();
        }
    }

    public async Task<SwarmApiComment?> PostReviewCommentAsync(int reviewId, SwarmPostCommentRequest request)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return null;

        try
        {
            var body = new Dictionary<string, object?>
            {
                ["body"] = request.Body,
                ["taskState"] = request.TaskState ?? "comment",
                ["attachments"] = Array.Empty<object>()
            };

            var context = new Dictionary<string, object?>();
            if (request.File != null) context["file"] = request.File;
            if (request.File != null) context["type"] = "text";
            if (request.Version.HasValue) context["version"] = request.Version.Value;
            if (request.LeftLine.HasValue) context["leftLine"] = request.LeftLine.Value;
            if (request.RightLine.HasValue) context["rightLine"] = request.RightLine.Value;
            if (request.LeftLine.HasValue && !request.RightLine.HasValue) context["rightLine"] = null;
            if (request.RightLine.HasValue && !request.LeftLine.HasValue) context["leftLine"] = null;
            if (request.StartLine.HasValue) context["startLine"] = request.StartLine.Value;
            if (request.EndLine.HasValue) context["endLine"] = request.EndLine.Value;
            if (request.Content != null) context["content"] = request.Content;
            if (context.Count > 0) body["context"] = context;

            string jsonPayload = JsonSerializer.Serialize(body, _jsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            string endpoint = request.Notify == null
                ? $"comments/reviews/{reviewId}"
                : $"comments/reviews/{reviewId}?notify={Uri.EscapeDataString(request.Notify)}";
            HttpResponseMessage response = await SendAsync(HttpMethod.Post, endpoint, content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                string error = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                _logger.Error("Failed to post Swarm comment on review {ReviewId}: {StatusCode} - {Error}", reviewId, response.StatusCode, error);
                return null;
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var commentResponse = JsonSerializer.Deserialize<SwarmSingleCommentResponse>(json, _jsonOptions);
            return commentResponse?.Data?.Comments?.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error posting Swarm comment on review {ReviewId}", reviewId);
            return null;
        }
    }

    public async Task<SwarmApiComment?> ReplyToCommentAsync(int reviewId, int parentCommentId, string body)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return null;

        try
        {
            var requestBody = new Dictionary<string, object>
            {
                ["body"] = body,
                ["taskState"] = "comment",
                ["context"] = new Dictionary<string, object> { ["comment"] = parentCommentId }
            };

            string jsonPayload = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"comments/reviews/{reviewId}?notify=delayed", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error("Failed to reply to Swarm comment {CommentId} on review {ReviewId}: {StatusCode}", parentCommentId, reviewId, response.StatusCode);
                return null;
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var commentResponse = JsonSerializer.Deserialize<SwarmSingleCommentResponse>(json, _jsonOptions);
            return commentResponse?.Data?.Comments?.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error replying to Swarm comment {CommentId} on review {ReviewId}", parentCommentId, reviewId);
            return null;
        }
    }

    public async Task<bool> EditCommentAsync(int commentId, string? body, string? taskState = null)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object>();
            if (body != null) requestBody["body"] = body;
            if (taskState != null) requestBody["taskState"] = taskState;

            string jsonPayload = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"comments/{commentId}/edit", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error("Failed to edit Swarm comment {CommentId}: {StatusCode}", commentId, response.StatusCode);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error editing Swarm comment {CommentId}", commentId);
            return false;
        }
    }

    public async Task<bool> DeleteCommentAsync(int commentId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            HttpResponseMessage response = await SendAsync(HttpMethod.Delete, $"comments/{commentId}").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error("Failed to delete Swarm comment {CommentId}: {StatusCode}", commentId, response.StatusCode);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error deleting Swarm comment {CommentId}", commentId);
            return false;
        }
    }

    public async Task<bool> AddCommentReactionAsync(int commentId, string emoji, string username)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object>
            {
                ["reactions"] = new Dictionary<string, string> { [emoji] = username }
            };
            string jsonPayload = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"comments/{commentId}/addReaction", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error("Failed to add {Emoji} reaction to comment {CommentId}: {StatusCode}", emoji, commentId, response.StatusCode);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error adding {Emoji} reaction to comment {CommentId}", emoji, commentId);
            return false;
        }
    }

    public async Task<bool> RemoveCommentReactionAsync(int commentId, string emoji, string username)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object>
            {
                ["reactions"] = new Dictionary<string, string> { [emoji] = username }
            };
            string jsonPayload = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await SendAsync(HttpMethod.Delete, $"comments/{commentId}/removeReaction", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error("Failed to remove {Emoji} reaction from comment {CommentId}: {StatusCode}", emoji, commentId, response.StatusCode);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error removing {Emoji} reaction from comment {CommentId}", emoji, commentId);
            return false;
        }
    }

    public async Task<List<SwarmApiTransition>> GetReviewTransitionsAsync(int reviewId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return new List<SwarmApiTransition>();

        try
        {
            HttpResponseMessage response = await SendAsync(HttpMethod.Get, $"reviews/{reviewId}/transitions").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review transitions {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return new List<SwarmApiTransition>();
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmTransitionsResponse? transitionsResponse = JsonSerializer.Deserialize<SwarmTransitionsResponse>(json, _jsonOptions);
            Dictionary<string, string>? transDict = transitionsResponse?.Data?.Transitions ?? transitionsResponse?.Transitions;
            if (transDict == null || transDict.Count == 0)
                return new List<SwarmApiTransition>();

            return transDict.Select(kvp => new SwarmApiTransition { State = kvp.Key, Label = kvp.Value }).ToList();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review transitions {ReviewId}", reviewId);
            return new List<SwarmApiTransition>();
        }
    }

    public async Task<bool> UpdateReviewDescriptionAsync(int reviewId, string description)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object> { ["description"] = description };
            string jsonPayload = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await SendAsync(HttpMethod.Put, $"reviews/{reviewId}/description", content).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error updating Swarm review description {ReviewId}", reviewId);
            return false;
        }
    }

    public async Task<bool> UpdateReviewParticipantsAsync(int reviewId, List<string> addUsers, List<string>? removeUsers = null, bool required = false)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            bool success = true;

            if (addUsers.Count > 0)
            {
                var addBody = new Dictionary<string, object>
                {
                    ["reviewers"] = addUsers,
                    ["required"] = required
                };
                string addJson = JsonSerializer.Serialize(addBody, _jsonOptions);
                var addContent = new StringContent(addJson, Encoding.UTF8, "application/json");
                HttpResponseMessage addResponse = await SendAsync(HttpMethod.Put, $"reviews/{reviewId}/participants", addContent).ConfigureAwait(false);
                success = addResponse.IsSuccessStatusCode;
            }

            if (removeUsers != null && removeUsers.Count > 0 && success)
            {
                foreach (string user in removeUsers)
                {
                    string encodedUser = Uri.EscapeDataString(user);
                    HttpResponseMessage removeResponse = await SendAsync(HttpMethod.Delete, $"reviews/{reviewId}/participants/{encodedUser}").ConfigureAwait(false);
                    if (!removeResponse.IsSuccessStatusCode)
                    {
                        _logger.Warning("Failed to remove participant {User} from review {ReviewId}", user, reviewId);
                        success = false;
                    }
                }
            }

            return success;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error updating Swarm review participants {ReviewId}", reviewId);
            return false;
        }
    }

    public async Task<bool> AppendChangeToReviewAsync(int reviewId, string changeId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object> { ["change"] = changeId };
            string jsonPayload = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"reviews/{reviewId}/appendchange", content).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error appending change to Swarm review {ReviewId}", reviewId);
            return false;
        }
    }

    public async Task<bool> ReplaceReviewChangeAsync(int reviewId, string changeId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object> { ["change"] = changeId };
            string jsonPayload = JsonSerializer.Serialize(requestBody, _jsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"reviews/{reviewId}/replacewithchange", content).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error replacing change on Swarm review {ReviewId}", reviewId);
            return false;
        }
    }

    public async Task<bool> JoinReviewAsync(int reviewId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            HttpResponseMessage response = await SendAsync(HttpMethod.Post, $"reviews/{reviewId}/join").ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error joining Swarm review {ReviewId}", reviewId);
            return false;
        }
    }

    public async Task<bool> LeaveReviewAsync(int reviewId)
    {
        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured) return false;

        try
        {
            HttpResponseMessage response = await SendAsync(HttpMethod.Delete, $"reviews/{reviewId}/leave").ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error leaving Swarm review {ReviewId}", reviewId);
            return false;
        }
    }

    // ──────────────────────────────────────────────────────────────
    // Code Review Tool — internal helpers and DTOs
    // ──────────────────────────────────────────────────────────────

    private static string BuildListReviewsQuery(SwarmReviewListQuery query)
    {
        var sb = new StringBuilder("reviews?");
        bool first = true;

        void Append(string key, string value)
        {
            if (!first) sb.Append('&');
            sb.Append(key).Append('=').Append(Uri.EscapeDataString(value));
            first = false;
        }

        if (!string.IsNullOrWhiteSpace(query.Author))
        {
            Append("keywords", query.Author);
            Append("keywordsFields[]", "author");
        }

        if (!string.IsNullOrWhiteSpace(query.HasReviewer))
        {
            Append("hasReviewer", query.HasReviewer);
        }

        if (query.States is { Count: > 0 })
        {
            foreach (string state in query.States)
            {
                Append("state[]", state);
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Keywords) && string.IsNullOrWhiteSpace(query.Author))
        {
            Append("keywords", query.Keywords);
            if (query.KeywordsFields is { Count: > 0 })
            {
                foreach (string field in query.KeywordsFields)
                {
                    Append("keywordsFields[]", field);
                }
            }
        }

        if (query.Projects is { Count: > 0 })
        {
            foreach (string project in query.Projects)
            {
                Append("project[]", project);
            }
        }

        if (query.Max.HasValue)
        {
            Append("max", query.Max.Value.ToString());
        }

        if (query.After.HasValue)
        {
            Append("after", query.After.Value.ToString());
        }

        if (query.Metadata)
        {
            Append("metadata", "true");
            Append("fields[]", "metadata");
        }

        // Participant filter: use keywords + keywordsFields=participants
        // Only if Author keyword is not already set (they share the keywords param)
        if (!string.IsNullOrWhiteSpace(query.Participant) && string.IsNullOrWhiteSpace(query.Author))
        {
            Append("keywords", query.Participant);
            Append("keywordsFields[]", "participants");
        }

        if (query.Fields is { Count: > 0 })
        {
            foreach (string field in query.Fields)
            {
                Append("fields[]", field);
            }
        }

        return sb.ToString();
    }

    private static List<SwarmApiReviewDetail> GetReviewDetailsFromListResponse(SwarmReviewDetailListResponse? response)
    {
        if (response?.Data?.Reviews != null)
        {
            return response.Data.Reviews;
        }

        if (response?.Reviews != null)
        {
            return response.Reviews;
        }

        return new List<SwarmApiReviewDetail>();
    }

    private class SwarmReviewDetailListResponse
    {
        public List<SwarmApiReviewDetail>? Reviews { get; set; }
        public SwarmReviewDetailListDataEnvelope? Data { get; set; }
        public int? LastSeen { get; set; }
    }

    private class SwarmReviewDetailListDataEnvelope
    {
        public List<SwarmApiReviewDetail>? Reviews { get; set; }
    }

    private class SwarmSingleCommentResponse
    {
        public SwarmSingleCommentDataEnvelope? Data { get; set; }
    }

    private class SwarmSingleCommentDataEnvelope
    {
        public IReadOnlyList<SwarmApiComment>? Comments { get; set; }
    }

    private class SwarmFileReadByResponse
    {
        public string[]? ReadBy { get; set; }
        public SwarmFileReadByDataEnvelope? Data { get; set; }
        public IReadOnlyList<SwarmFileReadState>? FilesInfo { get; set; }
    }

    private class SwarmFileReadByDataEnvelope
    {
        public IReadOnlyList<SwarmFileReadState>? FilesInfo { get; set; }
    }

    private async Task<SwarmReviewStatus?> GetReviewStatusForChangeInternalAsync(string changeId)
    {
        try
        {
            string requestPath = BuildReviewsForChangeQuery(changeId, statusOnly: true);
            var response = await SendAsync(HttpMethod.Get, requestPath).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review status for change {ChangeId}: {StatusCode}", changeId, response.StatusCode);
                _statusCache[changeId] = (null, DateTime.UtcNow.Add(_cacheExpiration));
                return null;
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmReviewsResponse? reviewsResponse = JsonSerializer.Deserialize<SwarmReviewsResponse>(json, _jsonOptions);
            List<SwarmApiReview> reviews = GetReviewsFromResponse(reviewsResponse);
            if (reviews.Count == 0)
            {
                _statusCache[changeId] = (null, DateTime.UtcNow.Add(_cacheExpiration));
                return null;
            }

            SwarmApiReview? latestReview = reviews
                .OrderByDescending(review => review.Updated ?? review.Created)
                .FirstOrDefault();
            if (latestReview == null)
            {
                _statusCache[changeId] = (null, DateTime.UtcNow.Add(_cacheExpiration));
                return null;
            }

            SwarmReviewStatus status = ConvertToSwarmReviewStatus(latestReview);
            _statusCache[changeId] = (status, DateTime.UtcNow.Add(_cacheExpiration));
            return status;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review status for change {ChangeId}", changeId);
            _statusCache[changeId] = (null, DateTime.UtcNow.Add(_cacheExpiration));
            return null;
        }
    }

    private static string BuildReviewsForChangeQuery(string changeId, bool statusOnly)
    {
        string encodedChangeId = Uri.EscapeDataString(changeId);
        var queryBuilder = new StringBuilder($"reviews?keywordsFields[]=changes&keywords={encodedChangeId}");
        if (!statusOnly)
        {
            return queryBuilder.ToString();
        }

        // Ask only for fields needed by review status.
        queryBuilder.Append("&fields[]=id");
        queryBuilder.Append("&fields[]=state");
        queryBuilder.Append("&fields[]=votes");
        queryBuilder.Append("&fields[]=comments");
        queryBuilder.Append("&fields[]=testStatus");
        queryBuilder.Append("&fields[]=updated");
        queryBuilder.Append("&fields[]=created");
        queryBuilder.Append("&fields[]=changes");

        return queryBuilder.ToString();
    }

    private static List<SwarmApiReview> GetReviewsFromResponse(SwarmReviewsResponse? response)
    {
        // Query response: {"data": {"reviews": [...]}}
        if (response?.Data?.Reviews != null)
        {
            return response.Data.Reviews;
        }

        // Legacy/fallback: root-level "reviews" array
        if (response?.Reviews != null)
        {
            return response.Reviews;
        }

        return new List<SwarmApiReview>();
    }

    private static SwarmApiReview? GetReviewFromResponse(SwarmReviewResponse? response)
    {
        // Create/update response: {"data": {"review": [...]}}
        if (response?.Data?.Review != null && response.Data.Review.Count > 0)
        {
            return response.Data.Review[0];
        }

        return null;
    }

    private SwarmReviewStatus ConvertToSwarmReviewStatus(SwarmApiReview apiReview)
    {
        return new SwarmReviewStatus
        {
            ReviewId = apiReview.Id,
            State = ParseReviewState(apiReview.State),
            VotesUp = apiReview.Votes?.Up ?? 0,
            VotesDown = apiReview.Votes?.Down ?? 0,
            CommentsCount = apiReview.Comments?.Count ?? 0,
            TestsPassing = apiReview.TestStatus == "pass",
            LastUpdated = DateTimeOffset.FromUnixTimeSeconds(apiReview.Updated ?? apiReview.Created).DateTime
        };
    }
    
    private SwarmReviewState ParseReviewState(string? state)
    {
        return state?.ToLower() switch
        {
            "draft" => SwarmReviewState.Draft,
            "needsreview" => SwarmReviewState.NeedsReview,
            "needsrevision" => SwarmReviewState.NeedsRevision,
            "approved" => SwarmReviewState.Approved,
            "rejected" => SwarmReviewState.Rejected,
            "archived" => SwarmReviewState.Archived,
            "dead" => SwarmReviewState.Dead,
            _ => SwarmReviewState.NeedsReview
        };
    }
    
    private SwarmReview ConvertToSwarmReview(SwarmApiReview apiReview)
    {
        return new SwarmReview
        {
            Id = apiReview.Id,
            Author = apiReview.Author ?? string.Empty,
            Description = apiReview.Description ?? string.Empty,
            State = ParseReviewState(apiReview.State),
            CreatedDate = DateTimeOffset.FromUnixTimeSeconds(apiReview.Created).DateTime,
            UpdatedDate = DateTimeOffset.FromUnixTimeSeconds(apiReview.Updated ?? apiReview.Created).DateTime,
            Changes = apiReview.Changes ?? new List<int>(),
            CommentsCount = apiReview.Comments?.Count ?? 0,
            VotesUp = apiReview.Votes?.Up ?? 0,
            VotesDown = apiReview.Votes?.Down ?? 0,
            TestStatus = apiReview.TestStatus == "pass",
            TestDetails = ConvertDetailValue(apiReview.TestDetails),
            DeployStatus = apiReview.DeployStatus ?? string.Empty,
            Projects = apiReview.Projects?.Keys.ToList() ?? new List<string>(),
            Groups = apiReview.Groups ?? new List<string>(),
            Participants = ConvertParticipants(apiReview.Participants, apiReview.ParticipantsData, apiReview.Author)
        };
    }
    
    private static string ConvertDetailValue(JsonElement? detail)
    {
        if (detail == null)
        {
            return string.Empty;
        }

        JsonElement element = detail.Value;
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? string.Empty,
            JsonValueKind.Array => string.Join(
                Environment.NewLine,
                element.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String ? item.GetString() : item.ToString())),
            JsonValueKind.Null => string.Empty,
            JsonValueKind.Undefined => string.Empty,
            _ => element.ToString()
        };
    }

    private List<SwarmReviewParticipant> ConvertParticipants(
        List<string>? participants,
        Dictionary<string, JsonElement>? participantsData,
        string? author)
    {
        var userNames = new HashSet<string>(StringComparer.Ordinal);
        if (participants != null)
        {
            foreach (string participant in participants)
            {
                if (!string.IsNullOrWhiteSpace(participant))
                {
                    userNames.Add(participant);
                }
            }
        }

        if (participantsData != null)
        {
            foreach (string participant in participantsData.Keys)
            {
                if (!string.IsNullOrWhiteSpace(participant))
                {
                    userNames.Add(participant);
                }
            }
        }
        
        return userNames.Select(userName =>
        {
            SwarmApiParticipantDetail? participantData = null;
            if (participantsData != null && participantsData.TryGetValue(userName, out JsonElement rawElement))
            {
                participantData = SwarmApiParticipantDetail.FromJsonElement(rawElement);
            }
            bool isRequired = IsRequiredParticipant(participantData?.Required);
            SwarmVote vote = ParseParticipantVote(participantData?.Vote);

            return new SwarmReviewParticipant
            {
                User = userName,
                Role = string.Equals(userName, author, StringComparison.Ordinal)
                    ? SwarmParticipantRole.Author
                    : isRequired
                        ? SwarmParticipantRole.RequiredReviewer
                        : SwarmParticipantRole.Reviewer,
                Vote = vote,
                Required = isRequired
            };
        }).ToList();
    }

    private static bool IsRequiredParticipant(JsonElement? requiredElement)
    {
        if (requiredElement == null)
        {
            return false;
        }

        JsonElement value = requiredElement.Value;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => value.GetString() switch
            {
                "1" => true,
                string s when bool.TryParse(s, out bool parsed) => parsed,
                _ => false
            },
            JsonValueKind.Number => value.TryGetInt32(out int numberValue) && numberValue != 0,
            _ => false
        };
    }

    private static SwarmVote ParseParticipantVote(JsonElement? voteElement)
    {
        if (voteElement == null || voteElement.Value.ValueKind != JsonValueKind.Object)
        {
            return SwarmVote.None;
        }

        JsonElement voteObject = voteElement.Value;
        if (!voteObject.TryGetProperty("value", out JsonElement valueElement))
        {
            return SwarmVote.None;
        }

        if (!valueElement.TryGetInt32(out int numericVote))
        {
            return SwarmVote.None;
        }

        if (numericVote > 0)
        {
            return SwarmVote.Up;
        }

        if (numericVote < 0)
        {
            return SwarmVote.Down;
        }

        return SwarmVote.None;
    }

    // ──────────────────────────────────────────────────────────────
    // User / Avatar operations
    // ──────────────────────────────────────────────────────────────

    public async Task<SwarmUserInfo?> GetUserInfoAsync(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return null;
        }

        await RefreshConfigurationAsync().ConfigureAwait(false);
        if (!IsConfigured)
        {
            return null;
        }

        try
        {
            string encodedUser = Uri.EscapeDataString(username);
            string requestPath = $"users/{encodedUser}?fields[]=avatar&fields[]=User&fields[]=FullName&fields[]=Email";

            HttpResponseMessage response = await SendAsync(HttpMethod.Get, requestPath).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Debug("Swarm users API returned {StatusCode} for user {Username}", response.StatusCode, username);
                return null;
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmUserInfoResponse? envelope = JsonSerializer.Deserialize<SwarmUserInfoResponse>(json, _jsonOptions);

            // The v11 API returns either { "data": { "users": [ {...} ] } } or { "users": [ {...} ] }
            List<SwarmUserInfo>? users = envelope?.Data?.Users ?? envelope?.Users;
            return users?.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to get Swarm user info for {Username}", username);
            return null;
        }
    }

    // API Response DTOs
    // Query response: {"data": {"reviews": [...]}}
    // Create response: {"data": {"review": [...]}}
    private class SwarmReviewsResponse
    {
        public List<SwarmApiReview>? Reviews { get; set; }
        public SwarmReviewsDataEnvelope? Data { get; set; }
    }
    
    private class SwarmReviewResponse
    {
        public string? Error { get; set; }
        public List<string>? Messages { get; set; }
        public SwarmReviewDataEnvelope? Data { get; set; }
    }

    /// <summary>
    /// Envelope for query responses - uses plural "reviews" key
    /// </summary>
    private class SwarmReviewsDataEnvelope
    {
        public List<SwarmApiReview>? Reviews { get; set; }
    }

    /// <summary>
    /// Envelope for create/update responses - uses singular "review" key
    /// </summary>
    private class SwarmReviewDataEnvelope
    {
        public List<SwarmApiReview>? Review { get; set; }
    }
    
    private class SwarmApiReview
    {
        public int Id { get; set; }
        public string? Author { get; set; }
        public string? Description { get; set; }
        public string? State { get; set; }
        public long Created { get; set; }
        public long? Updated { get; set; }
        public List<int>? Changes { get; set; }
        public SwarmApiComments? Comments { get; set; }
        public SwarmApiVotes? Votes { get; set; }
        public List<string>? Participants { get; set; }
        public Dictionary<string, JsonElement>? ParticipantsData { get; set; }
        public string? TestStatus { get; set; }
        public JsonElement? TestDetails { get; set; }
        public string? DeployStatus { get; set; }
        [JsonConverter(typeof(SwarmProjectsJsonConverter))]
        public Dictionary<string, List<string>>? Projects { get; set; }
        public List<string>? Groups { get; set; }
    }
    
    private class SwarmApiComments
    {
        public int Count { get; set; }
    }
    
    private class SwarmApiVotes
    {
        public int Up { get; set; }
        public int Down { get; set; }
    }
    
    private class SwarmProjectsResponse
    {
        public List<SwarmApiProject>? Projects { get; set; }
    }
    
    private class SwarmApiProject
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }
    
    private class SwarmGroupsResponse
    {
        public List<SwarmApiGroup>? Groups { get; set; }
    }
    
    private class SwarmApiGroup
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    // Users API response DTOs
    // GET api/v11/users/{username}?fields[]=avatar&fields[]=User&fields[]=FullName&fields[]=Email
    // Response: { "data": { "users": [ { "User": "...", "FullName": "...", "Email": "...", "avatar": "..." } ] } }
    private class SwarmUserInfoResponse
    {
        public SwarmUserInfoDataEnvelope? Data { get; set; }
        public List<SwarmUserInfo>? Users { get; set; }
    }

    private class SwarmUserInfoDataEnvelope
    {
        public List<SwarmUserInfo>? Users { get; set; }
    }
}
