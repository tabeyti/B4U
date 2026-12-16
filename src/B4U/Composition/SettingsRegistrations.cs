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
        SplatRegistrations.RegisterLazySingleton<IToolPreferenceService, ToolPreferenceService>();
        SplatRegistrations.RegisterLazySingleton<IUiCustomizationService, UiCustomizationService>();
    }
}
