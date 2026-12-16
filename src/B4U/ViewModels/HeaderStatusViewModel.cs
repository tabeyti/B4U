using Avalonia.Media.Imaging;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.Configuration;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using ReactiveUI.SourceGenerators;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels;

public partial class HeaderStatusViewModel : ViewModelBase
{
    [Reactive] private AppState _appState;
    [Reactive] private ConnectionManager _connManager;
    [Reactive] private bool _isCompactMode = false;
    [Reactive] private Bitmap? _currentUserAvatar;
    [Reactive] private bool _isLoadingAvatar;
    [Reactive] private bool _hasAvailableConnections;
    [Reactive] private bool _isLoadingWorkspaces;

    public ObservableCollection<WorkspaceRecord> HeaderWorkspaceOptions { get; } = [];

    private readonly PerforceService _perforceService;
    private readonly ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly IUserAvatarService _avatarService;
    private readonly UserSettings _userSettings;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly IOnboardingService _onboardingService;
    private readonly IDocumentationService _documentationService;
    private readonly IDiagnosticsToolLauncher _diagnosticsToolLauncher;
    private readonly DiagnosticsTelemetryService _diagnosticsTelemetryService;
    private ConnectionInfo? _selectedConnection;
    private WorkspaceRecord? _selectedWorkspace;
    private bool _isSyncingSelectedConnection;
    private bool _isSyncingSelectedWorkspace;

    public HeaderStatusViewModel(
        ILogger logger,
        AppState appState,
        UserSettings userSettings,
        PerforceService perforceService,
        ConnectionManager connectionManager,
        INotificationService notificationService,
        IDialogService dialogService,
        IUserAvatarService avatarService,
        IRefreshCoordinator refreshCoordinator,
        IOnboardingService onboardingService,
        IDocumentationService documentationService,
        IDiagnosticsToolLauncher diagnosticsToolLauncher,
        DiagnosticsTelemetryService diagnosticsTelemetryService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _dialogService = dialogService;
        _avatarService = avatarService;
        _userSettings = userSettings;
        _refreshCoordinator = refreshCoordinator;
        _onboardingService = onboardingService;
        _documentationService = documentationService;
        _diagnosticsToolLauncher = diagnosticsToolLauncher;
        _diagnosticsTelemetryService = diagnosticsTelemetryService;
        AppState = appState;
        ConnManager = connectionManager;

        IsCompactMode = _userSettings.IsCompactMode;
        IsDiagnosticsTelemetryRunning = _diagnosticsTelemetryService.IsRunning;
        HasAvailableConnections = ConnManager.AvailableConnections.Count > 0;

        _userSettings.WhenAnyValue(us => us.IsCompactMode).Subscribe(isCompact =>
        {
            IsCompactMode = isCompact;
        });

        ConnManager.AvailableConnections.CollectionChanged += OnAvailableConnectionsChanged;
        _diagnosticsTelemetryService.StateChanged += OnDiagnosticsTelemetryStateChanged;

        // Load avatar when connection changes
        ConnManager.WhenAnyValue(cm => cm.ActiveConnection)
            .Where(conn => conn != null)
            .Throttle(TimeSpan.FromMilliseconds(500))
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => LoadCurrentUserAvatarAsync());

        ConnManager.WhenAnyValue(cm => cm.ActiveConnection)
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(connection =>
            {
                _isSyncingSelectedConnection = true;
                SelectedConnection = connection;
                _isSyncingSelectedConnection = false;
                _ = LoadHeaderWorkspacesAsync();
            });

