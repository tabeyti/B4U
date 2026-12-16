using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Threading;
using B4U.Configuration;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using Optris.Icons.Avalonia;
using Splat;
using System;
using System.Linq;
using ILogger = Serilog.ILogger;

namespace B4U.Services;

/// <summary>
/// System tray integration for the desktop host.
/// </summary>
public sealed class TrayIconService : ITrayIconService
{
    private readonly ILogger _logger;
    private readonly UserSettings _userSettings;
    private readonly ConnectionManager _connectionManager;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly IDialogService _dialogService;
    private readonly ProgressQueueViewModel _progressQueueViewModel;
    private readonly DockFactory _dockFactory;
    private readonly PendingViewModel _pendingViewModel;
    private readonly CommandLogViewModel _commandLogViewModel;

    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private TrayIcon? _trayIcon;
    private NativeMenu? _menu;
    private bool _isStarted;
    private bool _isSwitchingConnection;

    public TrayIconService(
        ILogger logger,
        UserSettings userSettings,
        ConnectionManager connectionManager,
        IRefreshCoordinator refreshCoordinator,
        IDialogService dialogService,
        ProgressQueueViewModel progressQueueViewModel,
        DockFactory dockFactory,
        PendingViewModel pendingViewModel,
        CommandLogViewModel commandLogViewModel)
    {
        _logger = logger;
        _userSettings = userSettings;
        _connectionManager = connectionManager;
        _refreshCoordinator = refreshCoordinator;
        _dialogService = dialogService;
        _progressQueueViewModel = progressQueueViewModel;
        _dockFactory = dockFactory;
        _pendingViewModel = pendingViewModel;
        _commandLogViewModel = commandLogViewModel;
    }

    /// <inheritdoc />
    public bool IsAvailable => _trayIcon is { IsVisible: true };

