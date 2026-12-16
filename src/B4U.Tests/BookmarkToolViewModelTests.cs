using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using B4U.Configuration;
using B4U.Models;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.Tests.Stubs;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using ReactiveUI;
using Serilog;

namespace B4U.Tests;

public sealed class BookmarkToolViewModelTests
{
    [AvaloniaFact]
    public void HasBookmarks_ReflectsInitialBookmarks()
    {
        var service = new FakeBookmarkService();
        service.Items.Add(CreateBookmark("initial"));

        BookmarkToolViewModel viewModel = CreateViewModel(service);

        Assert.True(viewModel.HasBookmarks);
    }

    [AvaloniaFact]
    public async Task HasBookmarks_UpdatesWhenBookmarksAreAddedAndRemoved()
    {
        var service = new FakeBookmarkService();
        BookmarkToolViewModel viewModel = CreateViewModel(service);

        Assert.False(viewModel.HasBookmarks);

        Bookmark bookmark = service.Add(CreateBookmark("dynamic"));
        await WaitForAsync(() => viewModel.HasBookmarks);

        service.Remove(bookmark.Id);
        await WaitForAsync(() => !viewModel.HasBookmarks);
    }

    [AvaloniaFact]
    public async Task OpenBookmarkFromFlyout_ForFile_ShowsBookmarkInNavigator()
    {
        var service = new FakeBookmarkService();
        var navigation = new RecordingToolNavigationService();
        BookmarkToolViewModel viewModel = CreateViewModel(service, navigation);
        Bookmark bookmark = CreateBookmark("file");

        await viewModel.OpenBookmarkFromFlyout(bookmark);

        Assert.Equal("//depot/file.txt", navigation.LastNavigatorPath);
        Assert.Null(navigation.LastSubmittedChange);
    }

    [AvaloniaFact]
    public async Task OpenBookmarkFromFlyout_ForChangelist_OpensChangeDetails()
    {
        var service = new FakeBookmarkService();
        var navigation = new RecordingToolNavigationService();
        BookmarkToolViewModel viewModel = CreateViewModel(service, navigation);
        Bookmark bookmark = new()
        {
            Id = "change",
            Name = "Change 12345",
            Path = "12345",
            Type = BookmarkType.Changelist
        };

        await viewModel.OpenBookmarkFromFlyout(bookmark);

        Assert.Equal("12345", navigation.LastSubmittedChange);
        Assert.Null(navigation.LastNavigatorPath);
    }

    [AvaloniaFact]
    public async Task ConnectionSwitch_ResetsSelectionAndKeepsBookmarksVisible()
    {
        var service = new FakeBookmarkService();
        service.Items.Add(CreateBookmark("switch"));

        (BookmarkToolViewModel viewModel, ConnectionManager connectionManager) = CreateViewModelWithConnectionManager(service);

        connectionManager.ActiveConnection = new ConnectionInfo("First", "ssl:server:1666", "alice", "ws-a", password: null);
        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => { }, Avalonia.Threading.DispatcherPriority.Background);
        Assert.Single(viewModel.AllBookmarks);

        viewModel.SelectedBookmark = viewModel.AllBookmarks[0];

        connectionManager.ActiveConnection = new ConnectionInfo("Other", "ssl:server:1666", "alice", "ws-b", password: null);

        await WaitForAsync(() => viewModel.SelectedBookmark == null && viewModel.AllBookmarks.Count == 1);

