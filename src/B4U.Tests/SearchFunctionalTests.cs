using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using B4U.Configuration;
using B4U.Models;
using B4U.Models.Search;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Tools;
using B4U.State;
using B4U.ViewModels.Tools;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class SearchFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_SEARCH_TEST";

    [Fact]
    public async Task PartialFileNameSearch_ReturnsKnownDepotFile()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked file was found under the current client root.");
            return;
        }

        string fileName = trackedFile.Value.depotPath[(trackedFile.Value.depotPath.LastIndexOf('/') + 1)..];
        FileSearchPlan plan = new SearchQueryPlanner().PlanFiles(new FileSearchQuery
        {
            SearchText = fileName,
            Scope = SearchScope.EntireDepot,
            MatchMode = FileNameMatchMode.Exact,
            MaxResults = 100,
            IgnoreCase = true
        });

        IReadOnlyList<FilesFileRecord> results = await new SearchService(service).SearchFilesAsync(
            plan,
            TestContext.Current.CancellationToken);

        Assert.Contains(results, result =>
            string.Equals(result.DepotFile, trackedFile.Value.depotPath, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ExactChangeSearch_ReturnsKnownSeededChange()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file was found under the current client root.");
            return;
        }

        FileLogRecord? fileLog = await service.FileLogAsync(
            trackedFile.Value.depotPath,
            maxNumRevisions: 1,
            TestContext.Current.CancellationToken);
        if (fileLog == null || fileLog.Changes.Count == 0)
        {
            Console.WriteLine($"SKIP: '{trackedFile.Value.depotPath}' has no submitted history.");
            return;
        }

        string expectedChange = fileLog.Changes[0].ToString();
        SearchQueryPlan plan = new SearchQueryPlanner().Plan(new SearchQuery
        {
            ChangeIds = [expectedChange],
            Scope = SearchScope.EntireDepot,
            MaxResults = 10
        });

        Assert.Equal(SearchCost.Fast, plan.Cost);
        Assert.Contains("-m", plan.Commands[0].Arguments);
        Assert.Contains($"//...@={expectedChange}", plan.Commands[0].Arguments);

        IReadOnlyList<ChangeSearchResult> results = await new SearchService(service).SearchChangesAsync(
            plan,
            allowExpensive: false,
            TestContext.Current.CancellationToken);

        ChangeSearchResult result = Assert.Single(results);
        Assert.Equal(expectedChange, result.Change);
        Assert.False(string.IsNullOrWhiteSpace(result.User));
        Assert.Equal("Exact changelist", result.MatchSummary);
    }

    [Fact]
    public async Task BoundedPathSearch_UsesResultLimitAndReturnsLiveChanges()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file was found under the current client root.");
            return;
        }

        string pathScope = GetDepotDirectoryScope(trackedFile.Value.depotPath);
        SearchQueryPlan plan = new SearchQueryPlanner().Plan(new SearchQuery
        {
            Scope = SearchScope.ExplicitDepotPath,
            ExplicitPath = pathScope,
            MaxResults = 10
        });

        Assert.True(plan.Cost is SearchCost.Fast or SearchCost.Bounded);
        Assert.Contains("-m", plan.Commands[0].Arguments);
        Assert.Contains("10", plan.Commands[0].Arguments);
        Assert.Contains(pathScope, plan.Commands[0].Arguments);

        IReadOnlyList<ChangeSearchResult> results = await new SearchService(service).SearchChangesAsync(
            plan,
            allowExpensive: false,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(results);
        Assert.True(results.Count <= 10);
        Assert.All(results, result => Assert.False(string.IsNullOrWhiteSpace(result.Change)));
    }

    [Fact]
    public void LargeDepotWideDescriptionSearchWithoutStrongBound_IsBlocked()
    {
        SearchQueryPlan plan = new SearchQueryPlanner().Plan(new SearchQuery
        {
            Scope = SearchScope.EntireDepot,
            DescriptionContains = "functional",
            MaxResults = 5000
        });

        Assert.Equal(SearchCost.Blocked, plan.Cost);
        Assert.Contains(plan.Reasons, reason => reason.Contains("Description search", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task BoundedDescriptionSearch_FiltersCandidateChanges()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file was found under the current client root.");
            return;
        }

        string pathScope = GetDepotDirectoryScope(trackedFile.Value.depotPath);
        IReadOnlyList<ChangeRecord> candidates = await service.GetRecentChanges(
            pathScope,
            maxResults: 10,
            TestContext.Current.CancellationToken);
        ChangeRecord? candidate = candidates.FirstOrDefault(change => TryGetDescriptionNeedle(change.Desc) != null);
        if (candidate == null)
        {
            Console.WriteLine($"SKIP: No recent change under '{pathScope}' had searchable description text.");
            return;
        }

        string needle = TryGetDescriptionNeedle(candidate.Desc)!;
        SearchQueryPlan plan = new SearchQueryPlanner().Plan(new SearchQuery
        {
            Scope = SearchScope.ExplicitDepotPath,
            ExplicitPath = pathScope,
            DescriptionContains = needle,
            MaxResults = 10
        });

        Assert.Equal(SearchCost.Expensive, plan.Cost);

        IReadOnlyList<ChangeSearchResult> results = await new SearchService(service).SearchChangesAsync(
            plan,
            allowExpensive: true,
            TestContext.Current.CancellationToken);

        Assert.NotEmpty(results);
        Assert.All(results, result => Assert.Contains(needle, result.Description, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(results, result => result.Change == candidate.Change);
    }

    [AvaloniaFact]
    public async Task SearchResults_CanBeHandedOffToHistoryViewModel()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file was found under the current client root.");
            return;
        }

        string pathScope = GetDepotDirectoryScope(trackedFile.Value.depotPath);
        SearchQueryPlan plan = new SearchQueryPlanner().Plan(new SearchQuery
        {
            Scope = SearchScope.ExplicitDepotPath,
            ExplicitPath = pathScope,
            MaxResults = 5
        });
        IReadOnlyList<ChangeSearchResult> results = await new SearchService(service).SearchChangesAsync(
            plan,
            allowExpensive: false,
            TestContext.Current.CancellationToken);
        if (results.Count == 0)
        {
            Console.WriteLine($"SKIP: No search results were returned for '{pathScope}'.");
            return;
        }

        HistoryToolViewModel history = CreateHistoryViewModel(service);
        IReadOnlyList<ChangeRecord> changes = results.Select(result => result.ChangeRecord).ToList();
        await history.ShowChangelistResultsAsync(changes, () => Task.FromResult(changes));

        Assert.Equal(changes.Count, history.HistoryItems.Count);
        Assert.Equal(changes[0].Change, history.HistoryItems[0].Change);
    }

    private static HistoryToolViewModel CreateHistoryViewModel(PerforceService service)
    {
        return new HistoryToolViewModel(
            Serilog.Log.Logger,
            service,
            new AppState(),
            new UserSettings(Path.GetTempFileName()),
            null!,
            new StubClipboardService(),
            new StubToolNavigationService(),
            new StubSyncWorkflowService(),
            new StubUndoWorkflowService(),
            new StubDiffCoordinatorService())
        {
            DeferredDispatchPriority = DispatcherPriority.Default
        };
    }

    private static string GetDepotDirectoryScope(string depotPath)
    {
        int slashIndex = depotPath.LastIndexOf('/');
        return slashIndex <= 1 ? "//..." : $"{depotPath[..slashIndex]}/...";
    }

    private static string? TryGetDescriptionNeedle(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        return description
            .Split([' ', '\r', '\n', '\t', '.', ',', ':', ';', '-', '_'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(part => part.Length >= 4 && part.Any(char.IsLetterOrDigit));
    }

    private sealed class StubClipboardService : IClipboardService
    {
        public Task<bool> SetTextAsync(string text) => Task.FromResult(true);
    }

    private sealed class StubToolNavigationService : IToolNavigationService
    {
        public Task ShowInNavigatorAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInHistoryAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInRevisionGraphAsync(string depotFile) => Task.CompletedTask;
        public Task ShowUserInHistoryAsync(string user) => Task.CompletedTask;
        public Task ShowUserInWorkspacesAsync(string user) => Task.CompletedTask;
        public Task ShowUserInUsersAsync(string user) => Task.CompletedTask;
        public Task ShowWorkspaceDetailsAsync(string workspace) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(string changeNumber, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(ChangeRecord changeRecord, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeByIdAsync(long changeId) => Task.CompletedTask;
        public Task ShowBlameAsync(BlameRequest request) => Task.CompletedTask;
        public Task ShowInSwarmAsync(string depotPath) => Task.CompletedTask;
        public Task OpenReviewAsync(int reviewId) => Task.CompletedTask;
    }

    private sealed class StubSyncWorkflowService : ISyncWorkflowService
    {
        public Task<CommandResult> SyncToHeadAsync(IReadOnlyList<string> paths) => Task.FromResult(new CommandResult());
        public Task<CommandResult> SyncOpenedFilesToHeadAsync(IReadOnlyList<string> paths) => Task.FromResult(new CommandResult());
        public Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths) => Task.FromResult(new CommandResult());
        public Task<CommandResult> SyncToRevisionAsync(IReadOnlyList<string> paths, string? revision = null, SyncOptions? options = null) => Task.FromResult(new CommandResult());
        public Task ShowGetRevisionDialogAsync(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null) => Task.CompletedTask;
    }

    private sealed class StubUndoWorkflowService : IUndoWorkflowService
    {
        public Task ShowChangeUndoDialogAsync(ChangeRecord sourceChange) => Task.CompletedTask;
        public Task ShowFileUndoDialogAsync(FileHistoryRowViewModel sourceFile) => Task.CompletedTask;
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
        public void InvalidateDiffsForFiles(IReadOnlyList<string> depotFiles) { }
    }
}
