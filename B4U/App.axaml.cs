using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using Dock.Model;
using Dock.Model.Core;
using Dock.Serializer;
using Microsoft.Extensions.Configuration;
using B4U.Common;
using B4U.Configuration;
using B4U.Configurations;
using B4U.Perforce;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.ContextMenus;
using B4U.Services.Lifecycle;
using B4U.Services.Workflows;
using B4U.State;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.CodeReview;
using B4U.ViewModels.Tools.MergeCopy;
using B4U.ViewModels.Tools.Pending;
using B4U.Views;
using Dock.Controls.DeferredContentControl;
using Dock.Settings;
using Semi.Avalonia;
using Serilog;
using Splat;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using B4U.Services.Tools;

namespace B4U;

public partial class App : Application
{
    private static readonly string[] FontScaleResourceKeys =
    [
        "SemiFontSizeSmall",
        "SemiFontSizeRegular",
        "SemiFontSizeHeader6",
        "SemiFontSizeHeader5",
        "SemiFontSizeHeader4",
        "SemiFontSizeHeader3",
        "SemiFontSizeHeader2",
        "SemiFontSizeHeader1",
        "SemiFontSizeDisplay2",
        "SemiFontSizeDisplay1",
    ];

    /// <summary>
    /// Parallel array mapping each Semi font-size key to its AppVar.FontSize.* equivalent.
    /// ApplyFontScale dual-writes to both namespaces so that feature code using
    /// {DynamicResource AppVar.FontSize.*} picks up the scaled values.
    /// </summary>
    private static readonly string[] AppVarFontScaleKeys =
    [
        AppVarKeys.FontSizeSmall,
        AppVarKeys.FontSizeRegular,
        AppVarKeys.FontSizeH6,
        AppVarKeys.FontSizeH5,
        AppVarKeys.FontSizeH4,
        AppVarKeys.FontSizeH3,
        AppVarKeys.FontSizeH2,
        AppVarKeys.FontSizeH1,
        AppVarKeys.FontSizeDisplay2,
        AppVarKeys.FontSizeDisplay1,
    ];

    private readonly Dictionary<string, double> _baseFontSizes = new(StringComparer.Ordinal);

    // Global static application name retrieved from assembly metadata defined in csproj
    public static readonly string AppName = Assembly.GetExecutingAssembly()
        .GetCustomAttribute<AssemblyProductAttribute>()?.Product
        ?? Assembly.GetExecutingAssembly().GetName().Name
        ?? "DefaultAppName";

    // Our source of truth for where we store our user configurations.
    // This location is NOT configurable nor do we want it to be.
#if DEBUG
    private static readonly string UserDataFolder = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".b4u", "dev");
#else
    private static readonly string UserDataFolder = Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".b4u");
