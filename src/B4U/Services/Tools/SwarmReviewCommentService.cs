using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using B4U.Models.Swarm;
using B4U.Services.Base;

namespace B4U.Services.Tools;

internal sealed class SwarmReviewCommentService : ISwarmReviewCommentService
{
    private readonly Serilog.ILogger _logger;
    private readonly ISwarmRequestContext _context;

    public SwarmReviewCommentService(Serilog.ILogger logger, ISwarmRequestContext context)
    {
        _logger = logger;
        _context = context;
    }

    public async Task<List<SwarmApiComment>> GetReviewCommentsAsync(int reviewId)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return new List<SwarmApiComment>();

        try
        {
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Get, $"comments/reviews/{reviewId}").ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("Failed to get Swarm review comments {ReviewId}: {StatusCode}", reviewId, response.StatusCode);
                return new List<SwarmApiComment>();
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmCommentsResponse? commentsResponse = JsonSerializer.Deserialize<SwarmCommentsResponse>(json, _context.JsonOptions);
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
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return null;

        try
        {
            var body = new Dictionary<string, object?>
            {
                ["body"] = request.Body,
                ["taskState"] = request.TaskState ?? "comment",
                ["attachments"] = Array.Empty<object>()
            };

            var commentContext = new Dictionary<string, object?>();
            if (request.File != null) commentContext["file"] = request.File;
            if (request.File != null) commentContext["type"] = "text";
            if (request.Version.HasValue) commentContext["version"] = request.Version.Value;
            if (request.LeftLine.HasValue) commentContext["leftLine"] = request.LeftLine.Value;
            if (request.RightLine.HasValue) commentContext["rightLine"] = request.RightLine.Value;
            if (request.LeftLine.HasValue && !request.RightLine.HasValue) commentContext["rightLine"] = null;
            if (request.RightLine.HasValue && !request.LeftLine.HasValue) commentContext["leftLine"] = null;
            if (request.StartLine.HasValue) commentContext["startLine"] = request.StartLine.Value;
            if (request.EndLine.HasValue) commentContext["endLine"] = request.EndLine.Value;
            if (request.Content != null) commentContext["content"] = request.Content;
            if (commentContext.Count > 0) body["context"] = commentContext;

            string jsonPayload = JsonSerializer.Serialize(body, _context.JsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            string endpoint = request.Notify == null
                ? $"comments/reviews/{reviewId}"
                : $"comments/reviews/{reviewId}?notify={Uri.EscapeDataString(request.Notify)}";
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Post, endpoint, content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                string error = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                _logger.Error("Failed to post Swarm comment on review {ReviewId}: {StatusCode} - {Error}", reviewId, response.StatusCode, error);
                return null;
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmSingleCommentResponse? commentResponse = JsonSerializer.Deserialize<SwarmSingleCommentResponse>(json, _context.JsonOptions);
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
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return null;

        try
        {
            var requestBody = new Dictionary<string, object>
            {
                ["body"] = body,
                ["taskState"] = "comment",
                ["context"] = new Dictionary<string, object> { ["comment"] = parentCommentId }
            };

            string jsonPayload = JsonSerializer.Serialize(requestBody, _context.JsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Post, $"comments/reviews/{reviewId}?notify=delayed", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error("Failed to reply to Swarm comment {CommentId} on review {ReviewId}: {StatusCode}", parentCommentId, reviewId, response.StatusCode);
                return null;
            }

            string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            SwarmSingleCommentResponse? commentResponse = JsonSerializer.Deserialize<SwarmSingleCommentResponse>(json, _context.JsonOptions);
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
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object>();
            if (body != null) requestBody["body"] = body;
            if (taskState != null) requestBody["taskState"] = taskState;

            string jsonPayload = JsonSerializer.Serialize(requestBody, _context.JsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Post, $"comments/{commentId}/edit", content).ConfigureAwait(false);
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
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

        try
        {
            HttpResponseMessage response = await _context.SendAsync(HttpMethod.Delete, $"comments/{commentId}").ConfigureAwait(false);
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

    public Task<bool> AddCommentReactionAsync(int commentId, string emoji, string username) =>
        SetCommentReactionAsync(HttpMethod.Post, commentId, emoji, username, "add");

    public Task<bool> RemoveCommentReactionAsync(int commentId, string emoji, string username) =>
        SetCommentReactionAsync(HttpMethod.Delete, commentId, emoji, username, "remove");

    private async Task<bool> SetCommentReactionAsync(HttpMethod method, int commentId, string emoji, string username, string action)
    {
        await _context.RefreshConfigurationAsync().ConfigureAwait(false);
        if (!_context.IsConfigured) return false;

        try
        {
            var requestBody = new Dictionary<string, object>
            {
                ["reactions"] = new Dictionary<string, string> { [emoji] = username }
            };
            string jsonPayload = JsonSerializer.Serialize(requestBody, _context.JsonOptions);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
            string endpoint = action == "add" ? "addReaction" : "removeReaction";

            HttpResponseMessage response = await _context.SendAsync(method, $"comments/{commentId}/{endpoint}", content).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.Error("Failed to {Action} {Emoji} reaction on comment {CommentId}: {StatusCode}", action, emoji, commentId, response.StatusCode);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error changing {Emoji} reaction on comment {CommentId}", emoji, commentId);
            return false;
        }
    }
}
