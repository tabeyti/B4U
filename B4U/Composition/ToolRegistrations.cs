using B4U.Perforce;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Tools;
using B4U.Services.Workflows;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.CodeReview;
using B4U.ViewModels.Tools.MergeCopy;
using B4U.ViewModels.Tools.Pending;
using B4U.ViewModels.Tools.Streams;
using Splat;

namespace B4U.Composition;

public static class ToolRegistrations
{
    public static void Register()
    {
        SplatRegistrations.RegisterLazySingleton<ISearchQueryParser, SearchQueryParser>();
        SplatRegistrations.RegisterLazySingleton<ISearchQueryPlanner, SearchQueryPlanner>();
        SplatRegistrations.RegisterLazySingleton<ISearchService, SearchService>();
        SplatRegistrations.RegisterLazySingleton<IRevisionGraphService, RevisionGraphService>();
        SplatRegistrations.RegisterLazySingleton<IRevisionGraphLayoutService, RevisionGraphLayoutService>();
        SplatRegistrations.RegisterLazySingleton<ITimeLapseService, TimeLapseService>();
        SplatRegistrations.RegisterLazySingleton<IStreamGraphLayoutService, StreamGraphLayoutService>();
        SplatRegistrations.RegisterLazySingleton<IUserCacheService, UserCacheService>();
        SplatRegistrations.RegisterLazySingleton<IUserAvatarService, UserAvatarService>();
        SplatRegistrations.RegisterLazySingleton<NavToolViewModel>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new PathBarViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<B4U.State.AppState>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            Locator.Current.GetService<NavToolViewModel>()!,
            () => Locator.Current.GetService<DockFactory>()!),
            typeof(PathBarViewModel));
        SplatRegistrations.RegisterLazySingleton<HeaderStatusViewModel>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new SearchToolViewModel(
            Locator.Current.GetService<ISearchQueryParser>()!,
            Locator.Current.GetService<ISearchQueryPlanner>()!,
            Locator.Current.GetService<ISearchService>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<IClipboardService>()!,
            Locator.Current.GetService<IToolNavigationService>()!,
            Locator.Current.GetService<HistoryToolViewModel>()!,
            () => Locator.Current.GetService<DockFactory>()!,
            Locator.Current.GetService<B4U.State.AppState>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!),
            typeof(SearchToolViewModel));
        SplatRegistrations.RegisterLazySingleton<HistoryToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<RevisionGraphToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<TimeLapseToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<CommandLogViewModel>();
        SplatRegistrations.RegisterLazySingleton<UsersToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<StreamsToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<LabelsToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<IBookmarkService, BookmarkService>();
        SplatRegistrations.RegisterLazySingleton<BookmarkToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<WorkspacesToolViewModel>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new MergeCopyToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<IBranchService>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<IDiffCoordinatorService>()!,
            Locator.Current.GetService<PerforceService>()!),
            typeof(MergeCopyToolViewModel));
        SplatRegistrations.RegisterLazySingleton<OpenedFilesGridViewModel>();
        SplatRegistrations.RegisterLazySingleton<ShelvedFilesGridViewModel>();
        SplatRegistrations.RegisterLazySingleton<PendingChangeDetailsViewModel>();
        SplatRegistrations.RegisterLazySingleton<PendingViewModel>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new DiffToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<IClipboardService>()!,
            Locator.Current.GetService<INotificationService>()!),
            typeof(DiffToolViewModel));
        Locator.CurrentMutable.RegisterLazySingleton(() => new BlameToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<IClipboardService>()!,
            Locator.Current.GetService<INotificationService>()!,
            change =>
            {
                IToolNavigationService toolNavigationService = Locator.Current.GetService<IToolNavigationService>()!;
                return long.TryParse(change, out long changeId)
                    ? toolNavigationService.OpenSubmittedChangeByIdAsync(changeId)
                    : toolNavigationService.OpenSubmittedChangeAsync(change);
            }),
            typeof(BlameToolViewModel));
        Locator.CurrentMutable.RegisterLazySingleton(() => new ChangeDetailsToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<ISwarmService>()!,
            Locator.Current.GetService<B4U.State.AppState>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            Locator.Current.GetService<IToolNavigationService>()!),
            typeof(ChangeDetailsToolViewModel));
        SplatRegistrations.RegisterLazySingleton<ProgressQueueViewModel>();
        SplatRegistrations.RegisterLazySingleton<ResolveToolViewModel>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new CodeReviewToolViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<ICodeReviewService>()!,
            Locator.Current.GetService<ISwarmService>()!,
            Locator.Current.GetService<IDiffCoordinatorService>()!,
            Locator.Current.GetService<IDiffToolProvider>()!,
            Locator.Current.GetService<IUserCacheService>()!,
            Locator.Current.GetService<IToolNavigationService>()!,
            Locator.Current.GetService<IDialogService>()!),
            typeof(CodeReviewToolViewModel));
        Locator.CurrentMutable.RegisterLazySingleton(() => new ToolCatalogService(
            Locator.Current.GetService<NavToolViewModel>()!,
            Locator.Current.GetService<BookmarkToolViewModel>()!,
            Locator.Current.GetService<PendingViewModel>()!,
            Locator.Current.GetService<UsersToolViewModel>()!,
            Locator.Current.GetService<StreamsToolViewModel>()!,
            Locator.Current.GetService<LabelsToolViewModel>()!,
            Locator.Current.GetService<WorkspacesToolViewModel>()!,
            Locator.Current.GetService<SearchToolViewModel>()!,
            Locator.Current.GetService<HistoryToolViewModel>()!,
            Locator.Current.GetService<ResolveToolViewModel>()!,
            Locator.Current.GetService<CommandLogViewModel>()!,
            Locator.Current.GetService<DiffToolViewModel>()!,
            Locator.Current.GetService<BlameToolViewModel>()!,
            Locator.Current.GetService<ChangeDetailsToolViewModel>()!,
            Locator.Current.GetService<CodeReviewToolViewModel>()!,
            Locator.Current.GetService<MergeCopyToolViewModel>()!,
            Locator.Current.GetService<RevisionGraphToolViewModel>()!,
            Locator.Current.GetService<TimeLapseToolViewModel>()!),
            typeof(IToolCatalogService));
        Locator.CurrentMutable.RegisterLazySingleton(() => new DockFactory(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<IToolCatalogService>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            Locator.Current.GetService<DiffToolViewModel>()!,
            Locator.Current.GetService<BlameToolViewModel>()!,
            Locator.Current.GetService<ChangeDetailsToolViewModel>()!,
            Locator.Current.GetService<CodeReviewToolViewModel>()!,
            Locator.Current.GetService<PendingViewModel>()!), typeof(DockFactory));
        SplatRegistrations.RegisterLazySingleton<ChangeGroupsViewModel>();
        SplatRegistrations.RegisterLazySingleton<ToolSwitcherViewModel>();
        SplatRegistrations.RegisterLazySingleton<LayoutSidebarViewModel>();
        SplatRegistrations.RegisterLazySingleton<ToolSidebarViewModel>();
        SplatRegistrations.RegisterLazySingleton<MainWindowViewModel>();
    }
}
