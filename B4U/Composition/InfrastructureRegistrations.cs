using B4U.Perforce;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Tools;
using B4U.State;
using Splat;

namespace B4U.Composition;

public static class InfrastructureRegistrations
{
    public static void Register()
    {
        SplatRegistrations.RegisterLazySingleton<INotificationService, NotificationService>();
        SplatRegistrations.RegisterLazySingleton<IDocumentationService, DocumentationService>();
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
        SplatRegistrations.RegisterLazySingleton<AppState>();
        SplatRegistrations.RegisterLazySingleton<PerforceAuthenticationService>();
    }
}
