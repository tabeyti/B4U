using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using B4U.Models.Swarm;
using B4U.Services.Base;

namespace B4U.Services.Tools;

internal sealed class SwarmReviewMutationService : ISwarmReviewMutationService
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly ISwarmRequestContext _context;

    public SwarmReviewMutationService(
        Serilog.ILogger logger,
        INotificationService notificationService,
        ISwarmRequestContext context)
    {
        _logger = logger;
        _notificationService = notificationService;
        _context = context;
    }

    public async Task<SwarmReview?> CreateReviewAsync(string changeId, string description, List<string>? reviewers = null)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured)
        {
            await _notificationService.NotifyWarning("Swarm is not configured").ConfigureAwait(false);
            return null;
        }

        try
        {
            var requestBody = new
            {
                change = changeId,
                description,
                reviewers = reviewers ?? new List<string>()
            };

            string json = JsonSerializer.Serialize(requestBody, _context.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Post, "reviews", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                string error = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                _logger.Error($"Failed to create Swarm review: {response.StatusCode} - {error}");
                await _notificationService.NotifyError($"Failed to create review: {response.StatusCode}").ConfigureAwait(false);
                return null;
            }

            string responseJson = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmReviewResponse? reviewResponse = JsonSerializer.Deserialize<SwarmReviewResponse>(responseJson, _context.JsonOptions);
            SwarmApiReview? createdReview = SwarmResponseHelpers.GetReviewFromResponse(reviewResponse);

            _context.StatusCache.TryRemove(changeId, out _);
            await _notificationService.NotifySuccess($"Review #{createdReview?.Id} created successfully").ConfigureAwait(false);

            return createdReview != null ? SwarmReviewMapper.ToReview(createdReview) : null;
        }
        catch (Exception ex)
        {
            _logger.Error($"Error creating Swarm review for change {changeId}", ex);
            await _notificationService.NotifyError($"Error creating review: {ex.Message}").ConfigureAwait(false);
            return null;
        }
    }

    public async Task<SwarmReview?> UpdateReviewAsync(int reviewId, string changeId, string? description = null)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured)
        {
            await _notificationService.NotifyWarning("Swarm is not configured").ConfigureAwait(false);
            return null;
        }

        try
        {
            var requestBody = new Dictionary<string, object> { ["change"] = changeId };
            if (!string.IsNullOrWhiteSpace(description))
            {
                requestBody["description"] = description;
            }

            string json = JsonSerializer.Serialize(requestBody, _context.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Patch, $"reviews/{reviewId}", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                string error = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                _logger.Error($"Failed to update Swarm review {reviewId}: {response.StatusCode} - {error}");
                await _notificationService.NotifyError($"Failed to update review: {response.StatusCode}").ConfigureAwait(false);
                return null;
            }

            string responseJson = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmReviewResponse? reviewResponse = JsonSerializer.Deserialize<SwarmReviewResponse>(responseJson, _context.JsonOptions);
            SwarmApiReview? updatedReview = SwarmResponseHelpers.GetReviewFromResponse(reviewResponse);

            _context.StatusCache.TryRemove(changeId, out _);
            await _notificationService.NotifySuccess($"Review #{reviewId} updated successfully").ConfigureAwait(false);

            return updatedReview != null ? SwarmReviewMapper.ToReview(updatedReview) : null;
        }
        catch (Exception ex)
        {
            _logger.Error($"Error updating Swarm review {reviewId}", ex);
            await _notificationService.NotifyError($"Error updating review: {ex.Message}").ConfigureAwait(false);
            return null;
        }
    }

    public async Task<bool> AddReviewersAsync(int reviewId, List<string> reviewers, bool required = false)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

        try
        {
            var requestBody = new { reviewers, required };
            string json = JsonSerializer.Serialize(requestBody, _context.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Post, $"reviews/{reviewId}/reviewers", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error($"Failed to add reviewers to Swarm review {reviewId}: {response.StatusCode}");
                return false;
            }

            await _notificationService.NotifySuccess($"Reviewers added to review #{reviewId}").ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error($"Error adding reviewers to Swarm review {reviewId}", ex);
            return false;
        }
    }

    public Task<bool> ApproveReviewAsync(int reviewId, string? comment = null) =>
        UpdateReviewStateAsync(reviewId, "approved", comment);

    public Task<bool> RejectReviewAsync(int reviewId) =>
        UpdateReviewStateAsync(reviewId, "rejected");

    public Task<bool> RequestRevisionsAsync(int reviewId, string comment) =>
        UpdateReviewStateAsync(reviewId, "needsRevision", comment);

    public Task<bool> ArchiveReviewAsync(int reviewId) =>
        UpdateReviewStateAsync(reviewId, "archived");

    public async Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

        try
        {
            var body = new Dictionary<string, object> { ["vote"] = vote };
            if (version.HasValue)
            {
                body["version"] = version.Value;
            }

            string json = JsonSerializer.Serialize(body, _context.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Post, $"reviews/{reviewId}/vote", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error("Failed to vote on Swarm review {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return false;
            }

            _context.StatusCache.Clear();
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error voting on Swarm review {ReviewId}", reviewId);
            return false;
        }
    }

    public async Task<bool> UpdateReviewDescriptionAsync(int reviewId, string description)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object> { ["description"] = description };
            string jsonPayload = JsonSerializer.Serialize(requestBody, _context.JsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Put, $"reviews/{reviewId}/description", content).ConfigureAwait(false);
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
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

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
                string addJson = JsonSerializer.Serialize(addBody, _context.JsonOptions);
                var addContent = new StringContent(addJson, Encoding.UTF8, "application/json");
                HttpResponseMessage addResponse = await _context.SendAsync(HttpMethod.Put, $"reviews/{reviewId}/participants", addContent).ConfigureAwait(false);
                success = addResponse.IsSuccessStatusCode;
            }

            if (removeUsers != null && removeUsers.Count > 0 && success)
            {
                foreach (string user in removeUsers)
                {
                    string encodedUser = Uri.EscapeDataString(user);
                    HttpResponseMessage removeResponse = await _context.SendAsync(HttpMethod.Delete, $"reviews/{reviewId}/participants/{encodedUser}").ConfigureAwait(false);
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

    public Task<bool> AppendChangeToReviewAsync(int reviewId, string changeId) =>
        PostChangeMutationAsync(reviewId, changeId, "appendchange", "appending change to");

    public Task<bool> ReplaceReviewChangeAsync(int reviewId, string changeId) =>
        PostChangeMutationAsync(reviewId, changeId, "replacewithchange", "replacing change on");

    public Task<bool> JoinReviewAsync(int reviewId) =>
        SendReviewMutationAsync(HttpMethod.Post, $"reviews/{reviewId}/join", reviewId, "joining");

    public Task<bool> LeaveReviewAsync(int reviewId) =>
        SendReviewMutationAsync(HttpMethod.Delete, $"reviews/{reviewId}/leave", reviewId, "leaving");

    private async Task<bool> UpdateReviewStateAsync(int reviewId, string state, string? comment = null)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object> { ["transition"] = state };
            if (!string.IsNullOrWhiteSpace(comment))
            {
                requestBody["comment"] = comment;
            }

            string json = JsonSerializer.Serialize(requestBody, _context.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Post, $"reviews/{reviewId}/transitions", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error($"Failed to update Swarm review {reviewId} state to {state}: {response.StatusCode}");
                return false;
            }

            _context.StatusCache.Clear();
            await _notificationService.NotifySuccess($"Review #{reviewId} state updated").ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error($"Error updating Swarm review {reviewId} state", ex);
            return false;
        }
    }

    private async Task<bool> PostChangeMutationAsync(int reviewId, string changeId, string endpoint, string operation)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object> { ["change"] = changeId };
            string jsonPayload = JsonSerializer.Serialize(requestBody, _context.JsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Post, $"reviews/{reviewId}/{endpoint}", content).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error {Operation} Swarm review {ReviewId}", operation, reviewId);
            return false;
        }
    }

    private async Task<bool> SendReviewMutationAsync(HttpMethod method, string path, int reviewId, string operation)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

        try
        {
            HttpResponseMessage response = await _context.SendAsync(method, path).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error {Operation} Swarm review {ReviewId}", operation, reviewId);
            return false;
        }
    }
}
