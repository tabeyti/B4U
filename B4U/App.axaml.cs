using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using B4U.Composition;
using Dock.Model;
using Dock.Model.Core;
using Dock.Serializer;
using Microsoft.Extensions.Configuration;
using B4U.Common;
using B4U.Configuration;
using B4U.Configurations;
using B4U.Perforce;
using B4U.LaneGrapher.LaneGraph;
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
    // Default remains profile-based, but test runs can opt into an isolated folder.
    private static readonly string UserDataFolder = ResolveUserDataFolder();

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
        Log.Logger.Information("Using user data folder: {UserDataFolder}", UserDataFolder);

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

        var perforceService = Locator.Current.GetService<PerforceService>();
        if (userSettings?.NativeLogging != null && perforceService != null)
        {
            perforceService.ConfigureNativeLogging(
                userSettings.NativeLogging.IsEnabled,
                userSettings.NativeLogging.IncludeRawPayloads);
        }
        ConfigureLaneGraphDiagnostics(userSettings);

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
        Directory.CreateDirectory(LogsFolderPath);
        Environment.SetEnvironmentVariable("LOGSFOLDER", LogsFolderPath);
        Environment.SetEnvironmentVariable("B4U_NATIVE_LOG_DIR", LogsFolderPath);
        Environment.SetEnvironmentVariable("B4U_NATIVE_LOG_FILE", Path.Combine(LogsFolderPath, "native-perforce.log"));
        Environment.SetEnvironmentVariable("B4U_NATIVE_LOG_ENABLED", "0");
        Environment.SetEnvironmentVariable("B4U_NATIVE_LOG_INCLUDE_PAYLOADS", "0");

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

    private static string ResolveUserDataFolder()
    {
        string? envOverride = Environment.GetEnvironmentVariable("B4U_CONFIG_DIR");
        if (!string.IsNullOrWhiteSpace(envOverride))
        {
            return Path.GetFullPath(envOverride);
        }

        string[] args = Environment.GetCommandLineArgs();
        for (int i = 1; i < args.Length; i++)
        {
            string arg = args[i];

            if (arg.StartsWith("--config-dir=", StringComparison.OrdinalIgnoreCase))
            {
                string value = arg.Substring("--config-dir=".Length).Trim();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return Path.GetFullPath(value);
                }
            }

            if (arg.Equals("--config-dir", StringComparison.OrdinalIgnoreCase)
                && i + 1 < args.Length)
            {
                string value = args[i + 1].Trim();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return Path.GetFullPath(value);
                }
            }

            if (arg.Equals("--fresh-config", StringComparison.OrdinalIgnoreCase))
            {
                string runId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff");
                string uniqueFolder = Path.Combine(
                    Path.GetTempPath(),
                    "b4u",
                    "fresh-config",
                    $"{runId}-{Guid.NewGuid():N}");
                return uniqueFolder;
            }
        }

#if DEBUG
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".b4u", "dev");
#else
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".b4u");
#endif
    }

    private void RegisterServices(IConfiguration configuration)
    {
        AppComposition.RegisterServices(
            configuration,
            LogsFolderPath,
            UserSettingsPath,
            LayoutSettingsPath,
            ExternalToolSettingsPath);
    }

    private static void StartApplicationServices()
    {
        // Initialize authentication callback after IOC setup and after the shell has been assigned.
        var authService = Locator.Current.GetService<PerforceAuthenticationService>();
        var perforceService = Locator.Current.GetService<PerforceService>();
        if (authService != null && perforceService != null)
        {
            authService.Initialize(perforceService);
            var userSettings = Locator.Current.GetService<UserSettings>();
            if (userSettings?.NativeLogging != null)
            {
                perforceService.ConfigureNativeLogging(
                    userSettings.NativeLogging.IsEnabled,
                    userSettings.NativeLogging.IncludeRawPayloads);
            }
            ConfigureLaneGraphDiagnostics(userSettings);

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

    private static void ConfigureLaneGraphDiagnostics(UserSettings? userSettings)
    {
        bool enabled = userSettings?.LaneGraphDiagnostics?.IsEnabled ?? false;
        string? envOverride = Environment.GetEnvironmentVariable("B4U_LANE_GRAPH_DIAGNOSTICS");
        if (!string.IsNullOrWhiteSpace(envOverride))
        {
            enabled = envOverride.Equals("1", StringComparison.OrdinalIgnoreCase)
                || envOverride.Equals("true", StringComparison.OrdinalIgnoreCase)
                || envOverride.Equals("yes", StringComparison.OrdinalIgnoreCase)
                || envOverride.Equals("on", StringComparison.OrdinalIgnoreCase);
        }

        LaneGraphDiagnostics.Configure(enabled);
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
}
