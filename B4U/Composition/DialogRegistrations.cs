using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Dialogs;
using Splat;

namespace B4U.Composition;

public static class DialogRegistrations
{
    public static void Register()
    {
        Locator.CurrentMutable.RegisterLazySingleton(() => new DialogService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!), typeof(IDialogHost));
        Locator.CurrentMutable.RegisterLazySingleton(() => new CommonDialogCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<IDialogHost>()!), typeof(ICommonDialogCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() => new SettingsDialogCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            Locator.Current.GetService<IAutoRefreshService>()!,
            Locator.Current.GetService<B4U.Perforce.PerforceService>()!,
            Locator.Current.GetService<IContextMenuRegistry>()!,
            Locator.Current.GetService<IContextMenuSettingsService>()!,
            () => Locator.Current.GetService<IToolCatalogService>(),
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
        Locator.CurrentMutable.RegisterLazySingleton(() => new IconEditorDialogCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            Locator.Current.GetService<IUiCustomizationService>()!,
            Locator.Current.GetService<IDialogHost>()!), typeof(IIconEditorDialogCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() => new OnboardingDialogCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            Locator.Current.GetService<SettingsDialogCoordinator>()!,
            Locator.Current.GetService<ConnectionDialogCoordinator>()!,
            Locator.Current.GetService<ExternalToolsDialogCoordinator>()!,
            Locator.Current.GetService<IDocumentationService>()!,
            Locator.Current.GetService<IDialogHost>()!), typeof(IOnboardingDialogCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() => new PerforceWorkflowDialogCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<B4U.Perforce.PerforceService>()!,
            () => Locator.Current.GetService<IDialogService>()!,
            Locator.Current.GetService<IDialogHost>()!), typeof(IPerforceWorkflowDialogCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() => new ReviewDialogCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<B4U.Perforce.PerforceService>()!,
            Locator.Current.GetService<ISwarmService>()!,
            Locator.Current.GetService<IToolNavigationService>()!,
            Locator.Current.GetService<IDialogHost>()!), typeof(IReviewDialogCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() => new DialogFacade(
            Locator.Current.GetService<IDialogHost>()!,
            Locator.Current.GetService<ICommonDialogCoordinator>()!,
            Locator.Current.GetService<ISettingsDialogCoordinator>()!,
            Locator.Current.GetService<IConnectionDialogCoordinator>()!,
            Locator.Current.GetService<IExternalToolsDialogCoordinator>()!,
            Locator.Current.GetService<IIconEditorDialogCoordinator>()!,
            Locator.Current.GetService<IOnboardingDialogCoordinator>()!,
            Locator.Current.GetService<IPerforceWorkflowDialogCoordinator>()!,
            Locator.Current.GetService<IReviewDialogCoordinator>()!), typeof(IDialogService));
    }
}
