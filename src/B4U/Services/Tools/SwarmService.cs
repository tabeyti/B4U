using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models.Swarm;
using B4U.Services.Base;

namespace B4U.Services.Tools;

/// <summary>
/// Compatibility facade for Helix Swarm API integration.
/// Prefer focused Swarm interfaces for new dependencies.
/// </summary>
public sealed class SwarmService : ISwarmService
{
    private readonly ISwarmConnectionState _connection;
    private readonly ISwarmBrowserService _browser;
    private readonly ISwarmReviewStatusService _statuses;
    private readonly ISwarmReviewQueryService _queries;
    private readonly ISwarmReviewFileService _files;
    private readonly ISwarmReviewCommentService _comments;
    private readonly ISwarmReviewMutationService _mutations;
    private readonly ISwarmDirectoryService _directory;

    public SwarmService(
        ISwarmConnectionState connection,
        ISwarmBrowserService browser,
        ISwarmReviewStatusService statuses,
        ISwarmReviewQueryService queries,
        ISwarmReviewFileService files,
        ISwarmReviewCommentService comments,
        ISwarmReviewMutationService mutations,
        ISwarmDirectoryService directory)
    {
        _connection = connection;
        _browser = browser;
        _statuses = statuses;
        _queries = queries;
        _files = files;
        _comments = comments;
        _mutations = mutations;
        _directory = directory;
    }

    public bool IsConfigured => _connection.IsConfigured;

    public string? ServerUrl => _connection.ServerUrl;

    public Task ResetForConnectionChangeAsync() =>
        _connection.ResetForConnectionChangeAsync();

    public Task RefreshConfigurationAsync() =>
        _connection.RefreshConfigurationAsync();

    public void OpenReviewInBrowser(int reviewId) =>
        _browser.OpenReviewInBrowser(reviewId);

    public void OpenChangeInBrowser(string changeId) =>
        _browser.OpenChangeInBrowser(changeId);

    public void OpenFileInBrowser(string depotPath) =>
        _browser.OpenFileInBrowser(depotPath);

    public Task<SwarmReviewStatus?> GetReviewStatusForChangeAsync(string changeId) =>
        _statuses.GetReviewStatusForChangeAsync(changeId);

    public Task<List<SwarmReview>> GetReviewsForChangeAsync(string changeId) =>
        _statuses.GetReviewsForChangeAsync(changeId);

    public Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesAsync(IEnumerable<string> changeIds) =>
        _statuses.GetReviewStatusesAsync(changeIds);

    public Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesForAuthorAsync(IEnumerable<string> changeIds, string? author) =>
        _statuses.GetReviewStatusesForAuthorAsync(changeIds, author);

    public Task<SwarmReviewListResult> ListReviewsAsync(SwarmReviewListQuery query) =>
        _queries.ListReviewsAsync(query);

    public Task<SwarmApiReviewDetail?> GetReviewDetailAsync(int reviewId) =>
        _queries.GetReviewDetailAsync(reviewId);

    public Task<List<SwarmApiActivity>> GetReviewActivityAsync(int reviewId) =>
        _queries.GetReviewActivityAsync(reviewId);

    public Task<List<SwarmApiTransition>> GetReviewTransitionsAsync(int reviewId) =>
        _queries.GetReviewTransitionsAsync(reviewId);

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

    public Task<List<string>> GetProjectsAsync() =>
        _directory.GetProjectsAsync();

    public Task<List<string>> GetGroupsAsync() =>
        _directory.GetGroupsAsync();

    public Task<SwarmUserInfo?> GetUserInfoAsync(string username) =>
        _directory.GetUserInfoAsync(username);
}
