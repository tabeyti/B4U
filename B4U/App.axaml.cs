using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Dock.Model;
using Dock.Model.Core;
using Dock.Serializer;
using Microsoft.Extensions.Configuration;
using B4U.Configuration;
using B4U.Configurations;
using B4U.Perforce;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using B4U.Views;
using Dock.Settings;
using Semi.Avalonia;
using Serilog;
using Splat;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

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
        }

        base.OnFrameworkInitializationCompleted();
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
        SplatRegistrations.RegisterLazySingleton<IUiCustomizationService, UiCustomizationService>();
        SplatRegistrations.RegisterLazySingleton<IDialogService, DialogService>();
        SplatRegistrations.RegisterLazySingleton<INotificationService, NotificationService>();
        SplatRegistrations.RegisterLazySingleton<IClipboardService, ClipboardService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmService, SwarmService>();
        SplatRegistrations.RegisterLazySingleton<ICommandLogService, CommandLogService>();
        SplatRegistrations.RegisterLazySingleton<ConnectionManager>();
        SplatRegistrations.RegisterLazySingleton<PerforceService>();
        SplatRegistrations.RegisterLazySingleton<IUserCacheService, UserCacheService>();
        SplatRegistrations.RegisterLazySingleton<IUserAvatarService, UserAvatarService>();
        SplatRegistrations.RegisterLazySingleton<PerforceAuthenticationService>();
        SplatRegistrations.RegisterLazySingleton<AppState>();
        SplatRegistrations.RegisterLazySingleton<NavToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<PathBarViewModel>();
        SplatRegistrations.RegisterLazySingleton<HeaderStatusViewModel>();
        SplatRegistrations.RegisterLazySingleton<SearchToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<HistoryToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<CommandLogViewModel>();
        SplatRegistrations.RegisterLazySingleton<UsersToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<IBookmarkService, BookmarkService>();
        SplatRegistrations.RegisterLazySingleton<BookmarkToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<WorkspacesToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<IResolveService, ResolveService>();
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
            change => Locator.Current.GetService<CommandRelayManager>()!.OpenSubmittedChangeAsync(change)),
            typeof(BlameToolViewModel));
        Locator.CurrentMutable.RegisterLazySingleton(() => new ChangeDetailsToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<ISwarmService>()!,
            Locator.Current.GetService<AppState>()!,
            Locator.Current.GetService<UserSettings>()!),
            typeof(ChangeDetailsToolViewModel));
        SplatRegistrations.RegisterLazySingleton<IRefreshCoordinator, RefreshCoordinator>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new AutoRefreshService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<UserSettings>()!,
            Locator.Current.GetService<IRefreshCoordinator>()!), typeof(IAutoRefreshService));
        SplatRegistrations.RegisterLazySingleton<ProgressQueueViewModel>();
        SplatRegistrations.RegisterLazySingleton<CommandRelayManager>();
        Locator.CurrentMutable.RegisterLazySingleton(
            () => Locator.Current.GetService<CommandRelayManager>()!,
            typeof(IFileContextMenuCommandRelay));
        Locator.CurrentMutable.RegisterLazySingleton(() => new ResolveToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<IResolveService>()!,
            () => Locator.Current.GetService<CommandRelayManager>(),
            Locator.Current.GetService<IExternalDiffService>()!,
            Locator.Current.GetService<IExternalMergeService>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<IRefreshCoordinator>()!,
            Locator.Current.GetService<ProgressQueueViewModel>()!),
            typeof(ResolveToolViewModel));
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
            Locator.Current.GetService<ChangeDetailsToolViewModel>()!),
            typeof(IToolCatalogService));
        Locator.CurrentMutable.RegisterLazySingleton(() => new DockFactory(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<IToolCatalogService>()!,
            Locator.Current.GetService<DiffToolViewModel>()!,
            Locator.Current.GetService<BlameToolViewModel>()!,
            Locator.Current.GetService<ChangeDetailsToolViewModel>()!,
            Locator.Current.GetService<PendingViewModel>()!), typeof(DockFactory));
        Locator.CurrentMutable.RegisterLazySingleton(
            () => Locator.Current.GetService<DockFactory>()!,
            typeof(IDiffToolProvider));
        SplatRegistrations.RegisterLazySingleton<IDragDropService, DragDropService>();
        SplatRegistrations.RegisterLazySingleton<ISelectionPathResolver, SelectionPathResolver>();
        SplatRegistrations.RegisterLazySingleton<IFileContextMenuService, FileContextMenuService>();
        SplatRegistrations.RegisterLazySingleton<IChangelistContextMenuService, ChangelistContextMenuService>();
        SplatRegistrations.RegisterLazySingleton<ChangeGroupsViewModel>();
        SplatRegistrations.RegisterLazySingleton<ToolSwitcherViewModel>();
        SplatRegistrations.RegisterLazySingleton<ILayoutService, LayoutService>();
        SplatRegistrations.RegisterLazySingleton<LayoutSidebarViewModel>();
        SplatRegistrations.RegisterLazySingleton<ToolSidebarViewModel>();
        SplatRegistrations.RegisterLazySingleton<MainWindowViewModel>();

        // Finalize our registration
        SplatRegistrations.SetupIOC();

        // Initialize authentication callback after IOC setup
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

        // Force startup orchestration to initialize immediately rather than waiting
        // for Pending-related UI behaviors to resolve it lazily.
        var commandRelayManager = Locator.Current.GetService<CommandRelayManager>();
        if (commandRelayManager == null)
        {
            Log.Logger.Warning("Failed to resolve CommandRelayManager at startup");
        }

        // Start auto-refresh service if enabled in settings
        var autoRefreshService = Locator.Current.GetService<IAutoRefreshService>();
        if (autoRefreshService != null)
        {
            autoRefreshService.Start();
            Log.Logger.Information("Auto-refresh service initialized (Enabled: {Enabled}, Interval: {Interval} min)",
                autoRefreshService.IsEnabled, autoRefreshService.IntervalMinutes);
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

        foreach (string resourceKey in FontScaleResourceKeys)
        {
            if (!_baseFontSizes.TryGetValue(resourceKey, out double baseValue))
            {
                continue;
            }

            double scaledValue = Math.Round(baseValue * clampedScale, 2);
            Resources[resourceKey] = scaledValue;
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
