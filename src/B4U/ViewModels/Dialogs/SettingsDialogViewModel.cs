using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Styling;
using B4U;
using B4U.Common;
using B4U.Configuration;
using B4U.Models;
using B4U.Models.Notifications;
using B4U.Perforce;
using B4U.Services;
using B4U.Models.ContextMenus;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Semi.Avalonia;
using Serilog;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Known settings page identifiers.
/// </summary>
public enum SettingsPageId
{
    Appearance,
    Performance,
    Display,
    Animation,
    Diff,
    Merge,
    SystemTray,
    Notifications,
    ContextMenus,
    Tools
}

/// <summary>
/// Represents a selectable settings page in the settings dialog sidebar.
/// </summary>
public class SettingsPageOption
{
    public SettingsPageId Id { get; }
    public string Title { get; }
    public string Description { get; }
    public string IconKey { get; }

    public SettingsPageOption(SettingsPageId id, string title, string description, string iconKey)
    {
        Id = id;
        Title = title;
        Description = description;
        IconKey = iconKey;
    }
}

/// <summary>
/// Represents a selectable theme option in the settings dialog.
/// </summary>
public class ThemeOption
{
    public string Name { get; }
    public ThemeMode Mode { get; }
    public string Description { get; }

    public ThemeOption(string name, ThemeMode mode, string description)
    {
        Name = name;
        Mode = mode;
        Description = description;
    }
}

public class ContextMenuContextOption
{
    public ContextMenuContext Context { get; }
    public string Name { get; }

    public ContextMenuContextOption(ContextMenuContext context, string name)
    {
        Context = context;
        Name = name;
    }
}

public partial class ContextMenuCommandOption : ViewModelBase
{
    [Reactive] private bool _isVisible;

    public string Id { get; }
    public string Header { get; }
    public string Description { get; }
    public ContextMenuCommandImportance Importance { get; }

    public ContextMenuCommandOption(
        string id,
        string header,
        string description,
        ContextMenuCommandImportance importance,
        bool isVisible)
    {
        Id = id;
        Header = header;
        Description = description;
        Importance = importance;
        _isVisible = isVisible;
    }
}

/// <summary>
/// Represents persisted preference and settings options for one dockable tool.
/// </summary>
public partial class ToolSettingsPageOption : ViewModelBase
{
    [Reactive] private bool _savePreferences;

    /// <summary>
    /// The tool ViewModel.
    /// </summary>
    public ToolViewModelBase Tool { get; }

    /// <summary>
    /// The tool title.
    /// </summary>
    public string Title => Tool.Title ?? Tool.Id ?? "Tool";

    /// <summary>
    /// The tool icon key.
    /// </summary>
    public string IconKey => Tool.IconKey;

    /// <summary>
    /// Whether the tool has registered opt-in preferences.
    /// </summary>
    public bool HasPersistablePreferences => Tool.HasPersistablePreferences;

    /// <summary>
    /// Whether the tool exposes a dedicated settings dialog.
    /// </summary>
    public bool HasToolSettings => Tool.HasToolSettings;

    /// <summary>
    /// Whether the user wants this tool's registered preferences saved.
    /// </summary>
    /// <summary>
    /// The original save-preferences state captured when settings opened.
    /// </summary>
    public bool OriginalSavePreferences { get; }

    public ToolSettingsPageOption(ToolViewModelBase tool)
    {
        Tool = tool;
        OriginalSavePreferences = tool.IsPreferencePersistenceEnabled;
        _savePreferences = OriginalSavePreferences;
    }

    /// <summary>
    /// Applies the staged preference persistence setting to the tool.
    /// </summary>
    public void Apply()
    {
        if (HasPersistablePreferences && SavePreferences != Tool.IsPreferencePersistenceEnabled)
        {
            Tool.SetToolPreferencePersistence(SavePreferences);
        }
    }
}

/// <summary>
/// ViewModel for the Settings dialog.
/// </summary>
public partial class SettingsDialogViewModel : DialogViewModelBase
{
    /// <summary>Gets the version of the running B4U build for support reports.</summary>
    public string ApplicationVersion => BuildInfo.Version;

    private readonly UserSettings _userSettings;
    private readonly IAutoRefreshService _autoRefreshService;
    private readonly IContextMenuRegistry _contextMenuRegistry;
    private readonly IContextMenuSettingsService _contextMenuSettingsService;
    private readonly IToolCatalogService? _toolCatalogService;
    private readonly DiagnosticsTelemetryService _diagnosticsTelemetryService;
    private readonly PerforceService _perforceService;
    private ThemeMode _originalTheme;
    private bool _originalIsCompactMode;
    private bool _originalAutoRefreshEnabled;
    private int _originalAutoRefreshInterval;
    private int _originalDefaultPageSize;
    private double _originalFontScale;
    private ShellBarLocation _originalLayoutListLocation;
    private ShellBarLocation _originalToolListLocation;
    private ShellBarLocation _originalExternalToolListLocation;
    private bool _originalShowLayoutListIcons;
    private bool _originalShowToolListIcons;
    private bool _originalShowExternalToolListIcons;
    private bool _originalTrayEnabled;
    private bool _originalStartMinimizedToTray;
    private TrayCloseBehavior _originalTrayCloseBehavior;
    private TrayMinimizeBehavior _originalTrayMinimizeBehavior;
    private bool _originalNativeLoggingEnabled;
    private bool _originalIncludeRawNativePayloads;
    private bool _originalDiagnosticsUdpTelemetryEnabled;
    private bool _originalNativeNotificationsEnabled;
    private NativeNotificationDeliveryMode _originalNativeNotificationDeliveryMode;
    private int _originalNativeNotificationMinimumOperationDurationSeconds;
    private int _originalNativeNotificationRepeatedFailureThrottleSeconds;
    private bool _originalNativeNotificationShowActionButtons;
    private bool _originalNotifySyncCompleted;
    private bool _originalNotifyLongRunningOperationCompleted;
    private bool _originalNotifyOperationFailed;
    private bool _originalNotifyAuthenticationRequired;
    private bool _originalNotifyConnectionStatus;
    private bool _originalNotifyReviewUpdates;
    private ContextMenuSettings _workingContextMenuSettings = new();
    private string _originalContextMenuSettingsJson = "{}";

