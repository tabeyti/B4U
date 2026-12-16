using System;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using ReactiveUI;
using B4U.State;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Streams;
using B4U.ViewModels;
using Serilog;

namespace B4U.Services.Lifecycle;

/// <summary>
/// Coordinates connection/session lifecycle reactions across tools and shared state.
/// </summary>
public class ConnectionSessionCoordinator : IConnectionSessionCoordinator
{
    private readonly ILogger _logger;
    private readonly AppState _appState;
    private readonly ConnectionManager _connectionManager;
    private readonly IFileOpenService _fileOpenService;
    private readonly PendingViewModel _pendingViewModel;
    private readonly NavToolViewModel _navToolViewModel;
    private readonly HistoryToolViewModel _historyToolViewModel;
    private readonly SearchToolViewModel _searchToolViewModel;
    private readonly UsersToolViewModel _usersToolViewModel;
    private readonly StreamsToolViewModel _streamsToolViewModel;
    private readonly LabelsToolViewModel _labelsToolViewModel;
    private readonly WorkspacesToolViewModel _workspacesToolViewModel;
    private readonly ICommandLogService _commandLogService;
    private readonly ISwarmConnectionState _swarmConnection;
    private readonly DockFactory _dockFactory;
    private readonly SemaphoreSlim _sessionRefreshGate = new(1, 1);
    private bool _started;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectionSessionCoordinator"/> class.
    /// </summary>
    public ConnectionSessionCoordinator(
        ILogger logger,
        AppState appState,
        ConnectionManager connectionManager,
        IFileOpenService fileOpenService,
        PendingViewModel pendingViewModel,
        NavToolViewModel navToolViewModel,
        HistoryToolViewModel historyToolViewModel,
        SearchToolViewModel searchToolViewModel,
        UsersToolViewModel usersToolViewModel,
        StreamsToolViewModel streamsToolViewModel,
        LabelsToolViewModel labelsToolViewModel,
        WorkspacesToolViewModel workspacesToolViewModel,
        ICommandLogService commandLogService,
        ISwarmConnectionState swarmConnection,
        DockFactory dockFactory)
    {
        _logger = logger;
        _appState = appState;
        _connectionManager = connectionManager;
        _fileOpenService = fileOpenService;
        _pendingViewModel = pendingViewModel;
        _navToolViewModel = navToolViewModel;
        _historyToolViewModel = historyToolViewModel;
        _searchToolViewModel = searchToolViewModel;
        _usersToolViewModel = usersToolViewModel;
        _streamsToolViewModel = streamsToolViewModel;
        _labelsToolViewModel = labelsToolViewModel;
        _workspacesToolViewModel = workspacesToolViewModel;
        _commandLogService = commandLogService;
        _swarmConnection = swarmConnection;
        _dockFactory = dockFactory;
    }

    /// <inheritdoc />
    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;

        _appState.WhenAnyValue(vm => vm.ActiveOpenInEditorFileRecord)
            .Subscribe(fileRecord => _fileOpenService.QueueDepotFileOpen(fileRecord));

        _connectionManager.WhenAnyValue(cm => cm.ActiveConnection)
            .Skip(1)
            .Subscribe(_ => OnConnectionVersionChanged());

        _workspacesToolViewModel.WorkspaceSwitchRequested += OnWorkspaceSwitchRequestedAsync;
    }

    private async void OnConnectionVersionChanged()
    {
        await _sessionRefreshGate.WaitAsync();
        try
        {
            await ClearConnectionScopedStateAsync();

            if (_connectionManager.ActiveConnection == null)
            {
                return;
            }

            await _pendingViewModel.Initialize();
            await _navToolViewModel.Initialize();
            await _usersToolViewModel.OnConnectionChangedAsync();
            await _streamsToolViewModel.OnConnectionChangedAsync();
            await _labelsToolViewModel.OnConnectionChangedAsync();
            await _workspacesToolViewModel.OnConnectionChangedAsync();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error refreshing after connection change");
        }
        finally
        {
            _sessionRefreshGate.Release();
        }
    }

    private async Task OnWorkspaceSwitchRequestedAsync(string newWorkspace)
    {
        await _sessionRefreshGate.WaitAsync();
        try
        {
            _logger.Information("Workspace switched to {Workspace}, refreshing dependent tools", newWorkspace);

            _appState.CurrentDepotPath = "/";
            _appState.CurrentLocalPath = string.Empty;
            _appState.ActiveFileRecord = null;
            _appState.ActiveChangeRecord = null;
            _appState.ActiveDescribeFile = null;
            _appState.ActiveOpenInEditorFileRecord = null;
            _appState.ActiveOpenedChangeFilePath = null;
            await _pendingViewModel.Initialize();
            await _navToolViewModel.Initialize();

            _historyToolViewModel.ResetForConnectionChange();
            _searchToolViewModel.ResetForConnectionChange();
            _dockFactory.ResetConnectionScopedTools();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error refreshing after workspace switch to {Workspace}", newWorkspace);
        }
        finally
        {
            _sessionRefreshGate.Release();
        }
    }

    private async Task ClearConnectionScopedStateAsync()
    {
        _appState.ActiveChangeRecord = null;
        _appState.ActiveDescribeFile = null;
        _appState.ActiveFileRecord = null;
        _appState.ActiveOpenInEditorFileRecord = null;
        _appState.ActiveOpenedChangeFilePath = null;
        _appState.ActiveStreamRecord = null;
        _appState.ActiveStreamPath = null;
        _appState.CurrentDepotPath = string.Empty;
        _appState.CurrentLocalPath = string.Empty;
        _historyToolViewModel.ResetForConnectionChange();
        _searchToolViewModel.ResetForConnectionChange();
        _pendingViewModel.ResetForConnectionChange();
        _usersToolViewModel.ResetForConnectionChange();
        _streamsToolViewModel.ResetForConnectionChange();
        _labelsToolViewModel.ResetForConnectionChange();
        _workspacesToolViewModel.ResetForConnectionChange();
        _dockFactory.ResetConnectionScopedTools();

        _commandLogService.Clear();
        await _swarmConnection.ResetForConnectionChangeAsync();
    }
}
