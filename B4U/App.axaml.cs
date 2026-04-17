using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Dock.Model.Core;
using Dock.Serializer;
using Microsoft.Extensions.Configuration;
using B4U.Configuration;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.Views;
using Serilog;
using Splat;

namespace B4U;

/// <summary>
/// Defines the Avalonia application bootstrap and dependency registration for the desktop shell.
/// </summary>
public partial class App : Application
{
    private static readonly string UserDataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".b4u-public");

    private static readonly string UserSettingsPath = Path.Combine(UserDataFolder, "usersettings.json");
    private static readonly string LayoutSettingsPath = Path.Combine(UserDataFolder, "layoutsettings.json");

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        Directory.CreateDirectory(UserDataFolder);

        IConfigurationRoot configuration = CreateConfiguration();
        RegisterServices(configuration);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = Locator.Current.GetService<MainWindowViewModel>()
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static IConfigurationRoot CreateConfiguration()
    {
        string basePath = AppContext.BaseDirectory ?? Directory.GetCurrentDirectory();
        EnsureJsonFile(UserSettingsPath);
        EnsureJsonFile(LayoutSettingsPath);

        return new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json")
            .AddJsonFile(UserSettingsPath)
            .AddJsonFile(LayoutSettingsPath)
            .Build();
    }

    private static void EnsureJsonFile(string path)
    {
        if (!File.Exists(path))
        {
            File.WriteAllText(path, "{}");
        }
    }

    private static void RegisterServices(IConfiguration configuration)
    {
        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(configuration)
            .CreateLogger();

        AppSettings appSettings = new(UserDataFolder);
        UserSettings userSettings = new(UserSettingsPath);
        LayoutSettings layoutSettings = new(LayoutSettingsPath);
        configuration.Bind(appSettings);
        configuration.Bind(userSettings);
        configuration.Bind(layoutSettings);

        SplatRegistrations.RegisterConstant(Log.Logger);
        SplatRegistrations.RegisterConstant(appSettings);
        SplatRegistrations.RegisterConstant(userSettings);
        SplatRegistrations.RegisterConstant(layoutSettings);
        SplatRegistrations.RegisterConstant<IDockSerializer>(new DockSerializer(new SplatServiceProvider()));
        SplatRegistrations.RegisterLazySingleton<AppState>();
        SplatRegistrations.RegisterLazySingleton<ConnectionManager>();
        SplatRegistrations.RegisterLazySingleton<INotificationService, NotificationService>();
        SplatRegistrations.RegisterLazySingleton<HeaderStatusViewModel>();
        SplatRegistrations.RegisterLazySingleton<ConnectionsToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<PendingToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<DiffToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<DockFactory>();
        SplatRegistrations.RegisterLazySingleton<MainWindowViewModel>();
        SplatRegistrations.SetupIOC();
    }

    private sealed class SplatServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType)
        {
            return Locator.Current.GetService(serviceType);
        }
    }
}
