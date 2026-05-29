using Avalonia.Media.Imaging;
using B4U.Perforce;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.Configuration;
using ReactiveUI;
using System;
using System.Collections.Specialized;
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

    private readonly ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly IUserAvatarService _avatarService;
    private readonly UserSettings _userSettings;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly IOnboardingService _onboardingService;
    private readonly IDocumentationService _documentationService;
    private ConnectionInfo? _selectedConnection;
    private bool _isSyncingSelectedConnection;

    public HeaderStatusViewModel(
        ILogger logger,
        AppState appState,
        UserSettings userSettings,
        ConnectionManager connectionManager,
        INotificationService notificationService,
        IDialogService dialogService,
        IUserAvatarService avatarService,
        IRefreshCoordinator refreshCoordinator,
        IOnboardingService onboardingService,
        IDocumentationService documentationService)
    {
        _logger = logger;
        _notificationService = notificationService;
        _dialogService = dialogService;
        _avatarService = avatarService;
        _userSettings = userSettings;
        _refreshCoordinator = refreshCoordinator;
        _onboardingService = onboardingService;
        _documentationService = documentationService;
        AppState = appState;
        ConnManager = connectionManager;

        IsCompactMode = _userSettings.IsCompactMode;
        HasAvailableConnections = ConnManager.AvailableConnections.Count > 0;

        _userSettings.WhenAnyValue(us => us.IsCompactMode).Subscribe(isCompact =>
        {
            IsCompactMode = isCompact;
        });

        ConnManager.AvailableConnections.CollectionChanged += OnAvailableConnectionsChanged;

        // Load avatar when connection changes
        ConnManager.WhenAnyValue(cm => cm.ActiveConnection)
            .Where(conn => conn != null)
            .Throttle(TimeSpan.FromMilliseconds(500))
            .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => LoadCurrentUserAvatarAsync());

        ConnManager.WhenAnyValue(cm => cm.ActiveConnection)
            .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(connection =>
            {
                _isSyncingSelectedConnection = true;
                SelectedConnection = connection;
                _isSyncingSelectedConnection = false;
            });

        // Initial load if already connected
        if (ConnManager.ActiveConnection != null)
        {
            LoadCurrentUserAvatarAsync();
        }
    }

    private void OnAvailableConnectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        HasAvailableConnections = ConnManager.AvailableConnections.Count > 0;
    }

    public ConnectionInfo? SelectedConnection
    {
        get => _selectedConnection;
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
        await _documentationService.OpenAsync("docfx/index.html");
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
        }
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
