using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using B4U.Models.Swarm;
using B4U.Services.Base;

namespace B4U.Services.Tools;

internal sealed class SwarmReviewQueryService : ISwarmReviewStatusService, ISwarmReviewQueryService
{
    private readonly Serilog.ILogger _logger;
    private readonly ISwarmRequestContext _context;

    public SwarmReviewQueryService(Serilog.ILogger logger, ISwarmRequestContext context)
    {
        _logger = logger;
        _context = context;
    }

    public async Task<SwarmReviewStatus?> GetReviewStatusForChangeAsync(string changeId)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            return null;
        }

        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured)
        {
            return null;
        }

        return await GetReviewStatusForChangeInternalAsync(changeId.Trim()).ConfigureAwait(false);
    }

    public async Task<List<SwarmReview>> GetReviewsForChangeAsync(string changeId)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return new List<SwarmReview>();

        try
        {
            string requestPath = SwarmResponseHelpers.BuildReviewsForChangeQuery(changeId, statusOnly: false);
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, requestPath).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning($"Failed to get Swarm reviews for change {changeId}: {response.StatusCode}");
                return new List<SwarmReview>();
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmReviewsResponse? reviewsResponse = JsonSerializer.Deserialize<SwarmReviewsResponse>(json, _context.JsonOptions);
            List<SwarmApiReview> reviews = SwarmResponseHelpers.GetReviewsFromResponse(reviewsResponse);
            return reviews.Select(SwarmReviewMapper.ToReview).ToList();
        }
        catch (Exception ex)
        {
            _logger.Error($"Error getting Swarm reviews for change {changeId}", ex);
            return new List<SwarmReview>();
        }
    }

    public async Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesAsync(IEnumerable<string> changeIds)
    {
        string? author = _context.ResolvedAuthUser;
        return await GetReviewStatusesForAuthorAsync(changeIds, author).ConfigureAwait(false);
    }

    public async Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesForAuthorAsync(
        IEnumerable<string> changeIds,
        string? author)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        var result = new Dictionary<string, SwarmReviewStatus?>(StringComparer.Ordinal);

        var requestedChangeIds = changeIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);

        if (!_context.IsConfigured || requestedChangeIds.Count == 0)
        {
            foreach (string changeId in requestedChangeIds)
            {
                result[changeId] = null;
            }

            return result;
        }

        foreach (string changeId in requestedChangeIds)
        {
            result[changeId] = null;
        }

        if (!string.IsNullOrWhiteSpace(author))
        {
            try
            {
                List<SwarmApiReview> authorReviews = await GetReviewsByAuthorInternalAsync(author).ConfigureAwait(false);

                foreach (SwarmApiReview review in authorReviews)
                {
                    if (review.Changes == null) continue;

                    foreach (int changeNum in review.Changes)
                    {
                        string changeId = changeNum.ToString();
                        if (!requestedChangeIds.Contains(changeId)) continue;

                        if (result.TryGetValue(changeId, out SwarmReviewStatus? existing) && existing != null)
                        {
                            DateTime existingUpdated = existing.LastUpdated;
                            DateTime reviewUpdated = DateTimeOffset.FromUnixTimeSeconds(review.Updated ?? review.Created).DateTime;
                            if (reviewUpdated <= existingUpdated) continue;
                        }

                        result[changeId] = SwarmReviewMapper.ToReviewStatus(review);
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
            }
        }

        List<string> missingChangeIds = result.Where(kvp => kvp.Value == null).Select(kvp => kvp.Key).ToList();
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

    public async Task<SwarmReviewListResult> ListReviewsAsync(SwarmReviewListQuery query)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured)
        {
            return new SwarmReviewListResult();
        }

        try
        {
            string requestPath = SwarmResponseHelpers.BuildListReviewsQuery(query);
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, requestPath).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to list Swarm reviews: {StatusCode}", response.StatusCode);
                return new SwarmReviewListResult();
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmReviewDetailListResponse? listResponse = JsonSerializer.Deserialize<SwarmReviewDetailListResponse>(json, _context.JsonOptions);
            List<SwarmApiReviewDetail> reviews = SwarmResponseHelpers.GetReviewDetailsFromListResponse(listResponse);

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
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return null;

        try
        {
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, $"reviews/{reviewId}").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review detail {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return null;
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            _logger.Debug("Swarm review detail raw JSON for {ReviewId} (len={Length})", reviewId, json.Length);
            SwarmReviewDetailResponse? envelope = JsonSerializer.Deserialize<SwarmReviewDetailResponse>(json, _context.JsonOptions);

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

    public async Task<List<SwarmApiActivity>> GetReviewActivityAsync(int reviewId)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return new List<SwarmApiActivity>();

        try
        {
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, $"reviews/{reviewId}/activity").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review activity {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return new List<SwarmApiActivity>();
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmActivityResponse? activityResponse = JsonSerializer.Deserialize<SwarmActivityResponse>(json, _context.JsonOptions);
            SwarmApiActivity[] activities = activityResponse?.Data?.Activity ?? activityResponse?.Activity ?? [];
            return activities.ToList();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review activity {ReviewId}", reviewId);
            return new List<SwarmApiActivity>();
        }
    }

    public async Task<List<SwarmApiTransition>> GetReviewTransitionsAsync(int reviewId)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return new List<SwarmApiTransition>();

        try
        {
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, $"reviews/{reviewId}/transitions").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review transitions {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return new List<SwarmApiTransition>();
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmTransitionsResponse? transitionsResponse = JsonSerializer.Deserialize<SwarmTransitionsResponse>(json, _context.JsonOptions);
            Dictionary<string, string>? transDict = transitionsResponse?.Data?.Transitions ?? transitionsResponse?.Transitions;
            if (transDict == null || transDict.Count == 0)
            {
                return new List<SwarmApiTransition>();
            }

            return transDict.Select(kvp => new SwarmApiTransition { State = kvp.Key, Label = kvp.Value }).ToList();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review transitions {ReviewId}", reviewId);
            return new List<SwarmApiTransition>();
        }
    }

    private async Task<List<SwarmApiReview>> GetReviewsByAuthorInternalAsync(string author)
    {
        string encodedAuthor = Uri.EscapeDataString(author);
        string requestPath = $"reviews?keywords={encodedAuthor}&keywordsFields[]=author";
        requestPath += "&fields[]=id";
        requestPath += "&fields[]=state";
        requestPath += "&fields[]=votes";
        requestPath += "&fields[]=comments";
        requestPath += "&fields[]=testStatus";
        requestPath += "&fields[]=updated";
        requestPath += "&fields[]=created";
        requestPath += "&fields[]=changes";

        HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, requestPath).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            _logger.Warning("Failed to get Swarm reviews for author {Author}: {StatusCode}", author, response.StatusCode);
            return new List<SwarmApiReview>();
        }

        string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        SwarmReviewsResponse? reviewsResponse = JsonSerializer.Deserialize<SwarmReviewsResponse>(json, _context.JsonOptions);
        return SwarmResponseHelpers.GetReviewsFromResponse(reviewsResponse);
    }

    private async Task<SwarmReviewStatus?> GetReviewStatusForChangeInternalAsync(string changeId)
    {
        try
        {
            string requestPath = SwarmResponseHelpers.BuildReviewsForChangeQuery(changeId, statusOnly: true);
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, requestPath).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review status for change {ChangeId}: {StatusCode}", changeId, response.StatusCode);
                _context.StatusCache[changeId] = (null, DateTime.UtcNow.Add(_context.CacheExpiration));
                return null;
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmReviewsResponse? reviewsResponse = JsonSerializer.Deserialize<SwarmReviewsResponse>(json, _context.JsonOptions);
            List<SwarmApiReview> reviews = SwarmResponseHelpers.GetReviewsFromResponse(reviewsResponse);
            if (reviews.Count == 0)
            {
                _context.StatusCache[changeId] = (null, DateTime.UtcNow.Add(_context.CacheExpiration));
                return null;
            }

            SwarmApiReview? latestReview = reviews
                .OrderByDescending(review => review.Updated ?? review.Created)
                .FirstOrDefault();
            if (latestReview == null)
            {
                _context.StatusCache[changeId] = (null, DateTime.UtcNow.Add(_context.CacheExpiration));
                return null;
            }

            SwarmReviewStatus status = SwarmReviewMapper.ToReviewStatus(latestReview);
            _context.StatusCache[changeId] = (status, DateTime.UtcNow.Add(_context.CacheExpiration));
            return status;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error getting Swarm review status for change {ChangeId}", changeId);
            _context.StatusCache[changeId] = (null, DateTime.UtcNow.Add(_context.CacheExpiration));
            return null;
        }
    }
}