    /// <inheritdoc />
    public void Start(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (_isStarted)
        {
            return;
        }

        _desktop = desktop;
        _isStarted = true;

        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                _trayIcon = new TrayIcon
                {
                    Icon = CreateTrayWindowIcon(),
                    ToolTipText = BuildToolTip(),
                    IsVisible = true
                };
                _trayIcon.Clicked += (_, _) => ShowMainWindow();

                _menu = new NativeMenu();
                _menu.NeedsUpdate += (_, _) => RebuildMenu();
                _trayIcon.Menu = _menu;
                RebuildMenu();

                if (_userSettings.SystemTray?.StartMinimizedToTray == true)
                {
                    HideMainWindowToTray();
                }

                _logger.Information("System tray started");
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Failed to initialize system tray");
                Stop();
            }
        });
    }

    /// <inheritdoc />
    public void Stop()
    {
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.IsVisible = false;
                    _trayIcon.Dispose();
                    _trayIcon = null;
                }

                _menu = null;
                _isStarted = false;
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Error while stopping tray");
            }
        });
    }

    /// <inheritdoc />
    public void ShowMainWindow()
    {
        Window? window = _desktop?.MainWindow;
        if (window == null)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            window.Show();
            if (window.WindowState == WindowState.Minimized)
            {
                window.WindowState = WindowState.Normal;
            }

            window.Activate();
        });
    }

    /// <inheritdoc />
    public void HideMainWindowToTray()
    {
        Window? window = _desktop?.MainWindow;
        if (window == null)
        {
            return;
        }

        Dispatcher.UIThread.Post(window.Hide);
    }

    /// <inheritdoc />
    public void ExitApplication()
    {
        Locator.Current.GetService<ITrayWindowService>()?.RequestExit();
        _desktop?.Shutdown();
    }

    /// <inheritdoc />
    public void Refresh()
    {
        if (_trayIcon == null)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            _trayIcon.ToolTipText = BuildToolTip();
            RebuildMenu();
        });
    }

    private string BuildToolTip()
    {
        var active = _connectionManager.ActiveConnection;
        if (active == null)
        {
            return "B4U\nNo active connection";
        }

        if (_progressQueueViewModel.HasActiveProgress && _progressQueueViewModel.ActiveProgress != null)
        {
            return $"B4U\n{_progressQueueViewModel.ActiveProgress.Title}\n{active.User}@{active.Client}";
        }

        return $"B4U\n{active.Name}\n{active.User}@{active.Client}";
    }

    private void RebuildMenu()
    {
        if (_menu == null)
        {
            return;
        }

        _menu.Items.Clear();

        _menu.Items.Add(CreateActionItem(IsMainWindowVisible() ? "Hide B4U" : "Open B4U", async () =>
        {
            if (IsMainWindowVisible())
            {
                HideMainWindowToTray();
            }
            else
            {
                ShowMainWindow();
            }

            await System.Threading.Tasks.Task.CompletedTask;
        }));

        _menu.Items.Add(new NativeMenuItemSeparator());

        ConnectionInfo? active = _connectionManager.ActiveConnection;
        _menu.Items.Add(CreateDisabledItem(active == null
            ? "No active connection"
            : $"Connected: {active.Name} ({active.User}@{active.Client})"));

        _menu.Items.Add(CreateConnectionsMenu());
        _menu.Items.Add(CreateActionItem("Refresh Visible Tools", async () => await _refreshCoordinator.RefreshVisibleToolsAsync()));
        _menu.Items.Add(CreateActionItem("Pending Changes", async () =>
        {
            ShowMainWindow();
            _dockFactory.ShowTool(_pendingViewModel);
            await System.Threading.Tasks.Task.CompletedTask;
        }));
        _menu.Items.Add(CreateActionItem("Command Log", async () =>
        {
            ShowMainWindow();
            _dockFactory.ShowTool(_commandLogViewModel);
            await System.Threading.Tasks.Task.CompletedTask;
        }));
        _menu.Items.Add(CreateActionItem("Progress Details", async () =>
        {
            if (!_progressQueueViewModel.CanShowDetails)
            {
                return;
            }

            ShowMainWindow();
            await _dialogService.ShowProgressQueueDialogAsync(_progressQueueViewModel);
        }, enabled: _progressQueueViewModel.CanShowDetails));

        _menu.Items.Add(new NativeMenuItemSeparator());

        _menu.Items.Add(CreateActionItem("Settings...", async () =>
        {
            ShowMainWindow();
            await _dialogService.ShowSettingsDialogAsync();
        }));
        _menu.Items.Add(CreateActionItem("Manage Connections...", async () =>
        {
            ShowMainWindow();
            await _dialogService.ShowConnectionManagerDialogAsync();
        }));

        _menu.Items.Add(new NativeMenuItemSeparator());
        _menu.Items.Add(CreateActionItem("Exit B4U", async () =>
        {
            ExitApplication();
            await System.Threading.Tasks.Task.CompletedTask;
        }));
    }

    private NativeMenuItem CreateConnectionsMenu()
    {
        var parent = new NativeMenuItem("Switch Connection");
        var subMenu = new NativeMenu();
        parent.Menu = subMenu;

        foreach (ConnectionInfo connection in _connectionManager.AvailableConnections.ToList())
        {
            bool isActive = connection.IsActive;
            string title = isActive ? $"* {connection.Name}" : connection.Name;
            NativeMenuItem item = CreateActionItem(title, async () =>
            {
                if (_isSwitchingConnection)
                {
                    return;
                }

                _isSwitchingConnection = true;
                try
                {
                    bool switched = await _connectionManager.SwitchToConnectionAsync(connection);
                    if (!switched)
                    {
                        ShowMainWindow();
                    }
                }
                finally
                {
                    _isSwitchingConnection = false;
                    Refresh();
                }
            }, enabled: !_isSwitchingConnection && !isActive);
            subMenu.Items.Add(item);
        }

        return parent;
    }

    private static NativeMenuItem CreateDisabledItem(string title) =>
        new(title)
        {
            IsEnabled = false
        };

    private static NativeMenuItem CreateActionItem(string title, Func<System.Threading.Tasks.Task> action, bool enabled = true)
    {
        NativeMenuItem item = new(title)
        {
            IsEnabled = enabled
        };

        item.Click += async (_, _) => await action();
        return item;
    }

    private bool IsMainWindowVisible() => _desktop?.MainWindow?.IsVisible == true;

    private WindowIcon CreateTrayWindowIcon()
    {
        // Prefer docs-style app-relative resource paths first.
        string[] candidates =
        [
            "/Assets/icon.ico",
            "/Assets/32.png",
            "avares://B4U/Assets/icon.ico",
            "avares://B4U/Assets/32.png",
            "avares://B4U/Assets/16.png"
        ];

        Exception? last = null;
        foreach (string path in candidates)
        {
            try
            {
                return new WindowIcon(AssetLoader.Open(new Uri(path)));
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }

        _logger.Warning(last, "Tray icon resource load failed for all candidates");
        return new WindowIcon("avares://B4U/Assets/32.png");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Stop();
    }
}