        AppState.WhenAnyValue(app => app.UserInfo)
            .Throttle(TimeSpan.FromMilliseconds(250))
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_info =>
            {
                _ = LoadHeaderWorkspacesAsync();
            });

        // Initial load if already connected
        if (ConnManager.ActiveConnection != null)
        {
            LoadCurrentUserAvatarAsync();
            _ = LoadHeaderWorkspacesAsync();
        }
    }

    private void OnAvailableConnectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        HasAvailableConnections = ConnManager.AvailableConnections.Count > 0;
    }

    private void OnDiagnosticsTelemetryStateChanged(object? sender, EventArgs e)
    {
        IsDiagnosticsTelemetryRunning = _diagnosticsTelemetryService.IsRunning;
    }

    /// <summary>
    /// Gets a value indicating whether B4U is currently exporting diagnostics telemetry.
    /// </summary>
    [Reactive] private bool _isDiagnosticsTelemetryRunning;

    public ConnectionInfo? SelectedConnection
    {
        get => _selectedConnection;
        // Setter intentionally switches the active connection when a user chooses a non-active item.
        set
        {
            if (ReferenceEquals(_selectedConnection, value))
            {
                return;
            }

            this.RaiseAndSetIfChanged(ref _selectedConnection, value);

            if (_isSyncingSelectedConnection || value == null || value.IsActive)
            {
                return;
            }

            SwitchConnectionCommand.Execute(value)
                .Subscribe(
                    _ => { },
                    ex => _logger.Warning(ex, "Failed to switch active connection from header combo box."));
        }
    }

    public WorkspaceRecord? SelectedWorkspace
    {
        get => _selectedWorkspace;
        // Setter intentionally routes user selection through the workspace switch command.
        set
        {
            if (!_isSyncingSelectedWorkspace && value is { IsCurrentWorkspace: false })
            {
                SwitchWorkspaceCommand.Execute(value)
                    .Subscribe(
                        _ => { },
                        ex => _logger.Warning(ex, "Failed to switch active workspace from header combo box."));
                this.RaisePropertyChanged(nameof(SelectedWorkspace));
                return;
            }

            if (ReferenceEquals(_selectedWorkspace, value))
            {
                return;
            }

            this.RaiseAndSetIfChanged(ref _selectedWorkspace, value);
        }
    }

    private async void LoadCurrentUserAvatarAsync()
    {
        try
        {
            IsLoadingAvatar = true;
            CurrentUserAvatar = await _avatarService.GetCurrentUserAvatarAsync(48);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to load current user avatar");
            CurrentUserAvatar = null;
        }
        finally
        {
            IsLoadingAvatar = false;
        }
    }

    private async Task LoadHeaderWorkspacesAsync()
    {
        if (ConnManager.ActiveConnection == null)
        {
            HeaderWorkspaceOptions.Clear();
            SyncSelectedWorkspaceToActiveClient();
            return;
        }

        try
        {
            IsLoadingWorkspaces = true;
            IReadOnlyList<WorkspaceRecord> workspaces = await QueryHeaderWorkspacesAsync(_perforceService);
            string currentClient = ConnManager.ActiveConnection.Client;
            string currentServerId = AppState.UserInfo?.ServerId ?? string.Empty;

            WorkspaceRecord[] validWorkspaces = workspaces
                .Where(workspace => IsValidWorkspaceForActiveServer(workspace, currentServerId))
                .OrderBy(workspace => workspace.Client, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            HeaderWorkspaceOptions.Clear();
            foreach (WorkspaceRecord workspace in validWorkspaces)
            {
                workspace.IsCurrentWorkspace = string.Equals(
                    workspace.Client,
                    currentClient,
                    StringComparison.OrdinalIgnoreCase);
                HeaderWorkspaceOptions.Add(workspace);
            }

            SyncSelectedWorkspaceToActiveClient();
        }
        catch (OperationCanceledException)
        {
            _logger.Information("Header workspace list refresh was cancelled");
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to load header workspace list");
        }
        finally
        {
            IsLoadingWorkspaces = false;
        }
    }

    internal static Task<IReadOnlyList<WorkspaceRecord>> QueryHeaderWorkspacesAsync(PerforceService perforceService)
    {
        return perforceService.WorkspacesAsync(perforceService.User);
    }

    private static bool IsValidWorkspaceForActiveServer(WorkspaceRecord workspace, string currentServerId)
    {
        if (string.IsNullOrEmpty(currentServerId) || string.IsNullOrEmpty(workspace.ServerId))
        {
            return true;
        }

        return string.Equals(workspace.ServerId, currentServerId, StringComparison.OrdinalIgnoreCase);
    }

    private void SyncSelectedWorkspaceToActiveClient()
    {
        string currentClient = ConnManager.ActiveConnection?.Client ?? string.Empty;
        WorkspaceRecord? selected = HeaderWorkspaceOptions.FirstOrDefault(workspace =>
            string.Equals(workspace.Client, currentClient, StringComparison.OrdinalIgnoreCase));

        _isSyncingSelectedWorkspace = true;
        SelectedWorkspace = selected;
        _isSyncingSelectedWorkspace = false;
    }

    [ReactiveCommand]
    private async Task OpenSettings()
    {
        await _dialogService.ShowSettingsDialogAsync();
    }

    [ReactiveCommand]
    private async Task OpenConnectionManager()
    {
        await _dialogService.ShowConnectionManagerDialogAsync();
    }

    [ReactiveCommand]
    private async Task OpenExternalToolsManager()
    {
        await _dialogService.ShowExternalToolsDialogAsync();
    }

    [ReactiveCommand]
    private async Task OpenGettingStarted()
    {
        await _onboardingService.ShowOnboardingAsync(force: true);
    }

    [ReactiveCommand]
    private async Task OpenDocumentation()
    {
        await _documentationService.OpenAsync("docs/index.html");
    }

    [ReactiveCommand]
    private async Task SwitchConnection(ConnectionInfo? connection)
    {
        if (connection == null || connection.IsActive)
        {
            return;
        }

        bool switched = await ConnManager.SwitchToConnectionAsync(connection);
        if (!switched)
        {
            await _notificationService.NotifyWarning($"Failed to switch to connection '{connection.Name}'.");
            return;
        }

        await LoadHeaderWorkspacesAsync();
    }

    [ReactiveCommand]
    private async Task SwitchWorkspace(WorkspaceRecord? workspace)
    {
        if (workspace == null || workspace.IsCurrentWorkspace)
        {
            return;
        }

        string? previousWorkspace = ConnManager.ActiveConnection?.Client;
        try
        {
            IsLoadingWorkspaces = true;
            bool switched = await ConnManager.SwitchWorkspaceAsync(workspace.Client);
            if (!switched)
            {
                await _notificationService.NotifyWarning($"Failed to switch to workspace '{workspace.Client}'.");
                SyncSelectedWorkspaceToActiveClient();
                return;
            }

            await _refreshCoordinator.RefreshVisibleToolsAsync();
            await LoadHeaderWorkspacesAsync();
        }
        catch (OperationCanceledException)
        {
            await RestorePreviousWorkspaceAsync(previousWorkspace);
            await LoadHeaderWorkspacesAsync();
            await _notificationService.NotifyInfo("Workspace switch cancelled.", "Switch Workspace");
        }
        catch (Exception ex)
        {
            await RestorePreviousWorkspaceAsync(previousWorkspace);
            await LoadHeaderWorkspacesAsync();
            _logger.Error(ex, "Failed to switch to workspace {Workspace}", workspace.Client);
            await _notificationService.NotifyError(ex, "Failed to switch workspace");
        }
        finally
        {
            IsLoadingWorkspaces = false;
        }
    }

    private async Task RestorePreviousWorkspaceAsync(string? previousWorkspace)
    {
        if (string.IsNullOrWhiteSpace(previousWorkspace)
            || string.Equals(ConnManager.ActiveConnection?.Client, previousWorkspace, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            await ConnManager.SwitchWorkspaceAsync(previousWorkspace);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to restore workspace {Workspace}", previousWorkspace);
        }
    }

    [ReactiveCommand]
    private Task OpenDiagnostics()
    {
        return _diagnosticsToolLauncher.LaunchAsync();
    }

    [ReactiveCommand]
    private async Task Refresh()
    {
        try
        {
            await _refreshCoordinator.RefreshVisibleToolsAsync();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Header refresh failed");
            await _notificationService.NotifyError(ex, "Refresh failed");
        }
    }
}