    /// <summary>
    /// Available settings pages displayed in the left sidebar.
    /// </summary>
    public ObservableCollection<SettingsPageOption> SettingsPages { get; } =
    [
        new SettingsPageOption(SettingsPageId.Appearance, "Appearance", "Theme, compact mode, typography scale", AppIconKeys.SettingsPageAppearance),
        new SettingsPageOption(SettingsPageId.Performance, "Performance", "Auto-refresh and polling behavior", AppIconKeys.SettingsPagePerformance),
        new SettingsPageOption(SettingsPageId.Display, "Display", "Default list density and pagination", AppIconKeys.SettingsPageDisplay),
        new SettingsPageOption(SettingsPageId.Animation, "Animation", "Top bar animation tuning", AppIconKeys.SettingsPageAnimation),
        new SettingsPageOption(SettingsPageId.Diff, "Diff", "External diff application settings", AppIconKeys.SettingsPageDiff),
        new SettingsPageOption(SettingsPageId.Merge, "Merge", "External merge application settings", AppIconKeys.SettingsPageMerge),
        new SettingsPageOption(SettingsPageId.SystemTray, "System Tray", "Background behavior and tray controls", AppIconKeys.SettingsPageSystemTray),
        new SettingsPageOption(SettingsPageId.Notifications, "Notifications", "Native OS notification routing", AppIconKeys.SettingsPageNotifications),
        new SettingsPageOption(SettingsPageId.ContextMenus, "Context Menus", "Choose commands shown in right-click menus", AppIconKeys.SettingsPageContextMenus),
        new SettingsPageOption(SettingsPageId.Tools, "Tools", "Per-tool persistence and tool-specific settings", AppIconKeys.SettingsPageTools),
    ];

    /// <summary>
    /// Currently selected settings page.
    /// </summary>
    [Reactive] private SettingsPageOption? _selectedPage;

    /// <summary>
    /// True when the appearance page is selected.
    /// </summary>
    public bool IsAppearancePageSelected => SelectedPage?.Id == SettingsPageId.Appearance;

    /// <summary>
    /// True when the performance page is selected.
    /// </summary>
    public bool IsPerformancePageSelected => SelectedPage?.Id == SettingsPageId.Performance;

    /// <summary>
    /// True when the display page is selected.
    /// </summary>
    public bool IsDisplayPageSelected => SelectedPage?.Id == SettingsPageId.Display;

    /// <summary>
    /// True when the animation page is selected.
    /// </summary>
    public bool IsAnimationPageSelected => SelectedPage?.Id == SettingsPageId.Animation;

    /// <summary>
    /// True when the diff page is selected.
    /// </summary>
    public bool IsDiffPageSelected => SelectedPage?.Id == SettingsPageId.Diff;

    /// <summary>
    /// True when the merge page is selected.
    /// </summary>
    public bool IsMergePageSelected => SelectedPage?.Id == SettingsPageId.Merge;
    public bool IsSystemTrayPageSelected => SelectedPage?.Id == SettingsPageId.SystemTray;
    public bool IsNotificationsPageSelected => SelectedPage?.Id == SettingsPageId.Notifications;
    public bool IsContextMenusPageSelected => SelectedPage?.Id == SettingsPageId.ContextMenus;
    public bool IsToolsPageSelected => SelectedPage?.Id == SettingsPageId.Tools;

    public ObservableCollection<ContextMenuContextOption> ContextMenuContexts { get; } =
    [
        new ContextMenuContextOption(ContextMenuContext.NavigatorDepot, "Navigator: Depot"),
        new ContextMenuContextOption(ContextMenuContext.NavigatorWorkspace, "Navigator: Workspace"),
        new ContextMenuContextOption(ContextMenuContext.PendingOpenedFile, "Pending: Opened Files"),
        new ContextMenuContextOption(ContextMenuContext.PendingShelvedFile, "Pending: Shelved Files"),
        new ContextMenuContextOption(ContextMenuContext.PendingChangelist, "Pending: Changelists"),
        new ContextMenuContextOption(ContextMenuContext.HistoryChangelist, "History: Changelists"),
        new ContextMenuContextOption(ContextMenuContext.HistoryFileRevision, "History: File Revisions"),
        new ContextMenuContextOption(ContextMenuContext.SubmittedChangeFile, "Submitted Change: Files"),
        new ContextMenuContextOption(ContextMenuContext.LabelFile, "Labels: Files"),
        new ContextMenuContextOption(ContextMenuContext.WorkspaceRow, "Workspaces: Row"),
        new ContextMenuContextOption(ContextMenuContext.StreamRow, "Streams: Row")
    ];

    public ObservableCollection<ContextMenuCommandOption> ContextMenuCommands { get; } = [];

    /// <summary>
    /// Tool preference and settings entries shown on the Tools settings page.
    /// </summary>
    public ObservableCollection<ToolSettingsPageOption> ToolSettingsOptions { get; } = [];

    [Reactive] private ContextMenuContextOption? _selectedContextMenuContext;

    /// <summary>
    /// Available theme options.
    /// </summary>
    public ObservableCollection<ThemeOption> ThemeOptions { get; } =
    [
        new ThemeOption("Light", ThemeMode.Light, "Standard light theme"),
        new ThemeOption("Dark", ThemeMode.Dark, "Standard dark theme"),
        new ThemeOption("Aquatic", ThemeMode.Aquatic, "Dark theme with blue accents"),
        new ThemeOption("Desert", ThemeMode.Desert, "Light theme with warm tones"),
        new ThemeOption("Dusk", ThemeMode.Dusk, "Dark theme with purple accents"),
        new ThemeOption("Night Sky", ThemeMode.NightSky, "Dark theme with deep blue tones"),
    ];

    /// <summary>
    /// Currently selected theme option.
    /// </summary>
    [Reactive] private ThemeOption? _selectedTheme;

    /// <summary>
    /// Whether auto-refresh is enabled.
    /// </summary>
    [Reactive] private bool _autoRefreshEnabled;

    /// <summary>
    /// Auto-refresh interval in minutes.
    /// </summary>
    [Reactive] private int _autoRefreshIntervalMinutes = AutoRefreshSettings.DefaultIntervalMinutes;

    /// <summary>
    /// Minimum auto-refresh interval.
    /// </summary>
    public int MinAutoRefreshInterval => AutoRefreshSettings.MinIntervalMinutes;

    /// <summary>
    /// Maximum auto-refresh interval.
    /// </summary>
    public int MaxAutoRefreshInterval => AutoRefreshSettings.MaxIntervalMinutes;

    /// <summary>
    /// Default page size for paginated file lists.
    /// </summary>
    [Reactive] private int _defaultPageSize = UserSettings.DefaultPageSizeValue;

    /// <summary>
    /// Whether the UI is in compact mode.
    /// </summary>
    [Reactive] private bool _isCompactMode = false;

