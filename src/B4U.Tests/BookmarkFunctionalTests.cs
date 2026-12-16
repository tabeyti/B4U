using System.Text.Json;
using B4U.Configuration;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Tools;
using B4U.State;
using B4U.ViewModels;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class BookmarkFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_BOOKMARK_TEST";

    [Fact]
    public async Task LiveTargets_CanBeBookmarkedReloadedAndRemoved()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file was found under the current client root.");
            return;
        }

        FileLogRecord? fileLog = await service.FileLogAsync(
            trackedFile.Value.depotPath,
            maxNumRevisions: 1,
            TestContext.Current.CancellationToken);
        if (fileLog == null || fileLog.Changes.Count == 0)
        {
            Console.WriteLine($"SKIP: '{trackedFile.Value.depotPath}' has no submitted changelist for bookmark validation.");
            return;
        }

        string settingsPath = Path.Combine(Path.GetTempPath(), $"b4u-bookmarks-{Guid.NewGuid():N}.json");
        try
        {
            using BookmarkServiceContext firstContext = CreateBookmarkService(environment, settingsPath);
            BookmarkService firstService = firstContext.Service;

            Bookmark fileBookmark = firstService.AddFileBookmark(trackedFile.Value.depotPath, "Functional file");
            Bookmark folderBookmark = firstService.AddFolderBookmark(GetDepotDirectory(trackedFile.Value.depotPath), "Functional folder");
            Bookmark changelistBookmark = firstService.AddChangelistBookmark(fileLog.Changes[0].ToString(), "Functional changelist");

            using BookmarkServiceContext reloadContext = CreateBookmarkService(environment, settingsPath);
            IReadOnlyList<Bookmark> reloadedBookmarks = reloadContext.Service.GetBookmarksForCurrentConnection();

            Assert.Contains(reloadedBookmarks, bookmark => MatchesBookmark(bookmark, fileBookmark, BookmarkType.File, trackedFile.Value.depotPath));
            Assert.Contains(reloadedBookmarks, bookmark => MatchesBookmark(bookmark, folderBookmark, BookmarkType.Folder, GetDepotDirectory(trackedFile.Value.depotPath)));
            Assert.Contains(reloadedBookmarks, bookmark => MatchesBookmark(bookmark, changelistBookmark, BookmarkType.Changelist, fileLog.Changes[0].ToString()));

            using BookmarkServiceContext removalContext = CreateBookmarkService(environment, settingsPath);
            BookmarkService removalService = removalContext.Service;
            Assert.True(removalService.RemoveBookmark(fileBookmark.Id));
            Assert.True(removalService.RemoveBookmark(folderBookmark.Id));
            Assert.True(removalService.RemoveBookmark(changelistBookmark.Id));

            using BookmarkServiceContext afterRemovalContext = CreateBookmarkService(environment, settingsPath);
            IReadOnlyList<Bookmark> afterRemoval = afterRemovalContext.Service.GetBookmarksForCurrentConnection();

            Assert.DoesNotContain(afterRemoval, bookmark => bookmark.Id == fileBookmark.Id);
            Assert.DoesNotContain(afterRemoval, bookmark => bookmark.Id == folderBookmark.Id);
            Assert.DoesNotContain(afterRemoval, bookmark => bookmark.Id == changelistBookmark.Id);
        }
        finally
        {
            if (File.Exists(settingsPath))
            {
                File.Delete(settingsPath);
            }
        }
    }

    private static BookmarkServiceContext CreateBookmarkService(FunctionalTestEnvironment environment, string settingsPath)
    {
        UserSettings settings = LoadUserSettings(settingsPath);
        PerforceService service = environment.CreateService(environment.AdminUser, environment.AdminClient, environment.Password);
        var connectionManager = new ConnectionManager(Serilog.Log.Logger, new AppState(), service, settings);
        var connection = new ConnectionInfo(
            "Functional bookmark connection",
            environment.Port,
            environment.AdminUser,
            environment.AdminClient,
            environment.Password);

        connectionManager.AvailableConnections.Add(connection);
        connectionManager.ActiveConnection = connection;

        return new BookmarkServiceContext(new BookmarkService(Serilog.Log.Logger, settings, connectionManager), connectionManager);
    }

    private static UserSettings LoadUserSettings(string settingsPath)
    {
        var settings = new UserSettings(settingsPath);
        if (!File.Exists(settingsPath))
        {
            return settings;
        }

        BookmarkSettingsSnapshot? snapshot = JsonSerializer.Deserialize<BookmarkSettingsSnapshot>(
            File.ReadAllText(settingsPath),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (snapshot != null)
        {
            settings.Bookmarks = snapshot.Bookmarks ?? [];
        }

        return settings;
    }

    private static string GetDepotDirectory(string depotPath)
    {
        int slashIndex = depotPath.LastIndexOf('/');
        return slashIndex <= 1 ? depotPath : depotPath[..slashIndex];
    }

    private static bool MatchesBookmark(Bookmark bookmark, Bookmark expected, BookmarkType type, string path) =>
        bookmark.Id == expected.Id
        && bookmark.Type == type
        && string.Equals(bookmark.Path, path, StringComparison.OrdinalIgnoreCase);

    private sealed class BookmarkSettingsSnapshot
    {
        public List<Bookmark>? Bookmarks { get; set; }
    }

    private sealed class BookmarkServiceContext(BookmarkService service, ConnectionManager connectionManager) : IDisposable
    {
        public BookmarkService Service { get; } = service;

        public void Dispose()
        {
            connectionManager.Dispose();
        }
    }
}
