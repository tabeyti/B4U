using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Models.Swarm;
using B4U.Services.Base;

namespace B4U.Services.Tools;

/// <summary>
/// Facade for Helix Swarm API integration.
/// </summary>
public class SwarmService : ISwarmService
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly SwarmRequestContext _context;
    private readonly SwarmReviewQueryService _queries;
    private readonly SwarmReviewMutationService _mutations;
    private readonly SwarmReviewCommentService _comments;
    private readonly SwarmReviewFileService _files;
    private readonly SwarmUserDirectoryService _directory;

    public SwarmService(
        Serilog.ILogger logger,
        INotificationService notificationService,
        AppSettings appSettings,
        ISwarmConfigurationResolver configurationResolver,
        ISwarmApiClient apiClient)
    {
        _logger = logger;
        _notificationService = notificationService;
        _context = new SwarmRequestContext(appSettings, configurationResolver, apiClient);
        _queries = new SwarmReviewQueryService(logger, _context);
        _mutations = new SwarmReviewMutationService(logger, notificationService, _context);
        _comments = new SwarmReviewCommentService(logger, _context);
        _files = new SwarmReviewFileService(logger, _context);
        _directory = new SwarmUserDirectoryService(logger, _context);
    }

    public bool IsConfigured => _context.IsConfigured;

    public string? ServerUrl => _context.ServerUrl;

    public Task ResetForConnectionChangeAsync() =>
        _context.ResetForConnectionChangeAsync();

    public Task RefreshConfigurationAsync() =>
        _context.RefreshConfigurationAsync();

    public Task<SwarmReviewStatus?> GetReviewStatusForChangeAsync(string changeId) =>
        _queries.GetReviewStatusForChangeAsync(changeId);

    public Task<List<SwarmReview>> GetReviewsForChangeAsync(string changeId) =>
        _queries.GetReviewsForChangeAsync(changeId);

    public Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesAsync(IEnumerable<string> changeIds) =>
        _queries.GetReviewStatusesAsync(changeIds);

    public Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesForAuthorAsync(IEnumerable<string> changeIds, string? author) =>
        _queries.GetReviewStatusesForAuthorAsync(changeIds, author);

    public Task<SwarmReview?> CreateReviewAsync(string changeId, string description, List<string>? reviewers = null) =>
        _mutations.CreateReviewAsync(changeId, description, reviewers);

    public Task<SwarmReview?> UpdateReviewAsync(int reviewId, string changeId, string? description = null) =>
        _mutations.UpdateReviewAsync(reviewId, changeId, description);

    public Task<bool> AddReviewersAsync(int reviewId, List<string> reviewers, bool required = false) =>
        _mutations.AddReviewersAsync(reviewId, reviewers, required);

    public Task<bool> ApproveReviewAsync(int reviewId, string? comment = null) =>
        _mutations.ApproveReviewAsync(reviewId, comment);

    public Task<bool> RejectReviewAsync(int reviewId) =>
        _mutations.RejectReviewAsync(reviewId);

    public Task<bool> RequestRevisionsAsync(int reviewId, string comment) =>
        _mutations.RequestRevisionsAsync(reviewId, comment);

    public Task<bool> ArchiveReviewAsync(int reviewId) =>
        _mutations.ArchiveReviewAsync(reviewId);

    public Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null) =>
        _mutations.VoteOnReviewAsync(reviewId, vote, version);

    public void OpenReviewInBrowser(int reviewId)
    {
        if (!IsConfigured) return;

        string url = $"{ServerUrl!.TrimEnd('/')}/reviews/{reviewId}";
        OpenUrl(url);
    }

    public void OpenChangeInBrowser(string changeId)
    {
        if (!IsConfigured) return;

        string url = $"{ServerUrl!.TrimEnd('/')}/changes/{changeId}";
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

    public Task<List<string>> GetProjectsAsync() =>
        _directory.GetProjectsAsync();

    public Task<List<string>> GetGroupsAsync() =>
        _directory.GetGroupsAsync();

    public Task<SwarmReviewListResult> ListReviewsAsync(SwarmReviewListQuery query) =>
        _queries.ListReviewsAsync(query);

    public Task<SwarmApiReviewDetail?> GetReviewDetailAsync(int reviewId) =>
        _queries.GetReviewDetailAsync(reviewId);

    public Task<SwarmFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null) =>
        _files.GetReviewFilesAsync(reviewId, fromVersion, toVersion);

    public Task<List<string>> GetReviewFileReadByAsync(int reviewId) =>
        _files.GetReviewFileReadByAsync(reviewId);

    public Task<IReadOnlyList<SwarmFileReadState>> GetReviewFileReadStatesAsync(int reviewId) =>
        _files.GetReviewFileReadStatesAsync(reviewId);

    public Task<bool> MarkReviewFileReadAsync(int reviewId, string depotFile, int version, string digest) =>
        _files.MarkReviewFileReadAsync(reviewId, depotFile, version, digest);

    public Task<bool> MarkReviewFileUnreadAsync(int reviewId, string depotFile, int version, string digest) =>
        _files.MarkReviewFileUnreadAsync(reviewId, depotFile, version, digest);

    public Task<List<SwarmApiActivity>> GetReviewActivityAsync(int reviewId) =>
        _queries.GetReviewActivityAsync(reviewId);

    public Task<List<SwarmApiComment>> GetReviewCommentsAsync(int reviewId) =>
        _comments.GetReviewCommentsAsync(reviewId);

    public Task<SwarmApiComment?> PostReviewCommentAsync(int reviewId, SwarmPostCommentRequest request) =>
        _comments.PostReviewCommentAsync(reviewId, request);

    public Task<SwarmApiComment?> ReplyToCommentAsync(int reviewId, int parentCommentId, string body) =>
        _comments.ReplyToCommentAsync(reviewId, parentCommentId, body);

    public Task<bool> EditCommentAsync(int commentId, string? body, string? taskState = null) =>
        _comments.EditCommentAsync(commentId, body, taskState);

    public Task<bool> DeleteCommentAsync(int commentId) =>
        _comments.DeleteCommentAsync(commentId);

    public Task<bool> AddCommentReactionAsync(int commentId, string emoji, string username) =>
        _comments.AddCommentReactionAsync(commentId, emoji, username);

    public Task<bool> RemoveCommentReactionAsync(int commentId, string emoji, string username) =>
        _comments.RemoveCommentReactionAsync(commentId, emoji, username);

    public Task<List<SwarmApiTransition>> GetReviewTransitionsAsync(int reviewId) =>
        _queries.GetReviewTransitionsAsync(reviewId);

    public Task<bool> UpdateReviewDescriptionAsync(int reviewId, string description) =>
        _mutations.UpdateReviewDescriptionAsync(reviewId, description);

    public Task<bool> UpdateReviewParticipantsAsync(int reviewId, List<string> addUsers, List<string>? removeUsers = null, bool required = false) =>
        _mutations.UpdateReviewParticipantsAsync(reviewId, addUsers, removeUsers, required);

    public Task<bool> AppendChangeToReviewAsync(int reviewId, string changeId) =>
        _mutations.AppendChangeToReviewAsync(reviewId, changeId);

    public Task<bool> ReplaceReviewChangeAsync(int reviewId, string changeId) =>
        _mutations.ReplaceReviewChangeAsync(reviewId, changeId);

    public Task<bool> JoinReviewAsync(int reviewId) =>
        _mutations.JoinReviewAsync(reviewId);

    public Task<bool> LeaveReviewAsync(int reviewId) =>
        _mutations.LeaveReviewAsync(reviewId);

    public Task<SwarmUserInfo?> GetUserInfoAsync(string username) =>
        _directory.GetUserInfoAsync(username);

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
            _ = _notificationService.NotifyError($"Failed to open browser: {ex.Message}");
        }
    }
}
