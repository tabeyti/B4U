using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using B4U.Configuration;
using B4U.Models;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Tools;

/// <summary>
/// Service for managing user bookmarks to depot files, folders, and changelists.
/// </summary>
public class BookmarkService : IBookmarkService
{
    private readonly ILogger _logger;
    private readonly UserSettings _userSettings;
    private readonly ConnectionManager _connectionManager;

    public event EventHandler<Bookmark>? BookmarkAdded;
    public event EventHandler<Bookmark>? BookmarkRemoved;
    public event EventHandler<Bookmark>? BookmarkUpdated;

    public BookmarkService(
        ILogger logger,
        UserSettings userSettings,
        ConnectionManager connectionManager)
    {
        _logger = logger;
        _userSettings = userSettings;
        _connectionManager = connectionManager;
    }

    public IReadOnlyList<Bookmark> GetBookmarksForCurrentConnection()
    {
        ConnectionKey? currentKey = GetCurrentConnectionKey();
        if (currentKey == null)
        {
            return [];
        }

        return _userSettings.Bookmarks
            .Where(b => MatchesConnection(b.ConnectionKey, currentKey))
            .ToList();
    }

    public IReadOnlyList<Bookmark> GetAllBookmarks()
    {
        return _userSettings.Bookmarks.ToList();
    }

    public Bookmark AddFileBookmark(string depotPath, string? name = null)
    {
        return AddBookmark(BookmarkType.File, depotPath, name ?? Path.GetFileName(depotPath));
    }

    public Bookmark AddFolderBookmark(string depotPath, string? name = null)
    {
        string folderName = depotPath.TrimEnd('/').Split('/').LastOrDefault() ?? depotPath;
        return AddBookmark(BookmarkType.Folder, depotPath, name ?? folderName);
    }

    public Bookmark AddChangelistBookmark(string changeNumber, string? name = null)
    {
        return AddBookmark(BookmarkType.Changelist, changeNumber, name ?? $"Change {changeNumber}");
    }

    public bool RemoveBookmark(string bookmarkId)
    {
        Bookmark? bookmark = _userSettings.Bookmarks.FirstOrDefault(b => b.Id == bookmarkId);
        if (bookmark == null)
        {
            return false;
        }

        _userSettings.Bookmarks.Remove(bookmark);
        _userSettings.Save();

        _logger.Debug("Removed bookmark {BookmarkId}: {BookmarkName}", bookmarkId, bookmark.Name);
        BookmarkRemoved?.Invoke(this, bookmark);

        return true;
    }

    public bool UpdateBookmark(string bookmarkId, string? name = null, string? description = null)
    {
        Bookmark? bookmark = _userSettings.Bookmarks.FirstOrDefault(b => b.Id == bookmarkId);
        if (bookmark == null)
        {
            return false;
        }

        if (name != null)
        {
            bookmark.Name = name;
        }

        if (description != null)
        {
            bookmark.Description = description;
        }

        _userSettings.Save();

        _logger.Debug("Updated bookmark {BookmarkId}: {BookmarkName}", bookmarkId, bookmark.Name);
        BookmarkUpdated?.Invoke(this, bookmark);

        return true;
    }

    public bool BookmarkExists(string path, BookmarkType type)
    {
        ConnectionKey? currentKey = GetCurrentConnectionKey();
        if (currentKey == null)
        {
            return false;
        }

        return _userSettings.Bookmarks.Any(b =>
            b.Type == type &&
            string.Equals(b.Path, path, StringComparison.OrdinalIgnoreCase) &&
            MatchesConnection(b.ConnectionKey, currentKey));
    }

    public Bookmark? GetBookmark(string bookmarkId)
    {
        return _userSettings.Bookmarks.FirstOrDefault(b => b.Id == bookmarkId);
    }

    private Bookmark AddBookmark(BookmarkType type, string path, string name)
    {
        ConnectionKey? currentKey = GetCurrentConnectionKey();
        if (currentKey == null)
        {
            throw new InvalidOperationException("No active connection. Cannot create bookmark.");
        }

        var bookmark = new Bookmark
        {
            Type = type,
            Path = path,
            Name = name,
            ConnectionKey = currentKey,
            CreatedUtc = DateTime.UtcNow
        };

        _userSettings.Bookmarks.Add(bookmark);
        _userSettings.Save();

        _logger.Debug("Added {Type} bookmark: {Name} -> {Path}", type, name, path);
        BookmarkAdded?.Invoke(this, bookmark);

        return bookmark;
    }

    private ConnectionKey? GetCurrentConnectionKey()
    {
        var conn = _connectionManager.ActiveConnection;
        if (conn == null)
        {
            return null;
        }

        return new ConnectionKey
        {
            Server = conn.Port ?? string.Empty,
            User = conn.User ?? string.Empty,
            Client = conn.Client ?? string.Empty
        };
    }

    private static bool MatchesConnection(ConnectionKey a, ConnectionKey b)
    {
        return string.Equals(a.Server, b.Server, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(a.User, b.User, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(a.Client, b.Client, StringComparison.OrdinalIgnoreCase);
    }
}