        Assert.Null(viewModel.SelectedBookmark);
        Assert.True(viewModel.HasBookmarks);
    }

    private static BookmarkToolViewModel CreateViewModel(
        FakeBookmarkService bookmarkService,
        IToolNavigationService? toolNavigationService = null)
    {
        return CreateViewModelWithConnectionManager(bookmarkService, toolNavigationService).ViewModel;
    }

    private static (BookmarkToolViewModel ViewModel, ConnectionManager ConnectionManager) CreateViewModelWithConnectionManager(
        FakeBookmarkService bookmarkService,
        IToolNavigationService? toolNavigationService = null)
    {
        ILogger logger = new LoggerConfiguration().CreateLogger();
        var appState = new AppState();
        var perforceService = new StubPerforceService();
        var settings = new UserSettings(Path.Combine(Path.GetTempPath(), $"b4u-bookmark-test-{Guid.NewGuid():N}.json"));
        var connectionManager = new ConnectionManager(logger, appState, perforceService, settings);

        BookmarkToolViewModel viewModel = new(
            logger,
            bookmarkService,
            new NullNotificationService(),
            new NullClipboardService(),
            connectionManager,
            new NullFileOpenService(),
            toolNavigationService ?? new NullToolNavigationService(),
            new NullPathResolutionService(),
            null!);

        return (viewModel, connectionManager);
    }

    private static Bookmark CreateBookmark(string id)
    {
        return new Bookmark
        {
            Id = id,
            Name = id,
            Path = $"//depot/{id}.txt",
            Type = BookmarkType.File
        };
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(20);
        }

        Assert.True(condition());
    }

    private sealed class FakeBookmarkService : IBookmarkService
    {
        public event EventHandler<Bookmark>? BookmarkAdded;
        public event EventHandler<Bookmark>? BookmarkRemoved;
        public event EventHandler<Bookmark>? BookmarkUpdated;

        public List<Bookmark> Items { get; } = [];

        public IReadOnlyList<Bookmark> GetBookmarksForCurrentConnection() => [.. Items];

        public IReadOnlyList<Bookmark> GetAllBookmarks() => [.. Items];

        public Bookmark AddFileBookmark(string depotPath, string? name = null) =>
            Add(new Bookmark { Path = depotPath, Name = name ?? depotPath, Type = BookmarkType.File });

        public Bookmark AddFolderBookmark(string depotPath, string? name = null) =>
            Add(new Bookmark { Path = depotPath, Name = name ?? depotPath, Type = BookmarkType.Folder });

        public Bookmark AddChangelistBookmark(string changeNumber, string? name = null) =>
            Add(new Bookmark { Path = changeNumber, Name = name ?? changeNumber, Type = BookmarkType.Changelist });

        public Bookmark Add(Bookmark bookmark)
        {
            Items.Add(bookmark);
            BookmarkAdded?.Invoke(this, bookmark);
            return bookmark;
        }

        public bool RemoveBookmark(string bookmarkId) => Remove(bookmarkId);

        public bool Remove(string bookmarkId)
        {
            Bookmark? bookmark = Items.Find(item => item.Id == bookmarkId);
            if (bookmark == null)
            {
                return false;
            }

            Items.Remove(bookmark);
            BookmarkRemoved?.Invoke(this, bookmark);
            return true;
        }

        public bool UpdateBookmark(string bookmarkId, string? name = null, string? description = null)
        {
            Bookmark? bookmark = Items.Find(item => item.Id == bookmarkId);
            if (bookmark == null)
            {
                return false;
            }

            bookmark.Name = name ?? bookmark.Name;
            bookmark.Description = description ?? bookmark.Description;
            BookmarkUpdated?.Invoke(this, bookmark);
            return true;
        }

        public bool BookmarkExists(string path, BookmarkType type) =>
            Items.Exists(item => item.Type == type && string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase));

        public Bookmark? GetBookmark(string bookmarkId) => Items.Find(item => item.Id == bookmarkId);
    }

    private sealed class NullNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public Interaction<Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }

    private sealed class NullClipboardService : IClipboardService
    {
        public Task<bool> SetTextAsync(string text) => Task.FromResult(true);
    }

    private sealed class NullFileOpenService : IFileOpenService
    {
        public void QueueDepotFileOpen(FStatRecord? fileRecord)
        {
        }

        public Task OpenFileInEditorAsync(string depotFile, bool isLocal = false) => Task.CompletedTask;
        public Task OpenLocalPathInEditorAsync(string localPath) => Task.CompletedTask;
        public Task OpenFolderInExplorerAsync(string localPath) => Task.CompletedTask;
    }

    private sealed class NullToolNavigationService : IToolNavigationService
    {
        public Task ShowInNavigatorAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInHistoryAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInRevisionGraphAsync(string depotFile) => Task.CompletedTask;
        public Task ShowUserInHistoryAsync(string user) => Task.CompletedTask;
        public Task ShowUserInWorkspacesAsync(string user) => Task.CompletedTask;
        public Task ShowUserInUsersAsync(string user) => Task.CompletedTask;
        public Task ShowWorkspaceDetailsAsync(string workspace) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(string changeNumber, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(ChangeRecord changeRecord, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeByIdAsync(long changeId) => Task.CompletedTask;
        public Task ShowBlameAsync(BlameRequest request) => Task.CompletedTask;
        public Task ShowInSwarmAsync(string depotPath) => Task.CompletedTask;
        public Task OpenReviewAsync(int reviewId) => Task.CompletedTask;
    }

    private sealed class RecordingToolNavigationService : IToolNavigationService
    {
        public string? LastNavigatorPath { get; private set; }
        public string? LastSubmittedChange { get; private set; }

        public Task ShowInNavigatorAsync(string depotFile)
        {
            LastNavigatorPath = depotFile;
            return Task.CompletedTask;
        }

        public Task OpenSubmittedChangeAsync(string changeNumber, bool bindToSingleInstance = false)
        {
            LastSubmittedChange = changeNumber;
            return Task.CompletedTask;
        }

        public Task ShowInHistoryAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInRevisionGraphAsync(string depotFile) => Task.CompletedTask;
        public Task ShowUserInHistoryAsync(string user) => Task.CompletedTask;
        public Task ShowUserInWorkspacesAsync(string user) => Task.CompletedTask;
        public Task ShowUserInUsersAsync(string user) => Task.CompletedTask;
        public Task ShowWorkspaceDetailsAsync(string workspace) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(ChangeRecord changeRecord, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeByIdAsync(long changeId) => Task.CompletedTask;
        public Task ShowBlameAsync(BlameRequest request) => Task.CompletedTask;
        public Task ShowInSwarmAsync(string depotPath) => Task.CompletedTask;
        public Task OpenReviewAsync(int reviewId) => Task.CompletedTask;
    }

    private sealed class NullPathResolutionService : IPathResolutionService
    {
        public Task<IReadOnlyList<string>> GetLocalPathsAsync(IReadOnlyList<string> depotPaths) =>
            Task.FromResult<IReadOnlyList<string>>([]);

        public Task<IReadOnlyList<string>> GetDepotPathsAsync(IReadOnlyList<string> localPaths) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }
}
