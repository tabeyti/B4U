using System;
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
        SplatRegistrations.RegisterLazySingleton<IDepotPathSuggestionService, DepotPathSuggestionService>();
        SplatRegistrations.RegisterLazySingleton<NavToolViewModel>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new PathBarViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<B4U.State.AppState>()!,
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            Locator.Current.GetService<NavToolViewModel>()!,
            () => Locator.Current.GetService<DockFactory>()!,
            Locator.Current.GetService<IDepotPathSuggestionService>()!),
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
        SplatRegistrations.RegisterLazySingleton<MergeCopyOperationViewModel>();
        SplatRegistrations.RegisterLazySingleton<MergeCopyToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<OpenedFilesGridViewModel>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new ShelvedFilesGridViewModel(
            Locator.Current.GetService<B4U.Configuration.UserSettings>()!,
            Locator.Current.GetService<IFileOpenService>()!,
            () => Locator.Current.GetService<IFileContextMenuCommandRelay>()),
            typeof(ShelvedFilesGridViewModel));
        SplatRegistrations.RegisterLazySingleton<PendingChangeDetailsViewModel>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new PendingViewModel(
            Locator.Current.GetService<Serilog.ILogger>()!,
            Locator.Current.GetService<PerforceService>()!,
            Locator.Current.GetService<INotificationService>()!,
            Locator.Current.GetService<ISwarmService>()!,
            Locator.Current.GetService<IDialogService>()!,
            Locator.Current.GetService<IUserCacheService>()!,
            Locator.Current.GetService<PendingChangeDetailsViewModel>()!,
            Locator.Current.GetService<ChangeGroupsViewModel>()!,
            Locator.Current.GetService<IFileOperationService>()!,
            Locator.Current.GetService<IChangeGroupService>()!,
            Locator.Current.GetService<IToolNavigationService>()!,
            Locator.Current.GetService<IPendingDataRefreshService>()!,
            Locator.Current.GetService<IPendingChangeRefreshService>()!,
            Locator.Current.GetService<IRefreshCoordinator>()!,
            Locator.Current.GetService<IToolPreferenceService>()),
            typeof(PendingViewModel));
        SplatRegistrations.RegisterLazySingleton<DiffToolViewModel>();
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
        SplatRegistrations.RegisterLazySingleton<ChangeDetailsToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<ProgressQueueViewModel>();
        SplatRegistrations.RegisterLazySingleton<ResolveToolViewModel>();
        SplatRegistrations.RegisterLazySingleton<CodeReviewToolViewModel>();
        Locator.CurrentMutable.RegisterLazySingleton(() => new ToolCatalogService(
            [
                CreateToolDefinition("Nav", () => Locator.Current.GetService<NavToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("Bookmarks", () => Locator.Current.GetService<BookmarkToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("Pending", () => Locator.Current.GetService<PendingViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("Users", () => Locator.Current.GetService<UsersToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("Streams", () => Locator.Current.GetService<StreamsToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("Labels", () => Locator.Current.GetService<LabelsToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("Workspaces", () => Locator.Current.GetService<WorkspacesToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("Search", () => Locator.Current.GetService<SearchToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("History", () => Locator.Current.GetService<HistoryToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("Resolve", () => Locator.Current.GetService<ResolveToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("CommandLog", () => Locator.Current.GetService<CommandLogViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("RevisionGraph", () => Locator.Current.GetService<RevisionGraphToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("TimeLapse", () => Locator.Current.GetService<TimeLapseToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
                CreateToolDefinition("Diff", () => Locator.Current.GetService<DiffToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.SecondaryToolDockId),
                CreateToolDefinition("Blame", () => Locator.Current.GetService<BlameToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.SecondaryToolDockId),
                CreateToolDefinition("ChangeDetails", () => Locator.Current.GetService<ChangeDetailsToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.SecondaryToolDockId),
                CreateToolDefinition("CodeReview", () => Locator.Current.GetService<CodeReviewToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.SecondaryToolDockId),
                CreateToolDefinition("MergeCopy", () => Locator.Current.GetService<MergeCopyToolViewModel>()!, showInSidebar: true, includeInDefaultLayout: true, ToolCatalogService.PrimaryToolDockId),
            ]),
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
        SplatRegistrations.RegisterLazySingleton<IToolPaletteService, ToolPaletteService>();
        SplatRegistrations.RegisterLazySingleton<ToolPaletteViewModel>();
        SplatRegistrations.RegisterLazySingleton<GoToSpecViewModel>();
        SplatRegistrations.RegisterLazySingleton<LayoutSidebarViewModel>();
        SplatRegistrations.RegisterLazySingleton<ToolSidebarViewModel>();
        SplatRegistrations.RegisterLazySingleton<MainWindowViewModel>();
    }

    private static B4U.Models.DockableToolDefinition CreateToolDefinition(
        string toolId,
        Func<ToolViewModelBase> toolFactory,
        bool showInSidebar,
        bool includeInDefaultLayout,
        string defaultDockId) =>
        new(
            toolId,
            () =>
            {
                ToolViewModelBase tool = toolFactory();
                tool.Id = toolId;
                return tool;
            },
            showInSidebar,
            includeInDefaultLayout,
            defaultDockId);
}