    /// <summary>
    /// Global UI font scale multiplier (1.0 = default size).
    /// </summary>
    [Reactive] private double _fontScale = UserSettings.DefaultFontScale;

    /// <summary>
    /// Selected shell location for the saved layout list.
    /// </summary>
    [Reactive] private ShellBarLocation _layoutListLocation = ShellBarLocation.Left;

    /// <summary>
    /// Selected shell location for the dockable tool list.
    /// </summary>
    [Reactive] private ShellBarLocation _toolListLocation = ShellBarLocation.Right;

    /// <summary>
    /// Selected shell location for the external tool list.
    /// </summary>
    [Reactive] private ShellBarLocation _externalToolListLocation = ShellBarLocation.Right;

    /// <summary>
    /// Whether saved layout launchers are shown inline on their assigned shell bar.
    /// </summary>
    [Reactive] private bool _showLayoutListIcons = true;

    /// <summary>
    /// Whether dockable tool launchers are shown inline on their assigned shell bar.
    /// </summary>
    [Reactive] private bool _showToolListIcons = true;

    /// <summary>
    /// Whether external tool launchers are shown inline on their assigned shell bar.
    /// </summary>
    [Reactive] private bool _showExternalToolListIcons = true;

    /// <summary>
    /// Minimum page size.
    /// </summary>
    public int MinPageSize => UserSettings.MinPageSize;

    /// <summary>
    /// Maximum page size.
    /// </summary>
    public int MaxPageSize => UserSettings.MaxPageSize;

    /// <summary>
    /// Minimum global font scale.
    /// </summary>
    public double MinFontScale => UserSettings.MinFontScale;

    /// <summary>
    /// Maximum global font scale.
    /// </summary>
    public double MaxFontScale => UserSettings.MaxFontScale;

    /// <summary>
    /// Whether there are unsaved changes.
    /// </summary>
    [Reactive] private bool _hasChanges;

    // External Diff settings
    /// <summary>
    /// Whether to use an external diff application.
    /// </summary>
    [Reactive] private bool _useExternalDiff;

    /// <summary>
    /// Path to the external diff application.
    /// </summary>
    [Reactive] private string _externalDiffApplication = string.Empty;

    /// <summary>
    /// Arguments for the external diff application.
    /// </summary>
    [Reactive] private string _externalDiffArguments = "%1 %2";

    // Original values for change tracking
    private bool _originalUseExternalDiff;
    private string _originalExternalDiffApplication = string.Empty;
    private string _originalExternalDiffArguments = string.Empty;

    // External Merge settings
    /// <summary>
    /// Whether to use P4Merge as the default merge application.
    /// </summary>
    [Reactive] private bool _useP4Merge = true;

    /// <summary>
    /// Path to the external merge application.
    /// </summary>
    [Reactive] private string _externalMergeApplication = string.Empty;

    /// <summary>
    /// Arguments for the external merge application.
    /// </summary>
    [Reactive] private string _externalMergeArguments = "%b %1 %2 %r";

    /// <summary>
    /// Whether tray support is enabled for next startup.
    /// </summary>
    [Reactive] private bool _trayEnabled;

    /// <summary>
    /// Whether the app should start hidden to tray.
    /// </summary>
    [Reactive] private bool _startMinimizedToTray;

    /// <summary>
    /// Close behavior when tray is enabled.
    /// </summary>
    [Reactive] private TrayCloseBehavior _trayCloseBehavior = TrayCloseBehavior.MinimizeToTray;

    /// <summary>
    /// Minimize behavior when tray is enabled.
    /// </summary>
    [Reactive] private TrayMinimizeBehavior _trayMinimizeBehavior = TrayMinimizeBehavior.MinimizeToTaskbar;

    /// <summary>
    /// Whether native Perforce diagnostics are enabled.
    /// </summary>
    [Reactive] private bool _nativeLoggingEnabled;

    /// <summary>
    /// Whether raw native payloads are included in diagnostics output.
    /// </summary>
    [Reactive] private bool _includeRawNativePayloads;

    /// <summary>
    /// Whether B4U should publish live diagnostics telemetry over UDP.
    /// </summary>
    [Reactive] private bool _diagnosticsUdpTelemetryEnabled;

    /// <summary>
    /// Whether native OS notifications are enabled.
    /// </summary>
    [Reactive] private bool _nativeNotificationsEnabled;

    /// <summary>
    /// Native notification delivery mode.
    /// </summary>
    [Reactive] private NativeNotificationDeliveryMode _selectedNativeNotificationDeliveryMode = NativeNotificationDeliveryMode.WhenAppInactive;

    /// <summary>
    /// Minimum operation duration required before completion notifications are shown.
    /// </summary>
    [Reactive] private int _minimumOperationDurationSeconds = 10;

    /// <summary>
    /// Repeated failure throttle in seconds.
    /// </summary>
    [Reactive] private int _repeatedFailureThrottleSeconds = 60;

    /// <summary>
    /// Whether action buttons should be included when supported.
    /// </summary>
    [Reactive] private bool _nativeNotificationShowActionButtons = true;

    /// <summary>
    /// Whether sync completion notifications are enabled.
    /// </summary>
    [Reactive] private bool _notifySyncCompleted = true;

    /// <summary>
    /// Whether long-running operation completion notifications are enabled.
    /// </summary>
    [Reactive] private bool _notifyLongRunningOperationCompleted = true;

    /// <summary>
    /// Whether operation failure notifications are enabled.
    /// </summary>
    [Reactive] private bool _notifyOperationFailed = true;

    /// <summary>
    /// Whether authentication-required notifications are enabled.
    /// </summary>
    [Reactive] private bool _notifyAuthenticationRequired = true;

    /// <summary>
    /// Whether connection status notifications are enabled.
    /// </summary>
    [Reactive] private bool _notifyConnectionStatus;

    /// <summary>
    /// Whether review update notifications are enabled.
    /// </summary>
    [Reactive] private bool _notifyReviewUpdates;

    // Original values for merge change tracking
    private bool _originalUseP4Merge;
    private string _originalExternalMergeApplication = string.Empty;
    private string _originalExternalMergeArguments = string.Empty;

    public ObservableCollection<TrayCloseBehavior> TrayCloseBehaviorOptions { get; } =
    [
        TrayCloseBehavior.MinimizeToTray,
        TrayCloseBehavior.ExitApplication
    ];

