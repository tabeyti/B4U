using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using B4U.Core.Models;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using B4U.Seeding.Services;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Tools;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using ReactiveUI;
using Serilog;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class ResolveFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_RESOLVE_TEST";

    [AvaloniaFact]
    public async Task ResolveTool_LoadsSeededEditConflictAndAcceptsYours()
    {
        if (!TryLoadEnvironment(out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        SeedSettings settings = CreateSeedSettings(environment!);
        var logger = new LoggerConfiguration().MinimumLevel.Debug().CreateLogger();
        SeedReport report = await new ResolveFixtureRunner(settings, logger).RunAsync(dryRun: false);
        Assert.True(report.Success, string.Join(Environment.NewLine, report.Issues.Select(issue => issue.Message)));

        ResolveFixtureManifest manifest = await ReadManifestAsync(settings);
        PerforceService perforce = environment!.CreateService(
            manifest.FunctionalAdminUser,
            manifest.ConflictClient,
            manifest.FunctionalAdminPassword);
        if (!string.IsNullOrWhiteSpace(manifest.FunctionalAdminPassword))
        {
            _ = await perforce.LoginAsync(manifest.FunctionalAdminPassword).ConfigureAwait(false);
        }

        Assert.True(manifest.Files.Count > 1, "Resolve fixture should seed multiple unresolved files.");

        var resolveService = new ResolveService(logger, perforce);
        var tool = new ResolveToolViewModel(
            logger,
            resolveService,
            new StubExternalDiffService(),
            new StubExternalMergeService(),
            new StubNotificationService(),
            new StubRefreshCoordinator(),
            new ProgressQueueViewModel(),
            new StubDiffCoordinatorService());

        var request = new ResolveLaunchRequest
        {
            DepotFiles = manifest.Files.Select(file => file.DepotFile).ToArray(),
            ChangeId = manifest.ConflictChangeId,
            SourceLabel = "Seeded Resolve Conflict"
        };

        await tool.LoadSessionAsync(request);

        Assert.Equal(manifest.Files.Count, tool.Items.Count);
        foreach (ResolveFixtureFile fixtureFile in manifest.Files)
        {
            Assert.Contains(tool.Items, item => string.Equals(item.DepotFile, fixtureFile.DepotFile, StringComparison.OrdinalIgnoreCase));
        }

        ResolveItemViewModel item = Assert.Single(tool.Items, candidate => string.Equals(candidate.DepotFile, manifest.DepotFile, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(manifest.DepotFile, item.DepotFile);
        Assert.Equal(manifest.ConflictChangeId, item.ChangeId);
        Assert.True(item.IsContentResolve);
        Assert.True(item.BaseRevision > 0);
        Assert.True(item.HeadRevision > item.BaseRevision);
        Assert.False(string.IsNullOrWhiteSpace(item.BaseSpec));
        Assert.False(string.IsNullOrWhiteSpace(item.TheirsSpec));
        Assert.True(item.HasConflicts);

        ResolveApplyResult result = await resolveService.ApplyAsync(
            [item.Model],
            ResolveAction.AcceptYours,
            manifest.ConflictChangeId,
            TestContext.Current.CancellationToken);

        Assert.True(result.CommandResult.Success, result.RawOutput);
        Assert.Contains(manifest.DepotFile, result.ResolvedDepotFiles);
        Assert.Empty(result.RemainingDepotFiles);

        IReadOnlyList<B4U.Perforce.Records.FStatRecord> remaining =
            await perforce.GetUnresolvedFilesInChangeAsync(manifest.ConflictChangeId, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(remaining, record => string.Equals(record.DepotFile, manifest.DepotFile, StringComparison.OrdinalIgnoreCase));
        foreach (ResolveFixtureFile fixtureFile in manifest.Files.Skip(1))
        {
            Assert.Contains(remaining, record => string.Equals(record.DepotFile, fixtureFile.DepotFile, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static bool TryLoadEnvironment(out FunctionalTestEnvironment? environment, out string? reason)
    {
        if (FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out environment, out reason))
        {
            return true;
        }

        string[] fallbackPrefixes =
        [
            "B4U_BLAME_TEST",
            "B4U_BOOKMARK_TEST",
            "B4U_MERGECOPY_TEST",
            "B4U_EXTERNALTOOLS_TEST"
        ];

        foreach (string prefix in fallbackPrefixes)
        {
            if (FunctionalTestEnvironment.TryLoad(prefix, out environment, out reason))
            {
                return true;
            }
        }

        environment = null;
        reason = $"Set {EnvironmentPrefix}_P4PORT/{EnvironmentPrefix}_P4USER/{EnvironmentPrefix}_P4CLIENT or reuse one of the existing P1 functional test seed configs.";
        return false;
    }

    private static SeedSettings CreateSeedSettings(FunctionalTestEnvironment environment) =>
        new()
        {
            Connection = new SeedConnectionSettings
            {
                Port = environment.Port,
                AdminUser = environment.AdminUser,
                AdminClient = environment.AdminClient,
                Password = environment.Password ?? string.Empty
            },
            Namespace = new SeedNamespaceSettings
            {
                Id = environment.NamespaceId,
                WorkspaceRootBase = Path.Combine(environment.RepoRoot, ".b4u-functional", "workspaces")
            },
            Output = new SeedOutputSettings
            {
                Directory = Path.Combine(environment.RepoRoot, ".b4u-functional", "reports")
            }
        };

    private static async Task<ResolveFixtureManifest> ReadManifestAsync(SeedSettings settings)
    {
        string path = Path.Combine(settings.Output.Directory, "resolve-fixture-manifest.json");
        string json = await File.ReadAllTextAsync(path).ConfigureAwait(false);
        ResolveFixtureManifest? manifest = System.Text.Json.JsonSerializer.Deserialize<ResolveFixtureManifest>(
            json,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(manifest);
        return manifest;
    }

    private sealed class StubExternalDiffService : IExternalDiffService
    {
        public bool IsConfigured => false;
        public Task<bool> LaunchDiffAsync(string leftFile, string rightFile, string? leftLabel = null, string? rightLabel = null) => Task.FromResult(false);
        public Task<bool> LaunchWorkspaceDiffAsync(string depotSpec, string localFile) => Task.FromResult(false);
        public Task<bool> LaunchDepotDiffAsync(string leftSpec, string rightSpec) => Task.FromResult(false);
    }

    private sealed class StubExternalMergeService : IExternalMergeService
    {
        public bool IsConfigured => false;
        public bool IsUsingP4Merge => false;
        public Task<bool> LaunchMergeToolFromSpecsAsync(string depotFile, string baseSpec, string theirsSpec, string localPath, string? changeId = null) => Task.FromResult(false);
        public Task<bool> LaunchMergeToolAsync(string baseFile, string theirsFile, string yoursFile, string resultFile, string? fileExtension = null) => Task.FromResult(false);
        public InteractiveResolveSession? CreateInteractiveSession(string depotFile) => null;
        public Task RevertFileAsync(string depotFile) => Task.CompletedTask;
    }

    private sealed class StubNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public Interaction<Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }

    private sealed class StubRefreshCoordinator : IRefreshCoordinator
    {
        public Task RefreshPendingGridsAsync(string changeId) => Task.CompletedTask;
        public Task RefreshPendingListAsync(IReadOnlyCollection<string> changeIds) => Task.CompletedTask;
        public Task ApplyRefreshPlanAsync(RefreshPlan? plan) => Task.CompletedTask;
        public Task RefreshPendingStatusesAsync(IReadOnlyCollection<string> changeIds) => Task.CompletedTask;
        public Task RefreshOpenedAsync(string changeId) => Task.CompletedTask;
        public Task RefreshShelvedAsync(string changeId) => Task.CompletedTask;
        public Task RefreshVisibleToolsAsync() => Task.CompletedTask;
    }

    private sealed class StubDiffCoordinatorService : IDiffCoordinatorService
    {
        public Task ShowDiffRequestAsync(DiffRequest request, bool usePreviewTab = false) => Task.CompletedTask;
        public Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowDiffAsync(FileDiff diff, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowWorkspaceDiffAgainstSpecAsync(string depotSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public void InvalidateDiffsForFiles(IReadOnlyList<string> depotFiles)
        {
        }
    }
}
