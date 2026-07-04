using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.CodeReview;
using ILogger = Serilog.ILogger;

namespace B4U.Services.Workflows;

/// <summary>
/// Coordinates tool activation and navigation flows.
/// </summary>
public class ToolNavigationService : IToolNavigationService
{
    private readonly ILogger _logger;
    private readonly AppState _appState;
    private readonly PerforceService _perforceService;
    private readonly ISwarmConnectionState _swarmConnection;
    private readonly ISwarmBrowserService _swarmBrowser;
    private readonly INotificationService _notificationService;
    private readonly Func<DockFactory> _dockFactoryFactory;
    private readonly Func<NavToolViewModel> _navToolViewModelFactory;
    private readonly Func<HistoryToolViewModel> _historyToolViewModelFactory;
    private readonly Func<WorkspacesToolViewModel> _workspacesToolViewModelFactory;
    private readonly Func<UsersToolViewModel> _usersToolViewModelFactory;
    private readonly Func<ChangeDetailsToolViewModel> _changeDetailsToolViewModelFactory;
    private readonly Func<CodeReviewToolViewModel> _codeReviewToolViewModelFactory;
    private readonly Func<RevisionGraphToolViewModel> _revisionGraphToolViewModelFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="ToolNavigationService"/> class.
    /// </summary>
    public ToolNavigationService(
        ILogger logger,
        AppState appState,
        PerforceService perforceService,
        ISwarmConnectionState swarmConnection,
        ISwarmBrowserService swarmBrowser,
        INotificationService notificationService,
        Func<DockFactory> dockFactoryFactory,
        Func<NavToolViewModel> navToolViewModelFactory,
        Func<HistoryToolViewModel> historyToolViewModelFactory,
        Func<WorkspacesToolViewModel> workspacesToolViewModelFactory,
        Func<UsersToolViewModel> usersToolViewModelFactory,
        Func<ChangeDetailsToolViewModel> changeDetailsToolViewModelFactory,
        Func<CodeReviewToolViewModel> codeReviewToolViewModelFactory,
        Func<RevisionGraphToolViewModel> revisionGraphToolViewModelFactory)
    {
        _logger = logger;
        _appState = appState;
        _perforceService = perforceService;
        _swarmConnection = swarmConnection;
        _swarmBrowser = swarmBrowser;
        _notificationService = notificationService;
        _dockFactoryFactory = dockFactoryFactory;
        _navToolViewModelFactory = navToolViewModelFactory;
        _historyToolViewModelFactory = historyToolViewModelFactory;
        _workspacesToolViewModelFactory = workspacesToolViewModelFactory;
        _usersToolViewModelFactory = usersToolViewModelFactory;
        _changeDetailsToolViewModelFactory = changeDetailsToolViewModelFactory;
        _codeReviewToolViewModelFactory = codeReviewToolViewModelFactory;
        _revisionGraphToolViewModelFactory = revisionGraphToolViewModelFactory;
    }

