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
        Locator.CurrentMutable.RegisterLazySingleton(() => new DiagnosticsTelemetryService(
            Locator.Current.GetService<UserSettings>()!,
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<ICommandLogService>()!,
            Locator.Current.GetService<ISwarmCommandLogService>()!,
            Locator.Current.GetService<DispatcherLatencyMonitor>()!), typeof(DiagnosticsTelemetryService));
        Locator.CurrentMutable.RegisterLazySingleton(() => new DiagnosticsToolLauncher(
            Locator.Current.GetService<UserSettings>()!,
            Locator.Current.GetService<DiagnosticsTelemetryService>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<Serilog.ILogger>()!), typeof(IDiagnosticsToolLauncher));
        SplatRegistrations.RegisterLazySingleton<ConnectionManager>();
        SplatRegistrations.RegisterLazySingleton<PerforceService>();
        SplatRegistrations.RegisterLazySingleton<AppState>();
        SplatRegistrations.RegisterLazySingleton<PerforceAuthenticationService>();
    }
}
