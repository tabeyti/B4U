using System.Text;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Tools;
using Serilog;

namespace B4U.Tests;

internal sealed class SwarmFunctionalTestEnvironment
{
    private SwarmFunctionalTestEnvironment(
        FunctionalTestEnvironment perforceEnvironment,
        string swarmUrl,
        string? reviewerUser,
        string? reviewerClient,
        string? reviewerPassword,
        string captureDirectory,
        bool keepReviews)
    {
        PerforceEnvironment = perforceEnvironment;
        SwarmUrl = swarmUrl.TrimEnd('/');
        ReviewerUser = reviewerUser;
        ReviewerClient = reviewerClient;
        ReviewerPassword = reviewerPassword;
        CaptureDirectory = captureDirectory;
        KeepReviews = keepReviews;
    }

    public FunctionalTestEnvironment PerforceEnvironment { get; }
    public string SwarmUrl { get; }
    public string? ReviewerUser { get; }
    public string? ReviewerClient { get; }
    public string? ReviewerPassword { get; }
    public string CaptureDirectory { get; }
    public bool KeepReviews { get; }

    public static bool TryLoad(out SwarmFunctionalTestEnvironment? environment, out string? reason)
    {
        environment = null;
        reason = null;

        const string prefix = "B4U_SWARM_TEST";
        if (!FunctionalTestEnvironment.TryLoad(prefix, out FunctionalTestEnvironment? p4Environment, out reason))
        {
            return false;
        }

        string? swarmUrl = Environment.GetEnvironmentVariable($"{prefix}_SWARM_URL");
        if (string.IsNullOrWhiteSpace(swarmUrl))
        {
            reason = $"Set {prefix}_SWARM_URL to your local Swarm base URL.";
            return false;
        }

        string? reviewerUser = Environment.GetEnvironmentVariable($"{prefix}_REVIEWER_USER");
        string? reviewerClient = Environment.GetEnvironmentVariable($"{prefix}_REVIEWER_CLIENT");
        string? reviewerPassword = Environment.GetEnvironmentVariable($"{prefix}_REVIEWER_PASSWD");

        string captureDirectory = Environment.GetEnvironmentVariable($"{prefix}_CAPTURE_DIR")
            ?? Path.Combine(Path.GetTempPath(), "b4u-swarm-api-captures");

        bool keepReviews = string.Equals(
            Environment.GetEnvironmentVariable($"{prefix}_KEEP_REVIEWS"),
            "1",
            StringComparison.Ordinal);

        string normalizedSwarmUrl = swarmUrl.Contains("://", StringComparison.Ordinal)
            ? swarmUrl
            : $"http://{swarmUrl}";

        environment = new SwarmFunctionalTestEnvironment(
            p4Environment!,
            normalizedSwarmUrl,
            reviewerUser,
            reviewerClient,
            reviewerPassword,
            captureDirectory,
            keepReviews);
        return true;
    }

    public async Task<PerforceService> CreateAuthorPerforceServiceAsync()
    {
        return await PerforceEnvironment.CreateAdminServiceAsync().ConfigureAwait(false);
    }

    public async Task<PerforceService?> CreateReviewerPerforceServiceAsync()
    {
        if (string.IsNullOrWhiteSpace(ReviewerUser) || string.IsNullOrWhiteSpace(ReviewerClient))
        {
            return null;
        }

        PerforceService service = PerforceEnvironment.CreateService(ReviewerUser, ReviewerClient, ReviewerPassword);
        if (!string.IsNullOrWhiteSpace(ReviewerPassword))
        {
            _ = await service.LoginAsync(ReviewerPassword).ConfigureAwait(false);
        }
        else
        {
            string? ticket = await service.GetLoginTicketAsync().ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(ticket))
            {
                service.Password = ticket;
            }
        }

        return service;
    }

    public async Task<SwarmServiceContext> CreateSwarmContextAsync(PerforceService perforceService)
    {
        string? user = perforceService.User;
        if (string.IsNullOrWhiteSpace(user))
        {
            throw new InvalidOperationException("Perforce user is not configured.");
        }

        string? ticket = await perforceService.GetLoginTicketAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(ticket))
        {
            throw new InvalidOperationException($"Could not resolve a Perforce ticket for user '{user}'.");
        }

        AppSettings appSettings = new(logFolder: null)
        {
            SwarmSettings = new SwarmSettings
            {
                ServerUrl = SwarmUrl,
                Username = user,
                Ticket = ticket
            }
        };

        var commandLog = new SwarmCommandLogService(Log.Logger);
        var swarmApiClient = new SwarmApiClient(commandLog);
        var notificationService = new NullNotificationService();
        var userSettings = new UserSettings(Path.Combine(CaptureDirectory, $"user-settings-{Guid.NewGuid():N}.json"));
        var resolver = new SwarmConfigurationResolver(Log.Logger, appSettings, userSettings, perforceService);
        var context = new SwarmRequestContext(appSettings, resolver, swarmApiClient);
        var connection = new SwarmConnectionStateService(context);
        var browser = new SwarmBrowserService(Log.Logger, notificationService, connection);
        var statuses = new SwarmReviewQueryService(Log.Logger, context);
        var files = new SwarmReviewFileService(Log.Logger, context);
        var comments = new SwarmReviewCommentService(Log.Logger, context);
        var mutations = new SwarmReviewMutationService(Log.Logger, notificationService, context);
        var directory = new SwarmUserDirectoryService(Log.Logger, context);
        var swarmService = new SwarmService(
            connection,
            browser,
            statuses,
            statuses,
            files,
            comments,
            mutations,
            directory);
        var codeReviewService = new CodeReviewService(Log.Logger, statuses, files, comments, mutations, perforceService);

        string authValue = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{user}:{ticket}"));
        var probe = new SwarmApiProbe(SwarmUrl, authValue, CaptureDirectory, user);

        return new SwarmServiceContext(perforceService, swarmService, codeReviewService, probe);
    }

    internal sealed class NullNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public ReactiveUI.Interaction<Avalonia.Controls.Notifications.Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }
}

internal sealed class SwarmServiceContext
{
    public SwarmServiceContext(
        PerforceService perforceService,
        ISwarmService swarmService,
        ICodeReviewService codeReviewService,
        SwarmApiProbe probe)
    {
        PerforceService = perforceService;
        SwarmService = swarmService;
        CodeReviewService = codeReviewService;
        Probe = probe;
    }

    public PerforceService PerforceService { get; }
    public ISwarmService SwarmService { get; }
    public ICodeReviewService CodeReviewService { get; }
    public SwarmApiProbe Probe { get; }
}
