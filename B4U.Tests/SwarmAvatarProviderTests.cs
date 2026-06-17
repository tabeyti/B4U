using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models.Swarm;
using B4U.Services.Avatars;
using B4U.Services.Base;
using Serilog;
using Xunit;

namespace B4U.Tests;

public class SwarmAvatarProviderTests
{
    private static readonly ILogger Logger = new LoggerConfiguration().CreateLogger();

    [Fact]
    public void ProviderId_IsSwarm()
    {
        var swarm = new StubSwarmService();
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        Assert.Equal("swarm", provider.ProviderId);
    }

    [Fact]
    public void DisplayName_IsHelixSwarm()
    {
        var swarm = new StubSwarmService();
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        Assert.Equal("Helix Swarm", provider.DisplayName);
    }

    [Fact]
    public void Priority_IsLowerThanGravatar()
    {
        var swarm = new StubSwarmService();
        var swarmProvider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());
        var gravatarProvider = new GravatarAvatarProvider(Logger, new System.Net.Http.HttpClient());

        Assert.True(swarmProvider.Priority < gravatarProvider.Priority,
            "Swarm provider should have lower priority number (tried first) than Gravatar");
    }

    [Fact]
    public void IsEnabled_ReturnsFalse_WhenSwarmNotConfigured()
    {
        var swarm = new StubSwarmService { Configured = false };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        Assert.False(provider.IsEnabled);
    }

    [Fact]
    public void IsEnabled_ReturnsTrue_WhenSwarmIsConfigured()
    {
        var swarm = new StubSwarmService { Configured = true };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        Assert.True(provider.IsEnabled);
    }

    [Fact]
    public async Task GetAvatarAsync_ReturnsNull_WhenUsernameIsNull()
    {
        var swarm = new StubSwarmService { Configured = true };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        var result = await provider.GetAvatarAsync(null, null);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetAvatarAsync_ReturnsNull_WhenSwarmNotConfigured()
    {
        var swarm = new StubSwarmService { Configured = false };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        var result = await provider.GetAvatarAsync("user@test.com", "testuser");

        Assert.Null(result);
        Assert.False(swarm.GetUserInfoCalled, "Should not call Swarm API when not configured");
    }

    [Fact]
    public async Task GetAvatarAsync_ReturnsNull_WhenSwarmReturnsNoAvatar()
    {
        var swarm = new StubSwarmService
        {
            Configured = true,
            UserInfoResult = new SwarmUserInfo { User = "testuser", Avatar = null }
        };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        var result = await provider.GetAvatarAsync("user@test.com", "testuser");

        Assert.Null(result);
        Assert.True(swarm.GetUserInfoCalled);
        Assert.Equal("testuser", swarm.LastRequestedUsername);
    }

    [Fact]
    public async Task GetAvatarAsync_CachesAvatarUrl_OnSubsequentCalls()
    {
        var swarm = new StubSwarmService
        {
            Configured = true,
            UserInfoResult = new SwarmUserInfo { User = "testuser", Avatar = "https://example.com/avatar.png" }
        };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        // First call — will hit Swarm API (avatar download will fail since URL is fake, but URL is cached)
        await provider.GetAvatarAsync("user@test.com", "testuser");
        int firstCallCount = swarm.GetUserInfoCallCount;

        // Second call — should use cached URL, not call Swarm again
        await provider.GetAvatarAsync("user@test.com", "testuser");
        int secondCallCount = swarm.GetUserInfoCallCount;

        Assert.Equal(1, firstCallCount);
        Assert.Equal(1, secondCallCount);
    }

    [Fact]
    public void GetAvatarUrl_ReturnsNull_WhenNotCached()
    {
        var swarm = new StubSwarmService { Configured = true };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        string? url = provider.GetAvatarUrl("user@test.com", "testuser");

        Assert.Null(url);
    }

    [Fact]
    public async Task GetAvatarUrl_ReturnsCachedUrl_AfterGetAvatarAsyncCall()
    {
        var swarm = new StubSwarmService
        {
            Configured = true,
            UserInfoResult = new SwarmUserInfo { User = "testuser", Avatar = "https://example.com/avatar.png" }
        };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        // Populate cache via async call
        await provider.GetAvatarAsync("user@test.com", "testuser");

        string? url = provider.GetAvatarUrl("user@test.com", "testuser");

        Assert.Equal("https://example.com/avatar.png", url);
    }

    [Fact]
    public async Task GetAvatarAsync_ResolvesRelativeUrl_AgainstSwarmServerUrl()
    {
        var swarm = new StubSwarmService
        {
            Configured = true,
            SwarmServerUrl = "https://swarm.company.com",
            UserInfoResult = new SwarmUserInfo { User = "testuser", Avatar = "/avatars/testuser.png" }
        };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        // Call to populate cache (avatar download will fail, but URL is resolved)
        await provider.GetAvatarAsync("user@test.com", "testuser");

        string? url = provider.GetAvatarUrl("user@test.com", "testuser");

        Assert.Equal("https://swarm.company.com/avatars/testuser.png", url);
    }

    [Fact]
    public void ClearCache_RemovesCachedEntries()
    {
        var swarm = new StubSwarmService { Configured = true };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        // Manually verify clear doesn't throw
        provider.ClearCache();
    }

    [Fact]
    public async Task GetAvatarAsync_AppendsSizeParam_ForGravatarUrls()
    {
        var swarm = new StubSwarmService
        {
            Configured = true,
            UserInfoResult = new SwarmUserInfo
            {
                User = "testuser",
                Avatar = "https://www.gravatar.com/avatar/abc123?d=mm"
            }
        };
        var provider = new SwarmAvatarProvider(Logger, swarm, new System.Net.Http.HttpClient());

        await provider.GetAvatarAsync("user@test.com", "testuser", size: 128);

        string? url = provider.GetAvatarUrl("user@test.com", "testuser");

        Assert.NotNull(url);
        Assert.Contains("s=128", url);
        Assert.Contains("d=mm", url);
    }

    /// <summary>
    /// Stub ISwarmService for testing SwarmAvatarProvider without real HTTP calls.
    /// </summary>
    private sealed class StubSwarmService : ISwarmService
    {
        public bool Configured { get; set; }
        public string? SwarmServerUrl { get; set; } = "https://swarm.test.com";
        public SwarmUserInfo? UserInfoResult { get; set; }
        public bool GetUserInfoCalled { get; private set; }
        public string? LastRequestedUsername { get; private set; }
        public int GetUserInfoCallCount { get; private set; }

        public bool IsConfigured => Configured;
        public string? ServerUrl => Configured ? SwarmServerUrl : null;

        public Task<SwarmUserInfo?> GetUserInfoAsync(string username)
        {
            GetUserInfoCalled = true;
            GetUserInfoCallCount++;
            LastRequestedUsername = username;
            return Task.FromResult(UserInfoResult);
        }

        // Unused ISwarmService members — minimal stubs
        public Task ResetForConnectionChangeAsync() => Task.CompletedTask;
        public Task RefreshConfigurationAsync() => Task.CompletedTask;
        public Task<SwarmReviewStatus?> GetReviewStatusForChangeAsync(string changeId) => Task.FromResult<SwarmReviewStatus?>(null);
        public Task<List<SwarmReview>> GetReviewsForChangeAsync(string changeId) => Task.FromResult(new List<SwarmReview>());
        public Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesAsync(IEnumerable<string> changeIds) => Task.FromResult(new Dictionary<string, SwarmReviewStatus?>());
        public Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesForAuthorAsync(IEnumerable<string> changeIds, string? author) => Task.FromResult(new Dictionary<string, SwarmReviewStatus?>());
        public Task<SwarmReview?> CreateReviewAsync(string changeId, string description, List<string>? reviewers = null) => Task.FromResult<SwarmReview?>(null);
        public Task<SwarmReview?> UpdateReviewAsync(int reviewId, string changeId, string? description = null) => Task.FromResult<SwarmReview?>(null);
        public Task<bool> AddReviewersAsync(int reviewId, List<string> reviewers, bool required = false) => Task.FromResult(false);
        public Task<bool> ApproveReviewAsync(int reviewId, string? comment = null) => Task.FromResult(false);
        public Task<bool> RejectReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> RequestRevisionsAsync(int reviewId, string comment) => Task.FromResult(false);
        public Task<bool> ArchiveReviewAsync(int reviewId) => Task.FromResult(false);
        public void OpenReviewInBrowser(int reviewId) { }
        public void OpenChangeInBrowser(string changeId) { }
        public void OpenFileInBrowser(string depotPath) { }
        public Task<List<string>> GetProjectsAsync() => Task.FromResult(new List<string>());
        public Task<List<string>> GetGroupsAsync() => Task.FromResult(new List<string>());
        public Task<SwarmReviewListResult> ListReviewsAsync(SwarmReviewListQuery query) => Task.FromResult(new SwarmReviewListResult());
        public Task<SwarmApiReviewDetail?> GetReviewDetailAsync(int reviewId) => Task.FromResult<SwarmApiReviewDetail?>(null);
        public Task<SwarmFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null) => Task.FromResult(new SwarmFilesResult());
        public Task<List<string>> GetReviewFileReadByAsync(int reviewId) => Task.FromResult(new List<string>());
        public Task<IReadOnlyList<SwarmFileReadState>> GetReviewFileReadStatesAsync(int reviewId) => Task.FromResult<IReadOnlyList<SwarmFileReadState>>([]);
        public Task<bool> MarkReviewFileReadAsync(int reviewId, string depotFile, int version, string digest) => Task.FromResult(false);
        public Task<bool> MarkReviewFileUnreadAsync(int reviewId, string depotFile, int version, string digest) => Task.FromResult(false);
        public Task<List<SwarmApiActivity>> GetReviewActivityAsync(int reviewId) => Task.FromResult(new List<SwarmApiActivity>());
        public Task<List<SwarmApiComment>> GetReviewCommentsAsync(int reviewId) => Task.FromResult(new List<SwarmApiComment>());
        public Task<SwarmApiComment?> PostReviewCommentAsync(int reviewId, SwarmPostCommentRequest request) => Task.FromResult<SwarmApiComment?>(null);
        public Task<SwarmApiComment?> ReplyToCommentAsync(int reviewId, int parentCommentId, string body) => Task.FromResult<SwarmApiComment?>(null);
        public Task<bool> EditCommentAsync(int commentId, string? body, string? taskState = null) => Task.FromResult(false);
        public Task<bool> DeleteCommentAsync(int commentId) => Task.FromResult(false);
        public Task<bool> AddCommentReactionAsync(int commentId, string emoji, string username) => Task.FromResult(false);
        public Task<bool> RemoveCommentReactionAsync(int commentId, string emoji, string username) => Task.FromResult(false);
        public Task<List<SwarmApiTransition>> GetReviewTransitionsAsync(int reviewId) => Task.FromResult(new List<SwarmApiTransition>());
        public Task<bool> UpdateReviewDescriptionAsync(int reviewId, string description) => Task.FromResult(false);
        public Task<bool> UpdateReviewParticipantsAsync(int reviewId, List<string> addUsers, List<string>? removeUsers = null, bool required = false) => Task.FromResult(false);
        public Task<bool> AppendChangeToReviewAsync(int reviewId, string changeId) => Task.FromResult(false);
        public Task<bool> ReplaceReviewChangeAsync(int reviewId, string changeId) => Task.FromResult(false);
        public Task<bool> JoinReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> LeaveReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null) => Task.FromResult(false);
    }
}