    public ObservableCollection<TrayMinimizeBehavior> TrayMinimizeBehaviorOptions { get; } =
    [
        TrayMinimizeBehavior.MinimizeToTaskbar,
        TrayMinimizeBehavior.MinimizeToTray
    ];

    public ObservableCollection<NativeNotificationDeliveryMode> NativeNotificationDeliveryModeOptions { get; } =
    [
        NativeNotificationDeliveryMode.WhenAppInactive,
        NativeNotificationDeliveryMode.Always,
        NativeNotificationDeliveryMode.WarningsAndErrorsOnly
    ];

    public string NativeNotificationPlatformStatus
    {
        get
        {
            var nativeNotificationService = global::Splat.Locator.Current.GetService<INativeNotificationService>();
            return nativeNotificationService?.AvailabilityStatus ?? "Native notification service is not registered.";
        }
    }

    /// <summary>
    /// Command to browse for external diff application.
    /// </summary>
    [ReactiveCommand]
    private async Task BrowseExternalDiffApplication()
    {
        var topLevel = Avalonia.Application.Current?.ApplicationLifetime is 
            Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;

        if (topLevel == null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = "Select External Diff Application",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new Avalonia.Platform.Storage.FilePickerFileType("Executable Files")
                {
                    Patterns = new[] { "*.exe", "*.bat", "*.cmd", "*.sh" }
                },
                new Avalonia.Platform.Storage.FilePickerFileType("All Files")
                {
                    Patterns = new[] { "*" }
                }
            }
        });

        if (files.Count > 0)
        {
            ExternalDiffApplication = files[0].Path.LocalPath;
        }
    }

    /// <summary>
    /// Command to browse for external merge application.
    /// </summary>
    /// TODO: This is not cross platform friendly I don't think (very windows)
    [ReactiveCommand]
    private async Task BrowseExternalMergeApplication()
    {
        var topLevel = Avalonia.Application.Current?.ApplicationLifetime is 
            Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;

        if (topLevel == null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = "Select External Merge Application",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new Avalonia.Platform.Storage.FilePickerFileType("Executable Files")
                {
                    Patterns = new[] { "*.exe", "*.bat", "*.cmd", "*.sh" }
                },
                new Avalonia.Platform.Storage.FilePickerFileType("All Files")
                {
                    Patterns = new[] { "*" }
                }
            }
        });

        if (files.Count > 0)
        {
            ExternalMergeApplication = files[0].Path.LocalPath;
        }
    }

    /// <summary>
    /// Opens the Icon Editor dialog for customizing AppIcon.* overrides.
    /// </summary>
    [ReactiveCommand]
    private async Task OpenIconEditor()
    {
        var dialogService = global::Splat.Locator.Current.GetService(typeof(IDialogService)) as IDialogService;
        if (dialogService != null)
        {
            await dialogService.ShowIconEditorDialogAsync();
        }
    }

    [ReactiveCommand]
    private async Task SendTestNativeNotification()
    {
        NativeNotificationSettings originalSettings = _userSettings.NativeNotifications?.Clone() ?? new NativeNotificationSettings();
        _userSettings.NativeNotifications ??= new NativeNotificationSettings();
        ApplyNativeNotificationSettings(_userSettings.NativeNotifications);

        try
        {
            await _notificationService.NotifyAsync(new AppNotificationRequest
            {
                Title = "B4U Notifications",
                Message = "Native notifications are configured correctly.",
                Severity = AppNotificationSeverity.Info,
                Category = AppNotificationCategory.General,
                AllowNativeNotification = true,
                Action = new AppNotificationAction
                {
                    Kind = AppNotificationActionKind.OpenB4U
                }
            });
        }
        finally
        {
            _userSettings.NativeNotifications = originalSettings;
        }
    }

    public SettingsDialogViewModel(
        UserSettings userSettings, 
        IAutoRefreshService autoRefreshService,
        PerforceService perforceService,
        IContextMenuRegistry contextMenuRegistry,
        IContextMenuSettingsService contextMenuSettingsService,
        IToolCatalogService? toolCatalogService,
        INotificationService notificationService, 
        DiagnosticsTelemetryService diagnosticsTelemetryService,
        ILogger logger) : 
        base(logger, notificationService)
    {
        _userSettings = userSettings;
        _autoRefreshService = autoRefreshService;
        _perforceService = perforceService;
        _contextMenuRegistry = contextMenuRegistry;
        _contextMenuSettingsService = contextMenuSettingsService;
        _toolCatalogService = toolCatalogService;
        _diagnosticsTelemetryService = diagnosticsTelemetryService;
        _originalTheme = userSettings.Theme;
        _originalAutoRefreshEnabled = autoRefreshService.IsEnabled;
        _originalAutoRefreshInterval = autoRefreshService.IntervalMinutes;
        _originalDefaultPageSize = userSettings.DefaultPageSize;
        _originalIsCompactMode = userSettings.IsCompactMode;
        _originalFontScale = userSettings.FontScale;
        _originalLayoutListLocation = userSettings.LayoutListLocation;
        _originalToolListLocation = userSettings.ToolListLocation;
        _originalExternalToolListLocation = userSettings.ExternalToolListLocation;
        _originalShowLayoutListIcons = userSettings.ShowLayoutListIcons;
        _originalShowToolListIcons = userSettings.ShowToolListIcons;
        _originalShowExternalToolListIcons = userSettings.ShowExternalToolListIcons;
        CaptureOriginalAnimationSettings(userSettings.TopBarAnimation);
        _originalTrayEnabled = userSettings.SystemTray?.IsEnabled ?? false;
        _originalStartMinimizedToTray = userSettings.SystemTray?.StartMinimizedToTray ?? false;
        _originalTrayCloseBehavior = userSettings.SystemTray?.CloseBehavior ?? TrayCloseBehavior.MinimizeToTray;
        _originalTrayMinimizeBehavior = userSettings.SystemTray?.MinimizeBehavior ?? TrayMinimizeBehavior.MinimizeToTaskbar;
        _originalNativeLoggingEnabled = userSettings.NativeLogging?.IsEnabled ?? false;
        _originalIncludeRawNativePayloads = userSettings.NativeLogging?.IncludeRawPayloads ?? false;
        _originalDiagnosticsUdpTelemetryEnabled = userSettings.Diagnostics?.EnableUdpTelemetry ?? false;
        NativeNotificationSettings nativeNotifications = userSettings.NativeNotifications ?? new NativeNotificationSettings();
        NativeNotificationCategorySettings nativeCategories = nativeNotifications.Categories ?? new NativeNotificationCategorySettings();
        _originalNativeNotificationsEnabled = nativeNotifications.IsEnabled;
        _originalNativeNotificationDeliveryMode = nativeNotifications.DeliveryMode;
        _originalNativeNotificationMinimumOperationDurationSeconds = nativeNotifications.MinimumOperationDurationSeconds;
        _originalNativeNotificationRepeatedFailureThrottleSeconds = nativeNotifications.RepeatedFailureThrottleSeconds;
        _originalNativeNotificationShowActionButtons = nativeNotifications.ShowActionButtons;
        _originalNotifySyncCompleted = nativeCategories.SyncCompleted;
        _originalNotifyLongRunningOperationCompleted = nativeCategories.LongRunningOperationCompleted;
        _originalNotifyOperationFailed = nativeCategories.OperationFailed;
        _originalNotifyAuthenticationRequired = nativeCategories.AuthenticationRequired;
        _originalNotifyConnectionStatus = nativeCategories.ConnectionStatus;
        _originalNotifyReviewUpdates = nativeCategories.ReviewUpdates;
        _originalUseExternalDiff = userSettings.ExternalDiff.UseExternalDiff;
        _originalExternalDiffApplication = userSettings.ExternalDiff.Application;
        _originalExternalDiffArguments = userSettings.ExternalDiff.Arguments;
        _originalUseP4Merge = userSettings.ExternalMerge.UseP4Merge;
        _originalExternalMergeApplication = userSettings.ExternalMerge.Application;
        _originalExternalMergeArguments = userSettings.ExternalMerge.Arguments;
        _workingContextMenuSettings = _contextMenuSettingsService.Snapshot();
        _originalContextMenuSettingsJson = System.Text.Json.JsonSerializer.Serialize(_workingContextMenuSettings);

        // Set initial selection based on current settings
        SelectedTheme = ThemeOptions.FirstOrDefault(t => t.Mode == userSettings.Theme)
                        ?? ThemeOptions[1]; // Default to Dark
        SelectedPage = SettingsPages[0];
        IsCompactMode = userSettings.IsCompactMode;
        AutoRefreshEnabled = autoRefreshService.IsEnabled;
        AutoRefreshIntervalMinutes = autoRefreshService.IntervalMinutes;
        DefaultPageSize = userSettings.DefaultPageSize;
        FontScale = userSettings.FontScale;
        LayoutListLocation = userSettings.LayoutListLocation;
        ToolListLocation = userSettings.ToolListLocation;
        ExternalToolListLocation = userSettings.ExternalToolListLocation;
        ShowLayoutListIcons = userSettings.ShowLayoutListIcons;
        ShowToolListIcons = userSettings.ShowToolListIcons;
        ShowExternalToolListIcons = userSettings.ShowExternalToolListIcons;
        LoadAnimationSettings(userSettings.TopBarAnimation);
        TrayEnabled = userSettings.SystemTray?.IsEnabled ?? false;
        StartMinimizedToTray = userSettings.SystemTray?.StartMinimizedToTray ?? false;
        TrayCloseBehavior = userSettings.SystemTray?.CloseBehavior ?? TrayCloseBehavior.MinimizeToTray;
        TrayMinimizeBehavior = userSettings.SystemTray?.MinimizeBehavior ?? TrayMinimizeBehavior.MinimizeToTaskbar;
        NativeLoggingEnabled = userSettings.NativeLogging?.IsEnabled ?? false;
        IncludeRawNativePayloads = userSettings.NativeLogging?.IncludeRawPayloads ?? false;
        DiagnosticsUdpTelemetryEnabled = userSettings.Diagnostics?.EnableUdpTelemetry ?? false;
        NativeNotificationsEnabled = nativeNotifications.IsEnabled;
        SelectedNativeNotificationDeliveryMode = nativeNotifications.DeliveryMode;
        MinimumOperationDurationSeconds = nativeNotifications.MinimumOperationDurationSeconds;
        RepeatedFailureThrottleSeconds = nativeNotifications.RepeatedFailureThrottleSeconds;
        NativeNotificationShowActionButtons = nativeNotifications.ShowActionButtons;
        NotifySyncCompleted = nativeCategories.SyncCompleted;
        NotifyLongRunningOperationCompleted = nativeCategories.LongRunningOperationCompleted;
        NotifyOperationFailed = nativeCategories.OperationFailed;
        NotifyAuthenticationRequired = nativeCategories.AuthenticationRequired;
        NotifyConnectionStatus = nativeCategories.ConnectionStatus;
        NotifyReviewUpdates = nativeCategories.ReviewUpdates;
        UseExternalDiff = userSettings.ExternalDiff.UseExternalDiff;
        ExternalDiffApplication = userSettings.ExternalDiff.Application;
        ExternalDiffArguments = userSettings.ExternalDiff.Arguments;
        UseP4Merge = userSettings.ExternalMerge.UseP4Merge;
        ExternalMergeApplication = userSettings.ExternalMerge.Application;
        ExternalMergeArguments = userSettings.ExternalMerge.Arguments;
        SelectedContextMenuContext = ContextMenuContexts[0];
        LoadToolSettingsOptions();

        // Track theme changes
        this.WhenAnyValue(x => x.SelectedPage)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(IsAppearancePageSelected));
                this.RaisePropertyChanged(nameof(IsPerformancePageSelected));
                this.RaisePropertyChanged(nameof(IsDisplayPageSelected));
                this.RaisePropertyChanged(nameof(IsAnimationPageSelected));
                this.RaisePropertyChanged(nameof(IsDiffPageSelected));
                this.RaisePropertyChanged(nameof(IsMergePageSelected));
                this.RaisePropertyChanged(nameof(IsSystemTrayPageSelected));
                this.RaisePropertyChanged(nameof(IsNotificationsPageSelected));
                this.RaisePropertyChanged(nameof(IsContextMenusPageSelected));
                this.RaisePropertyChanged(nameof(IsToolsPageSelected));
            });

        SubscribeAnimationSettingsChanges();

        this.WhenAnyValue(x => x.SelectedTheme)
            .Skip(1)
            .Subscribe(theme =>
            {
                if (theme != null)
                {
                    // Apply theme in real-time for preview
                    ApplyTheme(theme.Mode);
                    UpdateHasChanges();
                }
            });

        // Track compact mode changes
        this.WhenAnyValue(x => x.IsCompactMode)
            .Skip(1)
            .Subscribe(isCompact =>
            {
                // Preview compact mode in real-time, same behavior as theme/font previews.
                _userSettings.IsCompactMode = isCompact;
                UpdateHasChanges();
            });

        this.WhenAnyValue(x => x.FontScale)
            .Skip(1)
            .Subscribe(scale =>
            {
                ApplyFontScale(scale);
                UpdateHasChanges();
            });

        // Track auto-refresh and page size changes
        this.WhenAnyValue(x => x.AutoRefreshEnabled, x => x.AutoRefreshIntervalMinutes, x => x.DefaultPageSize)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        this.WhenAnyValue(x => x.LayoutListLocation, x => x.ToolListLocation, x => x.ExternalToolListLocation)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        this.WhenAnyValue(x => x.ShowLayoutListIcons, x => x.ShowToolListIcons, x => x.ShowExternalToolListIcons)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        // Track external diff changes
        this.WhenAnyValue(x => x.UseExternalDiff, x => x.ExternalDiffApplication, x => x.ExternalDiffArguments)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        // Track external merge changes
        this.WhenAnyValue(x => x.UseP4Merge, x => x.ExternalMergeApplication, x => x.ExternalMergeArguments)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        this.WhenAnyValue(x => x.TrayEnabled, x => x.StartMinimizedToTray, x => x.TrayCloseBehavior, x => x.TrayMinimizeBehavior)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        this.WhenAnyValue(x => x.NativeLoggingEnabled, x => x.IncludeRawNativePayloads)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        this.WhenAnyValue(x => x.DiagnosticsUdpTelemetryEnabled)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        Observable.Merge(
                this.WhenAnyValue(x => x.NativeNotificationsEnabled).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.SelectedNativeNotificationDeliveryMode).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.MinimumOperationDurationSeconds).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.RepeatedFailureThrottleSeconds).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.NativeNotificationShowActionButtons).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.NotifySyncCompleted).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.NotifyLongRunningOperationCompleted).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.NotifyOperationFailed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.NotifyAuthenticationRequired).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.NotifyConnectionStatus).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.NotifyReviewUpdates).Select(_ => Unit.Default))
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        this.WhenAnyValue(x => x.SelectedContextMenuContext)
            .Subscribe(_ => ReloadContextMenuCommands());
    }

    private void UpdateHasChanges()
    {
        string currentContextMenuSettingsJson = System.Text.Json.JsonSerializer.Serialize(_workingContextMenuSettings);
        bool hasToolPreferenceChanges = ToolSettingsOptions.Any(option =>
            option.SavePreferences != option.OriginalSavePreferences);

        HasChanges = (SelectedTheme?.Mode != _originalTheme) ||
                     (IsCompactMode != _originalIsCompactMode) ||
                     (AutoRefreshEnabled != _originalAutoRefreshEnabled) ||
                     (AutoRefreshIntervalMinutes != _originalAutoRefreshInterval) ||
                     (DefaultPageSize != _originalDefaultPageSize) ||
                     Math.Abs(FontScale - _originalFontScale) > 0.0001 ||
                     (LayoutListLocation != _originalLayoutListLocation) ||
                     (ToolListLocation != _originalToolListLocation) ||
                     (ExternalToolListLocation != _originalExternalToolListLocation) ||
                     (ShowLayoutListIcons != _originalShowLayoutListIcons) ||
                     (ShowToolListIcons != _originalShowToolListIcons) ||
                     (ShowExternalToolListIcons != _originalShowExternalToolListIcons) ||
                     HasAnimationChanges() ||
                     (UseExternalDiff != _originalUseExternalDiff) ||
                     (ExternalDiffApplication != _originalExternalDiffApplication) ||
                     (ExternalDiffArguments != _originalExternalDiffArguments) ||
                     (UseP4Merge != _originalUseP4Merge) ||
                     (ExternalMergeApplication != _originalExternalMergeApplication) ||
                     (ExternalMergeArguments != _originalExternalMergeArguments) ||
                     (TrayEnabled != _originalTrayEnabled) ||
                     (StartMinimizedToTray != _originalStartMinimizedToTray) ||
                     (TrayCloseBehavior != _originalTrayCloseBehavior) ||
                     (TrayMinimizeBehavior != _originalTrayMinimizeBehavior) ||
                     (NativeLoggingEnabled != _originalNativeLoggingEnabled) ||
                     (IncludeRawNativePayloads != _originalIncludeRawNativePayloads) ||
                     (DiagnosticsUdpTelemetryEnabled != _originalDiagnosticsUdpTelemetryEnabled) ||
                     (NativeNotificationsEnabled != _originalNativeNotificationsEnabled) ||
                     (SelectedNativeNotificationDeliveryMode != _originalNativeNotificationDeliveryMode) ||
                     (MinimumOperationDurationSeconds != _originalNativeNotificationMinimumOperationDurationSeconds) ||
                     (RepeatedFailureThrottleSeconds != _originalNativeNotificationRepeatedFailureThrottleSeconds) ||
                     (NativeNotificationShowActionButtons != _originalNativeNotificationShowActionButtons) ||
                     (NotifySyncCompleted != _originalNotifySyncCompleted) ||
                     (NotifyLongRunningOperationCompleted != _originalNotifyLongRunningOperationCompleted) ||
                     (NotifyOperationFailed != _originalNotifyOperationFailed) ||
                     (NotifyAuthenticationRequired != _originalNotifyAuthenticationRequired) ||
                     (NotifyConnectionStatus != _originalNotifyConnectionStatus) ||
                     (NotifyReviewUpdates != _originalNotifyReviewUpdates) ||
                     hasToolPreferenceChanges ||
                     !string.Equals(currentContextMenuSettingsJson, _originalContextMenuSettingsJson, StringComparison.Ordinal);
    }

    private void LoadToolSettingsOptions()
    {
        ToolSettingsOptions.Clear();
        if (_toolCatalogService == null)
        {
            return;
        }

        foreach (DockableToolDefinition definition in _toolCatalogService.DockableTools)
        {
            ToolViewModelBase tool = definition.Tool;
            if (!tool.HasPersistablePreferences && !tool.HasToolSettings)
            {
                continue;
            }

            var option = new ToolSettingsPageOption(tool);
            option.WhenAnyValue(x => x.SavePreferences)
                .Skip(1)
                .Subscribe(_ => UpdateHasChanges());

            ToolSettingsOptions.Add(option);
        }
    }

    /// <summary>
    /// Opens the selected tool's dedicated settings dialog.
    /// </summary>
    /// <param name="option">The tool settings page option.</param>
    [ReactiveCommand]
    private async Task OpenToolSettings(ToolSettingsPageOption? option)
    {
        if (option?.HasToolSettings == true)
        {
            await option.Tool.OpenToolSettings();
        }
    }

    private void ReloadContextMenuCommands()
    {
        ContextMenuCommands.Clear();
        if (SelectedContextMenuContext == null)
        {
            return;
        }

        IReadOnlyList<ContextMenuCommandDescriptor> descriptors = _contextMenuRegistry.GetCommands(SelectedContextMenuContext.Context);
        foreach (ContextMenuCommandDescriptor descriptor in descriptors)
        {
            bool isVisible = IsCommandVisible(descriptor);
            ContextMenuCommandOption option = new(
                descriptor.Id,
                descriptor.Header,
                descriptor.Description,
                descriptor.Importance,
                isVisible);

            option.WhenAnyValue(x => x.IsVisible)
                .Skip(1)
                .Subscribe(visible =>
                {
                    _contextMenuSettingsService.SetVisible(
                        _workingContextMenuSettings,
                        descriptor.Context,
                        descriptor.Id,
                        visible);
                    UpdateHasChanges();
                });

            ContextMenuCommands.Add(option);
        }
    }

    private bool IsCommandVisible(ContextMenuCommandDescriptor descriptor)
    {
        if (!_workingContextMenuSettings.Contexts.TryGetValue(descriptor.Context.ToString(), out ContextMenuContextSettings? contextSettings))
        {
            return descriptor.DefaultVisible;
        }

        return !contextSettings.HiddenCommandIds.Any(id =>
            string.Equals(id, descriptor.Id, StringComparison.OrdinalIgnoreCase));
    }

    [ReactiveCommand]
    private void ResetSelectedContextMenu()
    {
        if (SelectedContextMenuContext == null)
        {
            return;
        }

        _workingContextMenuSettings.Contexts.Remove(SelectedContextMenuContext.Context.ToString());
        ReloadContextMenuCommands();
        UpdateHasChanges();
    }

    [ReactiveCommand]
    private void ResetAllContextMenus()
    {
        _workingContextMenuSettings = new ContextMenuSettings
        {
            Profile = _workingContextMenuSettings.Profile
        };
        ReloadContextMenuCommands();
        UpdateHasChanges();
    }

    private void ApplyNativeNotificationSettings(NativeNotificationSettings settings)
    {
        settings.Categories ??= new NativeNotificationCategorySettings();
        settings.IsEnabled = NativeNotificationsEnabled;
        settings.DeliveryMode = SelectedNativeNotificationDeliveryMode;
        settings.MinimumOperationDurationSeconds = MinimumOperationDurationSeconds;
        settings.RepeatedFailureThrottleSeconds = RepeatedFailureThrottleSeconds;
        settings.ShowActionButtons = NativeNotificationShowActionButtons;
        settings.Categories.SyncCompleted = NotifySyncCompleted;
        settings.Categories.LongRunningOperationCompleted = NotifyLongRunningOperationCompleted;
        settings.Categories.OperationFailed = NotifyOperationFailed;
        settings.Categories.AuthenticationRequired = NotifyAuthenticationRequired;
        settings.Categories.ConnectionStatus = NotifyConnectionStatus;
        settings.Categories.ReviewUpdates = NotifyReviewUpdates;
    }

    /// <summary>
    /// Applies the specified theme to the application in real-time.
    /// </summary>
    private void ApplyTheme(ThemeMode mode)
    {
        var app = Application.Current;
        if (app == null) return;

        ThemeVariant? themeVariant = mode switch
        {
            ThemeMode.Light => ThemeVariant.Light,
            ThemeMode.Dark => ThemeVariant.Dark,
            ThemeMode.Aquatic => SemiTheme.Aquatic,
            ThemeMode.Desert => SemiTheme.Desert,
            ThemeMode.Dusk => SemiTheme.Dusk,
            ThemeMode.NightSky => SemiTheme.NightSky,
            _ => ThemeVariant.Dark
        };

        app.RequestedThemeVariant = themeVariant;
        ApplyFontScale(FontScale);
        _logger.Debug("Applied theme preview: {Theme}", mode);
    }

    private void ApplyFontScale(double scale)
    {
        if (Application.Current is App app)
        {
            app.ApplyFontScale(scale);
        }
    }

    /// <summary>
    /// Saves only appearance and top-bar animation settings without closing the owning dialog.
    /// </summary>
    public void SaveAppearanceAndAnimationSettings()
    {
        if (SelectedTheme != null)
        {
            _userSettings.Theme = SelectedTheme.Mode;
            _originalTheme = SelectedTheme.Mode;
        }

        _userSettings.IsCompactMode = IsCompactMode;
        _originalIsCompactMode = IsCompactMode;

        _userSettings.FontScale = FontScale;
        _originalFontScale = FontScale;
        _userSettings.LayoutListLocation = LayoutListLocation;
        _userSettings.ToolListLocation = ToolListLocation;
        _userSettings.ExternalToolListLocation = ExternalToolListLocation;
        _userSettings.ShowLayoutListIcons = ShowLayoutListIcons;
        _userSettings.ShowToolListIcons = ShowToolListIcons;
        _userSettings.ShowExternalToolListIcons = ShowExternalToolListIcons;
        _originalLayoutListLocation = LayoutListLocation;
        _originalToolListLocation = ToolListLocation;
        _originalExternalToolListLocation = ExternalToolListLocation;
        _originalShowLayoutListIcons = ShowLayoutListIcons;
        _originalShowToolListIcons = ShowToolListIcons;
        _originalShowExternalToolListIcons = ShowExternalToolListIcons;

        CommitOriginalAnimationSettings();

        _userSettings.Save();
        UpdateHasChanges();
    }

    /// <summary>
    /// Restores appearance and top-bar animation previews that were not saved.
    /// </summary>
    public void RestoreAppearanceAndAnimationSettings()
    {
        ApplyTheme(_originalTheme);
        _userSettings.IsCompactMode = _originalIsCompactMode;
        ApplyFontScale(_originalFontScale);
        RestoreOriginalAnimationSettings();
    }

    /// <summary>
    /// Override to save settings before closing.
    /// </summary>
    protected override Task<bool> OnOKAsync()
    {
        // Save theme
        if (SelectedTheme != null)
        {
            _userSettings.Theme = SelectedTheme.Mode;
            _originalTheme = SelectedTheme.Mode;
        }

        // Save UI mode
        if (_userSettings.IsCompactMode != IsCompactMode)
        {
            _userSettings.IsCompactMode = IsCompactMode;
            _originalIsCompactMode = IsCompactMode;
        }

        // Save auto-refresh settings
        _autoRefreshService.UpdateSettings(AutoRefreshEnabled, AutoRefreshIntervalMinutes);
        _originalAutoRefreshEnabled = AutoRefreshEnabled;
        _originalAutoRefreshInterval = AutoRefreshIntervalMinutes;

        // Save page size setting
        _userSettings.DefaultPageSize = DefaultPageSize;
        _originalDefaultPageSize = DefaultPageSize;

        _userSettings.FontScale = FontScale;
        _originalFontScale = FontScale;
        _userSettings.LayoutListLocation = LayoutListLocation;
        _userSettings.ToolListLocation = ToolListLocation;
        _userSettings.ExternalToolListLocation = ExternalToolListLocation;
        _userSettings.ShowLayoutListIcons = ShowLayoutListIcons;
        _userSettings.ShowToolListIcons = ShowToolListIcons;
        _userSettings.ShowExternalToolListIcons = ShowExternalToolListIcons;
        _originalLayoutListLocation = LayoutListLocation;
        _originalToolListLocation = ToolListLocation;
        _originalExternalToolListLocation = ExternalToolListLocation;
        _originalShowLayoutListIcons = ShowLayoutListIcons;
        _originalShowToolListIcons = ShowToolListIcons;
        _originalShowExternalToolListIcons = ShowExternalToolListIcons;

        CommitOriginalAnimationSettings();

        // Save external diff settings
        _userSettings.ExternalDiff.UseExternalDiff = UseExternalDiff;
        _userSettings.ExternalDiff.Application = ExternalDiffApplication;
        _userSettings.ExternalDiff.Arguments = ExternalDiffArguments;
        _originalUseExternalDiff = UseExternalDiff;
        _originalExternalDiffApplication = ExternalDiffApplication;
        _originalExternalDiffArguments = ExternalDiffArguments;

        // Save external merge settings
        _userSettings.ExternalMerge.UseP4Merge = UseP4Merge;
        _userSettings.ExternalMerge.Application = ExternalMergeApplication;
        _userSettings.ExternalMerge.Arguments = ExternalMergeArguments;
        _originalUseP4Merge = UseP4Merge;
        _originalExternalMergeApplication = ExternalMergeApplication;
        _originalExternalMergeArguments = ExternalMergeArguments;

        _userSettings.SystemTray.IsEnabled = TrayEnabled;
        _userSettings.SystemTray.StartMinimizedToTray = StartMinimizedToTray;
        _userSettings.SystemTray.CloseBehavior = TrayCloseBehavior;
        _userSettings.SystemTray.MinimizeBehavior = TrayMinimizeBehavior;
        _originalTrayEnabled = TrayEnabled;
        _originalStartMinimizedToTray = StartMinimizedToTray;
        _originalTrayCloseBehavior = TrayCloseBehavior;
        _originalTrayMinimizeBehavior = TrayMinimizeBehavior;
        _userSettings.NativeLogging.IsEnabled = NativeLoggingEnabled;
        _userSettings.NativeLogging.IncludeRawPayloads = IncludeRawNativePayloads;
        _originalNativeLoggingEnabled = NativeLoggingEnabled;
        _originalIncludeRawNativePayloads = IncludeRawNativePayloads;
        _perforceService.ConfigureNativeLogging(NativeLoggingEnabled, IncludeRawNativePayloads);
        _userSettings.Diagnostics ??= new DiagnosticsSettings();
        _userSettings.Diagnostics.EnableUdpTelemetry = DiagnosticsUdpTelemetryEnabled;
        _originalDiagnosticsUdpTelemetryEnabled = DiagnosticsUdpTelemetryEnabled;
        _userSettings.NativeNotifications ??= new NativeNotificationSettings();
        ApplyNativeNotificationSettings(_userSettings.NativeNotifications);
        _originalNativeNotificationsEnabled = NativeNotificationsEnabled;
        _originalNativeNotificationDeliveryMode = SelectedNativeNotificationDeliveryMode;
        _originalNativeNotificationMinimumOperationDurationSeconds = MinimumOperationDurationSeconds;
        _originalNativeNotificationRepeatedFailureThrottleSeconds = RepeatedFailureThrottleSeconds;
        _originalNativeNotificationShowActionButtons = NativeNotificationShowActionButtons;
        _originalNotifySyncCompleted = NotifySyncCompleted;
        _originalNotifyLongRunningOperationCompleted = NotifyLongRunningOperationCompleted;
        _originalNotifyOperationFailed = NotifyOperationFailed;
        _originalNotifyAuthenticationRequired = NotifyAuthenticationRequired;
        _originalNotifyConnectionStatus = NotifyConnectionStatus;
        _originalNotifyReviewUpdates = NotifyReviewUpdates;
        _userSettings.ContextMenus = _workingContextMenuSettings.Clone();
        _originalContextMenuSettingsJson = System.Text.Json.JsonSerializer.Serialize(_workingContextMenuSettings);
        foreach (ToolSettingsPageOption option in ToolSettingsOptions)
        {
            option.Apply();
        }

        _userSettings.Save();
        _diagnosticsTelemetryService.SetEnabled(DiagnosticsUdpTelemetryEnabled);
        HasChanges = false;
        _logger.Information("Settings saved. Theme: {Theme}, AutoRefresh: {Enabled} ({Interval} min), PageSize: {PageSize}, FontScale: {FontScale}, ExternalDiff: {UseExternal}, UseP4Merge: {UseP4Merge}, NativeLogging: {NativeLoggingEnabled}, RawNativePayloads: {IncludeRawNativePayloads}, DiagnosticsUdpTelemetry: {DiagnosticsUdpTelemetryEnabled}, NativeNotifications: {NativeNotificationsEnabled} ({NativeNotificationMode})",
            SelectedTheme?.Mode, AutoRefreshEnabled, AutoRefreshIntervalMinutes, DefaultPageSize, FontScale, UseExternalDiff, UseP4Merge, NativeLoggingEnabled, IncludeRawNativePayloads, DiagnosticsUdpTelemetryEnabled, NativeNotificationsEnabled, SelectedNativeNotificationDeliveryMode);
        
        return base.OnOKAsync();
    }

    /// <summary>
    /// Override to revert theme changes before closing.
    /// </summary>
    protected override Task<bool> OnCancelAsync()
    {
        // Revert to original theme
        RestoreAppearanceAndAnimationSettings();
        _logger.Debug("Settings cancelled, reverted to original theme: {Theme}", _originalTheme);
        return base.OnCancelAsync();
    }
}