#endif

    private static readonly string LayoutSettingsPath = Path.Combine(
        UserDataFolder, "layoutsettings.json");

    private static readonly string UserSettingsPath = Path.Combine(
        UserDataFolder, "usersettings.json");

    private static readonly string ExternalToolSettingsPath = Path.Combine(
        UserDataFolder, "externaltoolsettings.json");

    private static readonly string LogsFolderPath = Path.Combine(
        UserDataFolder, "logs");

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Ensure our user folder exists for holding user data
        Directory.CreateDirectory(UserDataFolder);

        // Build configuration from stored settings
        var configuration = CreateConfiguration();
        if (null == configuration) { return; }
        RegisterServices(configuration);

        // Configure Dock drag preview to show a screenshot of the tool content
        DockSettings.ShowDockablePreviewOnDrag = true;
        DockSettings.DragPreviewOpacity = 0.7;
        DockSettings.SelectorEnabled = false;

        // Disable deferred content reveal animation to prevent intermittent opacity=0.85
        // stale state on DeferredContentPresenter (race in Dock's reveal animation)
        DeferredContentPresentationSettings.RevealDuration = TimeSpan.Zero;

        // Apply saved theme from user settings
        var userSettings = Locator.Current.GetService<UserSettings>();
        if (userSettings != null)
        {
            ApplyTheme(userSettings.Theme);
            ApplyFontScale(userSettings.FontScale);
        }

        var uiCustomizationService = Locator.Current.GetService<IUiCustomizationService>();
        uiCustomizationService?.ApplyOverrides();

        // Only create our UI if this is being ran as a Desktop application, which it will always be....wait
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Create our main window using our DI registered view model for data context
            desktop.MainWindow = new MainWindow
            {
                DataContext = Locator.Current.GetService<MainWindowViewModel>()
            };

            if (userSettings?.SystemTray?.IsEnabled == true)
            {
                Locator.Current.GetService<ITrayIconService>()?.Start(desktop);
            }
        }

        base.OnFrameworkInitializationCompleted();
        this.AttachDevTools();
        Dispatcher.UIThread.Post(StartApplicationServices);
    }

    private IConfigurationRoot? CreateConfiguration()
    {
        string applicationPath = AppContext.BaseDirectory ?? Directory.GetCurrentDirectory();
        var CreateEmptyFile = ((string path) =>
        {
            if (!File.Exists(path))
            {
                File.WriteAllText(path, "{}");
            }
        });
        CreateEmptyFile(LayoutSettingsPath);
        CreateEmptyFile(UserSettingsPath);
        CreateEmptyFile(ExternalToolSettingsPath);

        // Set our logs folder path environment variable for Serilog to use within
        // it's file sink configuration.
        Environment.SetEnvironmentVariable("LOGSFOLDER", LogsFolderPath);

        try
        {
            // Build our configuration manager from the provided json configurations
            return new ConfigurationBuilder()
              .SetBasePath(applicationPath)
              .AddJsonFile("appsettings.json")
              .AddJsonFile(LayoutSettingsPath)
              .AddJsonFile(UserSettingsPath)
              .Build();
        }
        catch (Exception e)
        {
            Log.Logger.Error(e, "Failed configuration creation.");
            return null;
        }
    }

    private void RegisterServices(IConfiguration configuration)
    {
        // Configure Serilog global logger first, binding our configuration values to it
        Log.Logger = new LoggerConfiguration()
          .ReadFrom.Configuration(configuration)
          .CreateLogger();
        Log.Logger.Information("New session");
        SplatRegistrations.RegisterConstant(Log.Logger);

        // Create our settings instances and bind our configuration values to them
        var appSettings = new AppSettings(LogsFolderPath);
        var userSettings = new UserSettings(UserSettingsPath);
        var layoutSettings = new LayoutSettings(LayoutSettingsPath);
        var externalToolSettings = ExternalToolSettings.Load(ExternalToolSettingsPath);
        configuration.Bind(appSettings);
        configuration.Bind(userSettings);
        configuration.Bind(layoutSettings);

        // Register dock serialization services
        SplatRegistrations.RegisterConstant<IDockSerializer>(new DockSerializer(new SplatServiceProvider()));
        SplatRegistrations.RegisterConstant<IDockState>(new DockState());

        // Register our services for DI
        SplatRegistrations.RegisterConstant(appSettings);
        SplatRegistrations.RegisterConstant(userSettings);
        SplatRegistrations.RegisterConstant(layoutSettings);
        SplatRegistrations.RegisterConstant(externalToolSettings);
        SplatRegistrations.RegisterLazySingleton<IExternalToolService, ExternalToolService>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new UiCustomizationService(
            Locator.Current.GetService<UserSettings>()!), typeof(IUiCustomizationService));
        SplatRegistrations.RegisterLazySingleton<IDialogService, DialogService>();
        SplatRegistrations.RegisterLazySingleton<INotificationService, NotificationService>();
        SplatRegistrations.RegisterLazySingleton<ITrayIconService, TrayIconService>();
        SplatRegistrations.RegisterLazySingleton<ITrayWindowService, TrayWindowService>();
        SplatRegistrations.RegisterLazySingleton<IClipboardService, ClipboardService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmCommandLogService, SwarmCommandLogService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmApiClient, SwarmApiClient>();
        SplatRegistrations.RegisterLazySingleton<ISwarmConfigurationResolver, SwarmConfigurationResolver>();
        SplatRegistrations.RegisterLazySingleton<ISwarmService, SwarmService>();
        SplatRegistrations.RegisterLazySingleton<ICodeReviewService, CodeReviewService>();
        SplatRegistrations.RegisterLazySingleton<ICommandLogService, CommandLogService>();
        SplatRegistrations.RegisterLazySingleton<ConnectionManager>();
        SplatRegistrations.RegisterLazySingleton<PerforceService>();
        SplatRegistrations.RegisterLazySingleton<ISearchQueryParser, SearchQueryParser>();
        SplatRegistrations.RegisterLazySingleton<ISearchQueryPlanner, SearchQueryPlanner>();
        SplatRegistrations.RegisterLazySingleton<ISearchService, SearchService>();
        SplatRegistrations.RegisterLazySingleton<IRevisionGraphService, RevisionGraphService>();
        SplatRegistrations.RegisterLazySingleton<IRevisionGraphLayoutService, RevisionGraphLayoutService>();
        SplatRegistrations.RegisterLazySingleton<IUserCacheService, UserCacheService>();
        SplatRegistrations.RegisterLazySingleton<IUserAvatarService, UserAvatarService>();
        SplatRegistrations.RegisterLazySingleton<PerforceAuthenticationService>();
        SplatRegistrations.RegisterLazySingleton<AppState>();
        SplatRegistrations.RegisterLazySingleton<INavFileStatusRefreshService, NavFileStatusRefreshService>();
        SplatRegistrations.RegisterLazySingleton<INavTreeService, NavTreeService>();
        SplatRegistrations.RegisterLazySingleton<INavPathSyncService, NavPathSyncService>();
        SplatRegistrations.RegisterLazySingleton<NavToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<PathBarViewModel>();
        SplatRegistrations.RegisterLazySingleton<HeaderStatusViewModel>();
        SplatRegistrations.RegisterLazySingleton<SearchToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<HistoryToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<RevisionGraphToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<CommandLogViewModel>();
        SplatRegistrations.RegisterLazySingleton<UsersToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<IBookmarkService, BookmarkService>();
        SplatRegistrations.RegisterLazySingleton<BookmarkToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<WorkspacesToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<IResolveService, ResolveService>();
        SplatRegistrations.RegisterLazySingleton<IBranchService, BranchService>();
        SplatRegistrations.RegisterLazySingleton<IMergeOperationService, MergeOperationService>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new MergeCopyToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<IBranchService>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<IDiffCoordinatorService>()!,
            Locator.Current.GetService<PerforceService>()!),
            typeof(MergeCopyToolViewModel));
        SplatRegistrations.RegisterLazySingleton<IExternalDiffService, ExternalDiffService>();
        SplatRegistrations.RegisterLazySingleton<IExternalMergeService, ExternalMergeService>();
        SplatRegistrations.RegisterLazySingleton<OpenedFilesGridViewModel>();
        SplatRegistrations.RegisterLazySingleton<ShelvedFilesGridViewModel>();
        SplatRegistrations.RegisterLazySingleton<PendingChangeDetailsViewModel>();
        SplatRegistrations.RegisterLazySingleton<PendingViewModel>();
        // Factory registrations to break circular dependencies with PendingViewModel
        Locator.CurrentMutable.RegisterLazySingleton(() => new FileOperationService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<INotificationService>()!,
            () => Locator.Current.GetService<PendingViewModel>()!), typeof(IFileOperationService));
        SplatRegistrations.RegisterLazySingleton<IPendingChangelistPicker, PendingChangelistPicker>();
        SplatRegistrations.RegisterLazySingleton<IPendingFileWorkflowService, PendingFileWorkflowService>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new ChangeGroupService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<UserSettings>()!,
            () => Locator.Current.GetService<PendingViewModel>()), typeof(IChangeGroupService));
        Locator.CurrentMutable.RegisterLazySingleton(() => new DiffCoordinatorService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<IExternalDiffService>()!,
            Locator.Current.GetService<IDiffToolProvider>()!,
            () => Locator.Current.GetService<PendingViewModel>()), typeof(IDiffCoordinatorService));
        Locator.CurrentMutable.RegisterLazySingleton(() => new DiffToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<IClipboardService>()!,
            Locator.Current.GetService<INotificationService>()!),
            typeof(DiffToolViewModel));
        Locator.CurrentMutable.RegisterLazySingleton(() => new BlameToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<IClipboardService>()!,
            Locator.Current.GetService<INotificationService>()!,
            change =>
            {
                IToolNavigationService toolNavigationService = Locator.Current.GetService<IToolNavigationService>()!;
                return long.TryParse(change, out long changeId)
                    ? toolNavigationService.OpenSubmittedChangeByIdAsync(changeId)
                    : toolNavigationService.OpenSubmittedChangeAsync(change);
            }),
            typeof(BlameToolViewModel));
        Locator.CurrentMutable.RegisterLazySingleton(() => new ChangeDetailsToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<ISwarmService>()!,
            Locator.Current.GetService<AppState>()!,
            Locator.Current.GetService<UserSettings>()!,
            Locator.Current.GetService<IToolNavigationService>()!),
            typeof(ChangeDetailsToolViewModel));
        SplatRegistrations.RegisterLazySingleton<IBookmarkWorkflowService, BookmarkWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<IFileOpenService, FileOpenService>();
        SplatRegistrations.RegisterLazySingleton<IPathResolutionService, PathResolutionService>();
        SplatRegistrations.RegisterLazySingleton<IToolNavigationService, ToolNavigationService>();
        SplatRegistrations.RegisterLazySingleton<IResolveWorkflowService, ResolveWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<IApplicationStartupService, ApplicationStartupService>();
        SplatRegistrations.RegisterLazySingleton<IConnectionSessionCoordinator, ConnectionSessionCoordinator>();
        SplatRegistrations.RegisterLazySingleton<ISyncWorkflowService, SyncWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<ISubmitWorkflowService, SubmitWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<IReconcileWorkflowService, ReconcileWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<IUndoWorkflowService, UndoWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<IRefreshCoordinator, RefreshCoordinator>();
        SplatRegistrations.RegisterLazySingleton<IContextMenuRegistry, ContextMenuRegistry>();
        SplatRegistrations.RegisterLazySingleton<IContextMenuSettingsService, ContextMenuSettingsService>();
        SplatRegistrations.RegisterLazySingleton<IContextMenuComposer, ContextMenuComposer>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new AutoRefreshService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<UserSettings>()!,
            Locator.Current.GetService<IRefreshCoordinator>()!), typeof(IAutoRefreshService));
        Locator.CurrentMutable.RegisterLazySingleton(() => new DispatcherLatencyMonitor(
            Locator.Current.GetService<Serilog.ILogger>()!), typeof(DispatcherLatencyMonitor));
        SplatRegistrations.RegisterLazySingleton<ProgressQueueViewModel>();
        SplatRegistrations.RegisterLazySingleton<IFileContextMenuCommandRelay, FileContextMenuCommandRelay>();
        SplatRegistrations.RegisterLazySingleton<ResolveToolViewModel>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new CodeReviewToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<ICodeReviewService>()!,
            Locator.Current.GetService<ISwarmService>()!,
            Locator.Current.GetService<IDiffCoordinatorService>()!,
            Locator.Current.GetService<IDiffToolProvider>()!,
            Locator.Current.GetService<IUserCacheService>()!,
            Locator.Current.GetService<IToolNavigationService>()),
            typeof(CodeReviewToolViewModel));
        Locator.CurrentMutable.RegisterLazySingleton(() => new ToolCatalogService(
            Locator.Current.GetService<NavToolViewModel>()!,
            Locator.Current.GetService<BookmarkToolViewModel>()!,
            Locator.Current.GetService<PendingViewModel>()!,
            Locator.Current.GetService<UsersToolViewModel>()!,
            Locator.Current.GetService<WorkspacesToolViewModel>()!,
            Locator.Current.GetService<SearchToolViewModel>()!,
            Locator.Current.GetService<HistoryToolViewModel>()!,
            Locator.Current.GetService<ResolveToolViewModel>()!,
            Locator.Current.GetService<CommandLogViewModel>()!,
            Locator.Current.GetService<DiffToolViewModel>()!,
            Locator.Current.GetService<BlameToolViewModel>()!,
            Locator.Current.GetService<ChangeDetailsToolViewModel>()!,
            Locator.Current.GetService<CodeReviewToolViewModel>()!,
            Locator.Current.GetService<MergeCopyToolViewModel>()!,
            Locator.Current.GetService<RevisionGraphToolViewModel>()!),
            typeof(IToolCatalogService));
        Locator.CurrentMutable.RegisterLazySingleton(() => new DockFactory(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<IToolCatalogService>()!,
            Locator.Current.GetService<DiffToolViewModel>()!,
            Locator.Current.GetService<BlameToolViewModel>()!,
            Locator.Current.GetService<ChangeDetailsToolViewModel>()!,
            Locator.Current.GetService<CodeReviewToolViewModel>()!,
            Locator.Current.GetService<PendingViewModel>()!), typeof(DockFactory));
        SplatRegistrations.RegisterLazySingleton<IDiffToolProvider, DiffToolProvider>();
        SplatRegistrations.RegisterLazySingleton<IDragDropService, DragDropService>();
        SplatRegistrations.RegisterLazySingleton<ISelectionPathResolver, SelectionPathResolver>();
        SplatRegistrations.RegisterLazySingleton<IFileContextMenuService, FileContextMenuService>();
        SplatRegistrations.RegisterLazySingleton<IChangelistContextMenuService, ChangelistContextMenuService>();
        SplatRegistrations.RegisterLazySingleton<IWorkspaceContextMenuService, WorkspaceContextMenuService>();
        SplatRegistrations.RegisterLazySingleton<ChangeGroupsViewModel>();
        SplatRegistrations.RegisterLazySingleton<ToolSwitcherViewModel>();
        SplatRegistrations.RegisterLazySingleton<ILayoutService, LayoutService>();
        SplatRegistrations.RegisterLazySingleton<LayoutSidebarViewModel>();
        SplatRegistrations.RegisterLazySingleton<ToolSidebarViewModel>();
        SplatRegistrations.RegisterLazySingleton<MainWindowViewModel>();

        // Finalize our registration
        SplatRegistrations.SetupIOC();
    }

    private static void StartApplicationServices()
    {
        // Initialize authentication callback after IOC setup and after the shell has been assigned.
        var authService = Locator.Current.GetService<PerforceAuthenticationService>();
        var perforceService = Locator.Current.GetService<PerforceService>();
        if (authService != null && perforceService != null)
        {
            authService.Initialize(perforceService);
            Log.Logger.Information("Perforce authentication service initialized");
        }
        else
        {
            Log.Logger.Warning("Failed to initialize authentication service - services not found in DI container");
        }

        var connectionSessionCoordinator = Locator.Current.GetService<IConnectionSessionCoordinator>();
        connectionSessionCoordinator?.Start();

        // Start auto-refresh service if enabled in settings
        var autoRefreshService = Locator.Current.GetService<IAutoRefreshService>();
        if (autoRefreshService != null)
        {
            autoRefreshService.Start();
            Log.Logger.Information("Auto-refresh service initialized (Enabled: {Enabled}, Interval: {Interval} min)",
                autoRefreshService.IsEnabled, autoRefreshService.IntervalMinutes);
        }

        // Start dispatcher latency monitor for animation performance diagnostics
        var latencyMonitor = Locator.Current.GetService<DispatcherLatencyMonitor>();
        latencyMonitor?.Start();

        var startupService = Locator.Current.GetService<IApplicationStartupService>();
        if (startupService != null)
        {
            _ = RunApplicationStartupAsync(startupService);
        }
        else
        {
            Log.Logger.Warning("Failed to resolve application startup service");
        }
    }

    private static async Task RunApplicationStartupAsync(IApplicationStartupService startupService)
    {
        try
        {
            await startupService.StartAsync();
        }
        catch (Exception ex)
        {
            Log.Logger.Error(ex, "Application startup failed");
        }
    }

    /// <summary>
    /// Applies the specified theme mode to the application.
    /// </summary>
    private void ApplyTheme(ThemeMode mode)
    {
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

        RequestedThemeVariant = themeVariant;
        Log.Logger.Information("Applied theme: {Theme}", mode);
    }

    /// <summary>
    /// Applies a global typography scale by overriding Semi font-size token resources.
    /// </summary>
    public void ApplyFontScale(double scale)
    {
        CaptureBaseFontSizes();

        double clampedScale = Math.Clamp(scale, UserSettings.MinFontScale, UserSettings.MaxFontScale);

        for (int i = 0; i < FontScaleResourceKeys.Length; i++)
        {
            string resourceKey = FontScaleResourceKeys[i];
            if (!_baseFontSizes.TryGetValue(resourceKey, out double baseValue))
            {
                continue;
            }

            double scaledValue = Math.Round(baseValue * clampedScale, 2);
            Resources[resourceKey] = scaledValue;
            Resources[AppVarFontScaleKeys[i]] = scaledValue;
        }

        Log.Logger.Debug("Applied font scale: {Scale}", clampedScale);
    }

    private void CaptureBaseFontSizes()
    {
        if (_baseFontSizes.Count == FontScaleResourceKeys.Length)
        {
            return;
        }

        ThemeVariant? theme = ActualThemeVariant;

        foreach (string resourceKey in FontScaleResourceKeys)
        {
            if (_baseFontSizes.ContainsKey(resourceKey))
            {
                continue;
            }

            if (!TryGetResource(resourceKey, theme, out object? value))
            {
                continue;
            }

            if (value is double doubleValue)
            {
                _baseFontSizes[resourceKey] = doubleValue;
                continue;
            }

            if (value is float floatValue)
            {
                _baseFontSizes[resourceKey] = floatValue;
                continue;
            }

            if (value is int intValue)
            {
                _baseFontSizes[resourceKey] = intValue;
            }
        }
    }

    private sealed class SplatServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType)
        {
            return Locator.Current.GetService(serviceType);
        }
    }
}
