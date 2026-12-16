using B4U.Configuration;
using B4U.Configurations;
using B4U.Services;
using Dock.Model;
using Dock.Model.Core;
using Dock.Serializer;
using Microsoft.Extensions.Configuration;
using Serilog;
using Splat;
using System;

namespace B4U.Composition;

public static class AppComposition
{
    public static void RegisterServices(
        IConfiguration configuration,
        string logsFolderPath,
        string userSettingsPath,
        string layoutSettingsPath,
        string externalToolSettingsPath)
    {
        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(configuration)
            .CreateLogger();
        Log.Logger.Information("New session");
        SplatRegistrations.RegisterConstant(Log.Logger);

        var appSettings = new AppSettings(logsFolderPath);
        var userSettings = new UserSettings(userSettingsPath);
        var layoutSettings = new LayoutSettings(layoutSettingsPath);
        var externalToolSettings = ExternalToolSettings.Load(externalToolSettingsPath);
        configuration.Bind(appSettings);
        configuration.Bind(userSettings);
        userSettings.TopBarAnimation.MigrateRemovedPatterns();
        configuration.Bind(layoutSettings);
        int loadedToolPreferenceCount = userSettings.LoadJsonBackedSettings();
        Log.Logger.Information("Loaded {ToolPreferenceCount} tool preference sets from user settings", loadedToolPreferenceCount);

        SplatRegistrations.RegisterConstant<IDockSerializer>(new DockSerializer(new SplatServiceProvider()));
        SplatRegistrations.RegisterConstant<IDockState>(new DockState());

        SettingsRegistrations.Register(appSettings, userSettings, layoutSettings, externalToolSettings);
        InfrastructureRegistrations.Register();
        WorkflowRegistrations.Register();
        ContextMenuRegistrations.Register();
        DialogRegistrations.Register();
        ToolRegistrations.Register();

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
