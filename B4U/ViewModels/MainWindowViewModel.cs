using System;
using System.Collections.Generic;
using System.IO;
using Dock.Model.Controls;
using Dock.Model.Core;
using B4U.Configuration;
using B4U.Configurations;
using B4U.Models;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using Avalonia.Threading;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    public const string LocalHost = "LocalHost";

    [Reactive] private IRootDock? _layout;

    public string DepotViewHost => "DepotViewHost";
    public INotificationService NotificationService { get; }
    public LayoutSettings LayoutSettings { get; }
    public SearchToolViewModel SearchToolViewModel { get; }
    public HeaderStatusViewModel HeaderStatusViewModel { get; }
    public NavToolViewModel NavToolViewModel { get; }
    public PathBarViewModel PathBarViewModel { get; }
    public PendingViewModel PendingViewModel { get; }
    public BookmarkToolViewModel BookmarkToolViewModel { get; }
    public AppState AppState { get; }
    public ProgressQueueViewModel ProgressQueueViewModel { get; }
    public CommandLogViewModel CommandLogViewModel { get; }

    public ToolSwitcherViewModel ToolSwitcher { get; }
    public ToolPaletteViewModel ToolPalette { get; }
    public GoToSpecViewModel GoToSpec { get; }
    public LayoutSidebarViewModel LayoutSidebar { get; }
    public ToolSidebarViewModel ToolSidebar { get; }

    public Interaction<bool, bool> ApplicationShutdownInteraction { get; } = new();

    [Reactive] private bool _isDepotViewVisible = false;
    [Reactive] private object? _selectedPageContent;
    [Reactive] private PageViewModel? _selectedPage;
    [Reactive] private bool _hasActiveCommands;
    [Reactive] private int _activeCommandCount;
    [Reactive] private string _activeCommandsTooltip = "Open command log";

    private readonly ILogger _logger;
    private readonly DockFactory _dockFactory;
    private readonly IDialogService _dialogService;
    private readonly IDockSerializer _dockSerializer;
    private readonly IDockState _dockState;
    private readonly ConnectionManager _connectionManager;
    private readonly ILayoutService _layoutService;
    private readonly ICommandLogService _commandLogService;
    private readonly ISwarmCommandLogService _swarmCommandLogService;
    private readonly IToolCatalogService _toolCatalogService;
    private readonly UserSettings _userSettings;


    public MainWindowViewModel(
        ILogger logger,
        LayoutSettings layoutSettings,
        INotificationService notificationService,
        SearchToolViewModel searchToolViewModel,
        HeaderStatusViewModel headerStatusViewModel,
        NavToolViewModel navToolViewModel,
        PathBarViewModel pathBarViewModel,
        PendingViewModel pendingViewModel,
        BookmarkToolViewModel bookmarkToolViewModel,
        IDialogService dialogService,
        DockFactory dockFactory,
        IDockSerializer dockSerializer,
        IDockState dockState,
        UserSettings userSettings,
        ProgressQueueViewModel progressQueueViewModel,
        CommandLogViewModel commandLogViewModel,
        ConnectionManager connectionManager,
        ToolSwitcherViewModel toolSwitcherViewModel,
        ToolPaletteViewModel toolPaletteViewModel,
        GoToSpecViewModel goToSpecViewModel,
        LayoutSidebarViewModel layoutSidebarViewModel,
        ToolSidebarViewModel toolSidebarViewModel,
        ILayoutService layoutService,
        ICommandLogService commandLogService,
        ISwarmCommandLogService swarmCommandLogService,
        IToolCatalogService toolCatalogService,
        AppState appState)
    {
        _logger = logger;
        SearchToolViewModel = searchToolViewModel;
        HeaderStatusViewModel = headerStatusViewModel;
        NavToolViewModel = navToolViewModel;
        PathBarViewModel = pathBarViewModel;
        PendingViewModel = pendingViewModel;
        AppState = appState;
        ProgressQueueViewModel = progressQueueViewModel;
        CommandLogViewModel = commandLogViewModel;
        ToolSwitcher = toolSwitcherViewModel;
        ToolPalette = toolPaletteViewModel;
        GoToSpec = goToSpecViewModel;
        LayoutSidebar = layoutSidebarViewModel;
        ToolSidebar = toolSidebarViewModel;
        BookmarkToolViewModel = bookmarkToolViewModel;
        _dialogService = dialogService;
        _layoutService = layoutService;
        _commandLogService = commandLogService;
        _swarmCommandLogService = swarmCommandLogService;
        _toolCatalogService = toolCatalogService;
        _userSettings = userSettings;

        LayoutSettings = layoutSettings;
        NotificationService = notificationService;
        _dockFactory = dockFactory;
        _dockSerializer = dockSerializer;
        _dockState = dockState;
        _connectionManager = connectionManager;

        SelectedPageContent = PendingViewModel;

        LoadLayout();

        // Subscribe to layout changes to reload the dock
        _layoutService.ActiveLayoutChanged += OnActiveLayoutChanged;
        _commandLogService.ActiveCommandsChanged += OnActiveCommandsChanged;
        _swarmCommandLogService.ActiveRequestsChanged += OnActiveCommandsChanged;
        _userSettings.WhenAnyValue(settings => settings.LayoutListLocation)
            .Subscribe(_ => RaiseShellBarLocationPropertiesChanged());
        _userSettings.WhenAnyValue(settings => settings.ToolListLocation)
            .Subscribe(_ => RaiseShellBarLocationPropertiesChanged());

        UpdateActiveCommandsState();
    }

    public bool IsLayoutListLeft => _userSettings.LayoutListLocation == ShellBarLocation.Left;
    public bool IsLayoutListRight => _userSettings.LayoutListLocation == ShellBarLocation.Right;
    public bool IsLayoutListHeaderStatus => _userSettings.LayoutListLocation == ShellBarLocation.HeaderStatus;
    public bool IsToolListLeft => _userSettings.ToolListLocation == ShellBarLocation.Left;
    public bool IsToolListRight => _userSettings.ToolListLocation == ShellBarLocation.Right;
    public bool IsToolListHeaderStatus => _userSettings.ToolListLocation == ShellBarLocation.HeaderStatus;

    private void RaiseShellBarLocationPropertiesChanged()
    {
        this.RaisePropertyChanged(nameof(IsLayoutListLeft));
        this.RaisePropertyChanged(nameof(IsLayoutListRight));
        this.RaisePropertyChanged(nameof(IsLayoutListHeaderStatus));
        this.RaisePropertyChanged(nameof(IsToolListLeft));
        this.RaisePropertyChanged(nameof(IsToolListRight));
        this.RaisePropertyChanged(nameof(IsToolListHeaderStatus));
    }

    [ReactiveCommand]
    private void OpenCommandLog()
    {
        _dockFactory.ShowTool(CommandLogViewModel);
    }

    [ReactiveCommand]
    private async Task ShowProgressDetails()
    {
        if (!ProgressQueueViewModel.CanShowDetails)
        {
            return;
        }

        await _dialogService.ShowProgressQueueDialogAsync(ProgressQueueViewModel);
    }

    /// <summary>
    /// Attempts to load a previously saved dock layout from LayoutSettings.
    /// Falls back to the default layout if no saved layout exists or deserialization fails.
    /// </summary>
    private void LoadLayout()
    {
        // Load the active layout from the layout service
        var activeLayout = LayoutSettings.ActiveLayout;
        LoadLayoutFromDefinition(activeLayout);

        // Migrate legacy inline JSON-in-JSON payload to the dedicated file format.
        if (!string.IsNullOrWhiteSpace(LayoutSettings.DockLayoutJson))
        {
            string? legacyJson = LayoutSettings.DockLayoutJson;
            if (!string.IsNullOrWhiteSpace(legacyJson))
            {
                LayoutSettings.SaveDockLayoutJson(activeLayout, legacyJson);
                LayoutSettings.DockLayoutJson = null;
                LayoutSettings.Save();
                _logger.Information("Migrated legacy dock layout to layout-specific file");
            }
        }
    }

    /// <summary>
    /// Saves the current dock layout to LayoutSettings.
    /// </summary>
    public void SaveLayout()
    {
        if (Layout is not { })
            return;

        try
        {
            _dockState.Save(Layout);
            string serializedLayout = _dockSerializer.Serialize(Layout);
            var activeLayout = LayoutSettings.ActiveLayout;
            LayoutSettings.SaveDockLayoutJson(activeLayout, serializedLayout);
            LayoutSettings.Save();
            _logger.Information("Dock layout saved for: {LayoutName}", activeLayout.Name);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to save dock layout");
        }
    }

    [ReactiveCommand]
    public async void Debug()
    {
        var conn = _connectionManager.AvailableConnections[0] == _connectionManager.ActiveConnection ? _connectionManager.AvailableConnections[1] : _connectionManager.AvailableConnections[0];

        await _connectionManager.SwitchToConnectionAsync(conn);
        await NavToolViewModel.Initialize();
    }

    /// <summary>
    /// Handles layout changes by reloading the dock with the new layout's state.
    /// </summary>
    private void OnActiveLayoutChanged(object? sender, LayoutDefinition newLayout)
    {
        _logger.Information("Switching to layout: {LayoutName}", newLayout.Name);
        LoadLayoutFromDefinition(newLayout);
    }

    /// <summary>
    /// Loads the dock layout for a specific layout definition.
    /// </summary>
    private void LoadLayoutFromDefinition(LayoutDefinition layoutDefinition)
    {
        string? dockLayoutJson = LayoutSettings.LoadDockLayoutJson(layoutDefinition);

        if (!string.IsNullOrWhiteSpace(dockLayoutJson))
        {
            try
            {
                using var stream = new MemoryStream(
                    System.Text.Encoding.UTF8.GetBytes(dockLayoutJson));
                var restoredLayout = _dockSerializer.Load<IRootDock?>(stream);
                if (restoredLayout is { })
                {
                    List<(IDock Dock, IDockable ActiveDockable)> activeDockables = CaptureActiveDockables(restoredLayout);
                    _dockFactory.InitLayout(restoredLayout);
                    _dockState.Restore(restoredLayout);
                    RestoreActiveDockables(activeDockables);
                    Layout = restoredLayout;
                    ToolSwitcher.Initialize(_toolCatalogService.DockableTools.Select(definition => definition.Tool).ToArray());
                    ToolSwitcher.AttachLayout(restoredLayout);

                    // Update the layout service with the current layout reference
                    if (_layoutService is LayoutService layoutService)
                    {
                        layoutService.SetCurrentLayout(restoredLayout);
                    }

                    _logger.Information("Dock layout restored for: {LayoutName}", layoutDefinition.Name);
                    return;
                }
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Failed to restore dock layout for {LayoutName}, falling back to default", layoutDefinition.Name);
            }
        }

        // Create default layout if no saved state exists
        Layout = _dockFactory.CreateLayout();
        if (Layout is { })
        {
            _dockFactory.InitLayout(Layout);

            // Update the layout service with the current layout reference
            if (_layoutService is LayoutService layoutService)
            {
                layoutService.SetCurrentLayout(Layout);
            }

            if (Layout is { } root)
            {
                root.Navigate.Execute("Home");
                ToolSwitcher.Initialize(_toolCatalogService.DockableTools.Select(definition => definition.Tool).ToArray());
                ToolSwitcher.AttachLayout(root);
            }
        }
    }

    private static List<(IDock Dock, IDockable ActiveDockable)> CaptureActiveDockables(IRootDock rootDock)
    {
        List<(IDock Dock, IDockable ActiveDockable)> activeDockables = [];
        CaptureActiveDockablesRecursive(rootDock, activeDockables);
        return activeDockables;
    }

    private static void CaptureActiveDockablesRecursive(IDock dock, List<(IDock Dock, IDockable ActiveDockable)> activeDockables)
    {
        if (dock.ActiveDockable is { } activeDockable)
        {
            activeDockables.Add((dock, activeDockable));
        }

        if (dock.VisibleDockables is { } visibleDockables)
        {
            foreach (IDockable dockable in visibleDockables)
            {
                if (dockable is IDock childDock)
                {
                    CaptureActiveDockablesRecursive(childDock, activeDockables);
                }
            }
        }

        if (dock is IRootDock rootDock && rootDock.Windows is { } windows)
        {
            foreach (IDockWindow window in windows)
            {
                if (window.Layout is { } windowLayout)
                {
                    CaptureActiveDockablesRecursive(windowLayout, activeDockables);
                }
            }
        }
    }

    private static void RestoreActiveDockables(List<(IDock Dock, IDockable ActiveDockable)> activeDockables)
    {
        foreach ((IDock dock, IDockable activeDockable) in activeDockables)
        {
            // Ensure the active dockable still belongs to this dock before restoring selection.
            if (ReferenceEquals(activeDockable.Owner, dock))
            {
                dock.ActiveDockable = activeDockable;
            }
        }
    }

    private void OnActiveCommandsChanged(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(UpdateActiveCommandsState);
    }

    private void UpdateActiveCommandsState()
    {
        int p4Count = _commandLogService.ActiveCommandCount;
        int swarmCount = _swarmCommandLogService.ActiveRequestCount;
        ActiveCommandCount = p4Count + swarmCount;
        HasActiveCommands = ActiveCommandCount > 0;

        if (p4Count > 0 && swarmCount > 0)
        {
            ActiveCommandsTooltip = $"{p4Count} P4 + {swarmCount} Swarm commands running. Open command log.";
        }
        else if (swarmCount > 0)
        {
            ActiveCommandsTooltip = swarmCount == 1
                ? "1 Swarm request is running. Open command log."
                : $"{swarmCount} Swarm requests are running. Open command log.";
        }
        else
        {
            ActiveCommandsTooltip = ActiveCommandCount == 1
                ? "1 command is still running. Open command log."
                : $"{ActiveCommandCount} commands are still running. Open command log.";
        }
    }
}

public class PageViewModel
{
    public string Title { get; }
    public string Icon { get; }
    public ViewModelBase? ViewModel { get; }
    public PageViewModel(string title, string icon, ViewModelBase? viewModel)
    {
        Title = title;
        Icon = icon;
        ViewModel = viewModel;
    }
}
