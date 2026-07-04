using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Dialogs;
using Splat;

namespace B4U.Composition;

public static class DialogRegistrations
{
    public static void Register()
    {
        SplatRegistrations.RegisterLazySingleton<IDialogHost, DialogService>();
        SplatRegistrations.RegisterLazySingleton<ICommonDialogCoordinator, CommonDialogCoordinator>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new SettingsDialogCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            Locator.Current.GetService<IAutoRefreshService>()!,
            Locator.Current.GetService<B4U.Perforce.PerforceService>()!,
            Locator.Current.GetService<IContextMenuRegistry>()!,
            Locator.Current.GetService<IContextMenuSettingsService>()!,
            () => Locator.Current.GetService<IToolCatalogService>(),
            Locator.Current.GetService<DiagnosticsTelemetryService>()!,
            Locator.Current.GetService<IDialogHost>()!), typeof(SettingsDialogCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() =>
            Locator.Current.GetService<SettingsDialogCoordinator>()!, typeof(ISettingsDialogCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() => new ConnectionDialogCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<ConnectionManager>()!,
            () => Locator.Current.GetService<IDialogService>()!,
            Locator.Current.GetService<IDialogHost>()!), typeof(ConnectionDialogCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() =>
            Locator.Current.GetService<ConnectionDialogCoordinator>()!, typeof(IConnectionDialogCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() => new ExternalToolsDialogCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<IExternalToolService>()!,
            () => Locator.Current.GetService<IDialogService>()!,
            Locator.Current.GetService<IDialogHost>()!), typeof(ExternalToolsDialogCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() =>
            Locator.Current.GetService<ExternalToolsDialogCoordinator>()!, typeof(IExternalToolsDialogCoordinator));
        SplatRegistrations.RegisterLazySingleton<IIconEditorDialogCoordinator, IconEditorDialogCoordinator>();
        SplatRegistrations.RegisterLazySingleton<IOnboardingDialogCoordinator, OnboardingDialogCoordinator>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new PerforceWorkflowDialogCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<B4U.Perforce.PerforceService>()!,
            () => Locator.Current.GetService<IDialogService>()!,
            Locator.Current.GetService<IDialogHost>()!), typeof(IPerforceWorkflowDialogCoordinator));
        SplatRegistrations.RegisterLazySingleton<IReviewDialogCoordinator, ReviewDialogCoordinator>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new DialogFacade(
            Locator.Current.GetService<IDialogHost>()!,
            Locator.Current.GetService<ICommonDialogCoordinator>()!,
            Locator.Current.GetService<ISettingsDialogCoordinator>()!,
            Locator.Current.GetService<IConnectionDialogCoordinator>()!,
            Locator.Current.GetService<IExternalToolsDialogCoordinator>()!,
            Locator.Current.GetService<IIconEditorDialogCoordinator>()!,
            Locator.Current.GetService<IOnboardingDialogCoordinator>()!,
            Locator.Current.GetService<IPerforceWorkflowDialogCoordinator>()!,
            Locator.Current.GetService<IReviewDialogCoordinator>()!),
            typeof(IDialogService));
    }
}
