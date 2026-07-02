using B4U.Perforce;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Lifecycle;
using B4U.Services.Pending;
using B4U.Services.Tools;
using B4U.Services.Workflows;
using B4U.ViewModels.Tools.Pending;
using Splat;

namespace B4U.Composition;

public static class WorkflowRegistrations
{
    public static void Register()
    {
        SplatRegistrations.RegisterLazySingleton<INavFileStatusRefreshService, NavFileStatusRefreshService>();
        SplatRegistrations.RegisterLazySingleton<INavTreeService, NavTreeService>();
        SplatRegistrations.RegisterLazySingleton<INavPathSyncService, NavPathSyncService>();
        SplatRegistrations.RegisterLazySingleton<IResolveService, ResolveService>();
        SplatRegistrations.RegisterLazySingleton<IBranchService, BranchService>();
        SplatRegistrations.RegisterLazySingleton<IStreamService, StreamService>();
        SplatRegistrations.RegisterLazySingleton<IMergeOperationService, MergeOperationService>();
        SplatRegistrations.RegisterLazySingleton<IExternalDiffService, ExternalDiffService>();
        SplatRegistrations.RegisterLazySingleton<IExternalMergeService, ExternalMergeService>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new FileOperationService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<INotificationService>()!,
            () => Locator.Current.GetService<PendingViewModel>()!), typeof(IFileOperationService));
        SplatRegistrations.RegisterLazySingleton<IPendingChangelistPicker, PendingChangelistPicker>();
        SplatRegistrations.RegisterLazySingleton<IPendingFileWorkflowService, PendingFileWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<IPendingDataRefreshService, PendingDataRefreshService>();
        SplatRegistrations.RegisterLazySingleton<IPendingChangeRefreshService, PendingChangeRefreshService>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new ChangeGroupService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            () => Locator.Current.GetService<PendingViewModel>()), typeof(IChangeGroupService));
        Locator.CurrentMutable.RegisterLazySingleton(() => new DiffCoordinatorService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<IExternalDiffService>()!,
            Locator.Current.GetService<IDiffToolProvider>()!,
            () => Locator.Current.GetService<PendingViewModel>()), typeof(IDiffCoordinatorService));
        SplatRegistrations.RegisterLazySingleton<IBookmarkWorkflowService, BookmarkWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<ILabelWorkflowService, LabelWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<IFileOpenService, FileOpenService>();
        SplatRegistrations.RegisterLazySingleton<IPathResolutionService, PathResolutionService>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new ToolNavigationService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<B4U.State.AppState>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<ISwarmConnectionState>()!,
            Locator.Current.GetService<ISwarmBrowserService>()!,
            Locator.Current.GetService<INotificationService>()!,
            () => Locator.Current.GetService<B4U.ViewModels.DockFactory>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.NavToolViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.HistoryToolViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.WorkspacesToolViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.UsersToolViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.ChangeDetailsToolViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.CodeReview.CodeReviewToolViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.RevisionGraphToolViewModel>()!),
            typeof(IToolNavigationService));
        SplatRegistrations.RegisterLazySingleton<IResolveWorkflowService, ResolveWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<IStreamWorkspaceService, StreamWorkspaceService>();
        SplatRegistrations.RegisterLazySingleton<IOnboardingService, OnboardingService>();
        SplatRegistrations.RegisterLazySingleton<IAccessKeyService, AccessKeyService>();
        SplatRegistrations.RegisterLazySingleton<IApplicationStartupService, ApplicationStartupService>();
        SplatRegistrations.RegisterLazySingleton<IConnectionSessionCoordinator, ConnectionSessionCoordinator>();
        SplatRegistrations.RegisterLazySingleton<ISyncWorkflowService, SyncWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<ISubmitWorkflowService, SubmitWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<IReconcileWorkflowService, ReconcileWorkflowService>();
        SplatRegistrations.RegisterLazySingleton<IUndoWorkflowService, UndoWorkflowService>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new RefreshCoordinator(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.Pending.PendingViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.Pending.OpenedFilesGridViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.Pending.ShelvedFilesGridViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.NavToolViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.HistoryToolViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.UsersToolViewModel>()!,
            () => Locator.Current.GetService<B4U.ViewModels.Tools.WorkspacesToolViewModel>()!),
            typeof(IRefreshCoordinator));
        Locator.CurrentMutable.RegisterLazySingleton(() => new AutoRefreshService(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            Locator.Current.GetService<IRefreshCoordinator>()!), typeof(IAutoRefreshService));
        Locator.CurrentMutable.RegisterLazySingleton(() => new DispatcherLatencyMonitor(
            Locator.Current.GetService<Serilog.ILogger>()!), typeof(DispatcherLatencyMonitor));
        Locator.CurrentMutable.RegisterLazySingleton(() => new FileContextMenuCommandRelay(
            Locator.Current.GetService<IPendingFileWorkflowService>()!,
            Locator.Current.GetService<IRefreshCoordinator>()!,
            Locator.Current.GetService<IFileOpenService>()!,
            Locator.Current.GetService<IDiffCoordinatorService>()!,
            Locator.Current.GetService<IToolNavigationService>()!,
            Locator.Current.GetService<IResolveWorkflowService>()!,
            Locator.Current.GetService<IPathResolutionService>()!,
            Locator.Current.GetService<IBookmarkWorkflowService>()!,
            Locator.Current.GetService<ISyncWorkflowService>()!,
            Locator.Current.GetService<IReconcileWorkflowService>()!,
            Locator.Current.GetService<IFileOperationService>()!,
            Locator.Current.GetService<IPendingChangelistPicker>()!,
            Locator.Current.GetService<ISubmitWorkflowService>()!,
            Locator.Current.GetService<IExternalToolService>()!,
            Locator.Current.GetService<ILabelWorkflowService>()!,
            Locator.Current.GetService<PerforceService>()!),
            typeof(IFileContextMenuCommandRelay));
        SplatRegistrations.RegisterLazySingleton<IDiffToolProvider, DiffToolProvider>();
        SplatRegistrations.RegisterLazySingleton<IDragDropService, DragDropService>();
        SplatRegistrations.RegisterLazySingleton<ISelectionPathResolver, SelectionPathResolver>();
        SplatRegistrations.RegisterLazySingleton<ILayoutService, LayoutService>();
    }
}
