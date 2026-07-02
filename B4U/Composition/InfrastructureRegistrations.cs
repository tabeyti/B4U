using System;
using B4U.Configuration;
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
        Locator.CurrentMutable.RegisterLazySingleton(() => OperatingSystem.IsWindows()
            ? NativeNotificationServiceLoader.Create(
                Locator.Current.GetService<UserSettings>()!,
                Locator.Current.GetService<Serilog.ILogger>()!)
            : new UnsupportedNativeNotificationService(), typeof(INativeNotificationService));
        SplatRegistrations.RegisterLazySingleton<IWindowActivityService, WindowActivityService>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new NotificationService(
            Locator.Current.GetService<UserSettings>()!,
            Locator.Current.GetService<INativeNotificationService>()!,
            Locator.Current.GetService<IWindowActivityService>()!,
            Locator.Current.GetService<Serilog.ILogger>()!), typeof(INotificationService));
        SplatRegistrations.RegisterLazySingleton<IDocumentationService, DocumentationService>();
        SplatRegistrations.RegisterLazySingleton<ITrayIconService, TrayIconService>();
        SplatRegistrations.RegisterLazySingleton<ITrayWindowService, TrayWindowService>();
        SplatRegistrations.RegisterLazySingleton<IClipboardService, ClipboardService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmCommandLogService, SwarmCommandLogService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmApiClient, SwarmApiClient>();
        SplatRegistrations.RegisterLazySingleton<ISwarmConfigurationResolver, SwarmConfigurationResolver>();
        SplatRegistrations.RegisterLazySingleton<ISwarmRequestContext, SwarmRequestContext>();
        SplatRegistrations.RegisterLazySingleton<ISwarmConnectionState, SwarmConnectionStateService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmBrowserService, SwarmBrowserService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmReviewStatusService, SwarmReviewQueryService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmReviewQueryService, SwarmReviewQueryService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmReviewFileService, SwarmReviewFileService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmReviewCommentService, SwarmReviewCommentService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmReviewMutationService, SwarmReviewMutationService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmDirectoryService, SwarmUserDirectoryService>();
        SplatRegistrations.RegisterLazySingleton<ISwarmService, SwarmService>();
        SplatRegistrations.RegisterLazySingleton<ICodeReviewService, CodeReviewService>();
        SplatRegistrations.RegisterLazySingleton<ICommandLogService, CommandLogService>();
        SplatRegistrations.RegisterLazySingleton<DiagnosticsTelemetryService>();
        SplatRegistrations.RegisterLazySingleton<IDiagnosticsToolLauncher, DiagnosticsToolLauncher>();
        SplatRegistrations.RegisterLazySingleton<ConnectionManager>();
        SplatRegistrations.RegisterLazySingleton<PerforceService>();
        SplatRegistrations.RegisterLazySingleton<AppState>();
        SplatRegistrations.RegisterLazySingleton<PerforceAuthenticationService>();
    }
}
