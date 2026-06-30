using B4U.Configuration;
using B4U.Configurations;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.ExternalTools;
using Splat;

namespace B4U.Composition;

public static class SettingsRegistrations
{
    public static void Register(
        AppSettings appSettings,
        UserSettings userSettings,
        LayoutSettings layoutSettings,
        ExternalToolSettings externalToolSettings)
    {
        SplatRegistrations.RegisterConstant(appSettings);
        SplatRegistrations.RegisterConstant(userSettings);
        SplatRegistrations.RegisterConstant(layoutSettings);
        SplatRegistrations.RegisterConstant(externalToolSettings);
        Locator.CurrentMutable.RegisterLazySingleton(
            ExternalToolProcessStartInfoFactories.CreateCurrent,
            typeof(IExternalToolProcessStartInfoFactory));
        SplatRegistrations.RegisterLazySingleton<IExternalToolService, ExternalToolService>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new ToolPreferenceService(
            Locator.Current.GetService<UserSettings>()!,
            Locator.Current.GetService<Serilog.ILogger>()!), typeof(IToolPreferenceService));
        Locator.CurrentMutable.RegisterLazySingleton(() => new UiCustomizationService(
            Locator.Current.GetService<UserSettings>()!), typeof(IUiCustomizationService));
    }
}
