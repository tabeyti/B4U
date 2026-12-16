using B4U.Configuration;
using B4U.Models;
using B4U.Services;
using B4U.Services.Tools;
using B4U.State;
using B4U.Tests.Stubs;
using B4U.ViewModels;
using Serilog;

namespace B4U.Tests;

public sealed class BookmarkServiceTests
{
    [Fact]
    public void Bookmarks_AreScopedToServerAndUser_NotClient()
    {
        string settingsPath = Path.Combine(Path.GetTempPath(), $"b4u-bookmark-service-{Guid.NewGuid():N}.json");
        try
        {
            UserSettings settings = new(settingsPath);
            var perforceService = new StubPerforceService();
            var connectionManager = new ConnectionManager(new LoggerConfiguration().CreateLogger(), new AppState(), perforceService, settings);
            var bookmarkService = new BookmarkService(Log.Logger, settings, connectionManager);

            ConnectionInfo clientA = new("Client A", "ssl:perforce:1666", "alice", "ws-a", password: null);
            connectionManager.ActiveConnection = clientA;

            Bookmark bookmark = bookmarkService.AddFileBookmark("//depot/main/readme.txt", "Readme");

            ConnectionInfo clientB = new("Client B", "ssl:perforce:1666", "alice", "ws-b", password: null);
            connectionManager.ActiveConnection = clientB;

            IReadOnlyList<Bookmark> sameUserDifferentClient = bookmarkService.GetBookmarksForCurrentConnection();
            Assert.Contains(sameUserDifferentClient, item => item.Id == bookmark.Id);

            ConnectionInfo differentUser = new("Client C", "ssl:perforce:1666", "bob", "ws-c", password: null);
            connectionManager.ActiveConnection = differentUser;

            IReadOnlyList<Bookmark> differentUserBookmarks = bookmarkService.GetBookmarksForCurrentConnection();
            Assert.DoesNotContain(differentUserBookmarks, item => item.Id == bookmark.Id);
        }
        finally
        {
            if (File.Exists(settingsPath))
            {
                File.Delete(settingsPath);
            }
        }
    }
}