    /// <inheritdoc />
    public async Task ShowInNavigatorAsync(string depotFile)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Show in Navigator");
            return;
        }

        try
        {
            string navPath = NormalizeNavigatorDepotPath(depotFile);
            IReadOnlyList<FStatRecord> fstatResults = await _perforceService.FstatAsync(navPath);
            FStatRecord? fileRecord = fstatResults.FirstOrDefault();

            NavToolViewModel navTool = GetNavToolViewModel();
            GetDockFactory().ShowTool(navTool);

            if (fileRecord != null)
            {
                _appState.CurrentDepotPath = ResolveNavigatorDepotPath(fileRecord, navPath);
                _appState.ActiveFileRecord = fileRecord;
                return;
            }

            _appState.ActiveFileRecord = null;
            _appState.CurrentDepotPath = navPath;
            await navTool.NavigateToPathAsync(navPath);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show file in navigator: {DepotFile}", depotFile);
            await _notificationService.NotifyError(ex, "Failed to show file in navigator");
        }
    }

    /// <inheritdoc />
    public async Task ShowInHistoryAsync(string depotFile)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Show in History");
            return;
        }

        try
        {
            IReadOnlyList<FStatRecord> fstatResults = await _perforceService.FstatAsync(depotFile);
            FStatRecord? fileRecord = fstatResults.FirstOrDefault();
            if (fileRecord == null)
            {
                await _notificationService.NotifyWarning($"Could not find file: {depotFile}", "Show in History");
                return;
            }

            _appState.ActiveFileRecord = fileRecord;
            GetDockFactory().ShowTool(GetHistoryToolViewModel());
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show file in history: {DepotFile}", depotFile);
            await _notificationService.NotifyError(ex, "Failed to show file in history");
        }
    }

    /// <inheritdoc />
    public async Task ShowInRevisionGraphAsync(string depotFile)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Revision Graph");
            return;
        }

        try
        {
            IReadOnlyList<FStatRecord> fstatResults = await _perforceService.FstatAsync(depotFile);
            FStatRecord? fileRecord = fstatResults.FirstOrDefault();
            if (fileRecord == null || fileRecord.IsDirectory)
            {
                await _notificationService.NotifyWarning($"Could not find file: {depotFile}", "Revision Graph");
                return;
            }

            GetDockFactory().ShowTool(GetRevisionGraphToolViewModel());
            _appState.ActiveFileRecord = fileRecord;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show file in revision graph: {DepotFile}", depotFile);
            await _notificationService.NotifyError(ex, "Failed to show file in revision graph");
        }
    }

    /// <inheritdoc />
    public async Task ShowUserInHistoryAsync(string user)
    {
        if (string.IsNullOrWhiteSpace(user))
        {
            await _notificationService.NotifyWarning("No user specified", "Show in History");
            return;
        }

        try
        {
            HistoryToolViewModel historyToolViewModel = GetHistoryToolViewModel();
            Func<Task<IReadOnlyList<ChangeRecord>>> loadHistoryAsync = () =>
                _perforceService.GetRecentChangesByUser(user, historyToolViewModel.EffectiveMaxResults);
            IReadOnlyList<ChangeRecord> changes = await loadHistoryAsync();

            _appState.ActiveFileRecord = null;
            _appState.ActiveChangeRecord = null;
            await historyToolViewModel.ShowChangelistResultsAsync(changes, loadHistoryAsync);

            GetDockFactory().ShowTool(historyToolViewModel);

            if (changes.Count == 0)
            {
                await _notificationService.NotifyInfo($"No submitted changes found for '{user}'.", "Show in History");
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show history for user: {User}", user);
            await _notificationService.NotifyError(ex, "Failed to show user history");
        }
    }

    /// <inheritdoc />
    public async Task ShowUserInWorkspacesAsync(string user)
    {
        if (string.IsNullOrWhiteSpace(user))
        {
            await _notificationService.NotifyWarning("No user specified", "Show In: Workspaces");
            return;
        }

        try
        {
            WorkspacesToolViewModel workspacesToolViewModel = GetWorkspacesToolViewModel();
            GetDockFactory().ShowTool(workspacesToolViewModel);
            await workspacesToolViewModel.ShowForUserAsync(user);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show workspaces for user: {User}", user);
            await _notificationService.NotifyError(ex, "Failed to show user workspaces");
        }
    }

    /// <inheritdoc />
    public async Task ShowUserInUsersAsync(string user)
    {
        if (string.IsNullOrWhiteSpace(user))
        {
            await _notificationService.NotifyWarning("No user specified", "Show In: Users");
            return;
        }

        try
        {
            UsersToolViewModel usersToolViewModel = GetUsersToolViewModel();
            GetDockFactory().ShowTool(usersToolViewModel);
            await usersToolViewModel.ShowForUserAsync(user);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show user in users tool: {User}", user);
            await _notificationService.NotifyError(ex, "Failed to show user");
        }
    }

    /// <inheritdoc />
    public async Task ShowWorkspaceDetailsAsync(string workspace)
    {
        if (string.IsNullOrWhiteSpace(workspace))
        {
            await _notificationService.NotifyWarning("No workspace specified", "Workspace");
            return;
        }

        try
        {
            await GetWorkspacesToolViewModel().ShowWorkspaceDetailsAsync(workspace, readOnly: true);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to show workspace details for {Workspace}", workspace);
            await _notificationService.NotifyError(ex, "Failed to show workspace details");
        }
    }

    /// <inheritdoc />
    public async Task OpenSubmittedChangeAsync(string changeNumber, bool bindToSingleInstance = false)
    {
        if (string.IsNullOrWhiteSpace(changeNumber))
        {
            await _notificationService.NotifyWarning("No change number specified");
            return;
        }

        ChangeDetailsToolViewModel changeDetailsToolViewModel = GetChangeDetailsToolViewModel();
        GetDockFactory().ShowTool(changeDetailsToolViewModel);

        if (bindToSingleInstance)
        {
            await changeDetailsToolViewModel.ShowPreviewAsync(changeNumber);
            return;
        }

        await changeDetailsToolViewModel.OpenSnapshotAsync(changeNumber);
    }

    /// <inheritdoc />
    public Task OpenSubmittedChangeAsync(ChangeRecord changeRecord, bool bindToSingleInstance = false) =>
        OpenSubmittedChangeAsync(changeRecord.Change, bindToSingleInstance);

    /// <inheritdoc />
    public Task OpenSubmittedChangeByIdAsync(long changeId) =>
        OpenSubmittedChangeAsync(changeId.ToString());

    /// <inheritdoc />
    public async Task ShowBlameAsync(BlameRequest request)
    {
        if (request == null)
        {
            await _notificationService.NotifyWarning("No blame request was provided.", "Blame");
            return;
        }

        DockFactory dockFactory = GetDockFactory();
        BlameToolViewModel blameToolViewModel = dockFactory.GetBlameTool();
        dockFactory.ShowTool(blameToolViewModel);
        await blameToolViewModel.OpenRequestAsSnapshotAsync(request);
    }

    private NavToolViewModel GetNavToolViewModel() => _navToolViewModelFactory();

    private HistoryToolViewModel GetHistoryToolViewModel() => _historyToolViewModelFactory();

    private WorkspacesToolViewModel GetWorkspacesToolViewModel() => _workspacesToolViewModelFactory();

    private UsersToolViewModel GetUsersToolViewModel() => _usersToolViewModelFactory();

    private ChangeDetailsToolViewModel GetChangeDetailsToolViewModel() => _changeDetailsToolViewModelFactory();

    private CodeReviewToolViewModel GetCodeReviewToolViewModel() => _codeReviewToolViewModelFactory();

    private RevisionGraphToolViewModel GetRevisionGraphToolViewModel() => _revisionGraphToolViewModelFactory();

    private DockFactory GetDockFactory() => _dockFactoryFactory();

    private static string NormalizeNavigatorDepotPath(string path)
    {
        string normalized = path.Trim();
        while (normalized.EndsWith("/", StringComparison.Ordinal))
        {
            normalized = normalized[..^1];
        }

        if (normalized.EndsWith("/...", StringComparison.Ordinal))
        {
            normalized = normalized[..^4];
        }

        return normalized;
    }

    internal static string ResolveNavigatorDepotPath(FStatRecord record, string fallbackPath)
    {
        if (record.IsDirectory && !string.IsNullOrWhiteSpace(record.Dir))
        {
            return record.Dir;
        }

        if (!record.IsDirectory && !string.IsNullOrWhiteSpace(record.DepotFile))
        {
            return record.DepotFile;
        }

        return fallbackPath;
    }

    /// <inheritdoc />
    public Task OpenReviewAsync(int reviewId)
    {
        if (reviewId <= 0) return Task.CompletedTask;

        try
        {
            CodeReviewToolViewModel codeReviewTool = GetCodeReviewToolViewModel();
            GetDockFactory().ShowTool(codeReviewTool);
            codeReviewTool.QueueReviewRequest(reviewId);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open review {ReviewId} in Code Review tool", reviewId);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task ShowInSwarmAsync(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            await _notificationService.NotifyWarning("No path specified", "Show In Swarm");
            return;
        }

        if (!_swarmConnection.IsConfigured)
        {
            await _notificationService.NotifyWarning("Swarm is not configured.", "Show In Swarm");
            return;
        }

        _swarmBrowser.OpenFileInBrowser(depotPath);
    }
}
