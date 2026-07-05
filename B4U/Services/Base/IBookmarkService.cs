using B4U.Models;
using System;
using System.Collections.Generic;

namespace B4U.Services.Base;

/// <summary>
/// Service for managing user bookmarks to depot files, folders, and changelists.
/// </summary>
public interface IBookmarkService
{
    /// <summary>
    /// Event raised when a bookmark is added.
    /// </summary>
    event EventHandler<Bookmark>? BookmarkAdded;

    /// <summary>
    /// Event raised when a bookmark is removed.
    /// </summary>
    event EventHandler<Bookmark>? BookmarkRemoved;

    /// <summary>
    /// Event raised when a bookmark is updated.
    /// </summary>
    event EventHandler<Bookmark>? BookmarkUpdated;

    /// <summary>
    /// Gets all bookmarks for the current connection scope.
    /// </summary>
    IReadOnlyList<Bookmark> GetBookmarksForCurrentConnection();

    /// <summary>
    /// Gets all bookmarks across all saved connection scopes.
    /// </summary>
    IReadOnlyList<Bookmark> GetAllBookmarks();

    /// <summary>
    /// Adds a new file bookmark.
    /// </summary>
    /// <param name="depotPath">The depot path of the file.</param>
    /// <param name="name">Optional display name. If null, uses the file name.</param>
    /// <returns>The created bookmark.</returns>
    Bookmark AddFileBookmark(string depotPath, string? name = null);

    /// <summary>
    /// Adds a new folder bookmark.
    /// </summary>
    /// <param name="depotPath">The depot path of the folder.</param>
    /// <param name="name">Optional display name. If null, uses the folder name.</param>
    /// <returns>The created bookmark.</returns>
    Bookmark AddFolderBookmark(string depotPath, string? name = null);

    /// <summary>
    /// Adds a new changelist bookmark.
    /// </summary>
    /// <param name="changeNumber">The changelist number.</param>
    /// <param name="name">Optional display name. If null, uses "Change {number}".</param>
    /// <returns>The created bookmark.</returns>
    Bookmark AddChangelistBookmark(string changeNumber, string? name = null);

    /// <summary>
    /// Removes a bookmark by its ID.
    /// </summary>
    /// <param name="bookmarkId">The bookmark ID to remove.</param>
    /// <returns>True if the bookmark was found and removed.</returns>
    bool RemoveBookmark(string bookmarkId);

    /// <summary>
    /// Updates an existing bookmark's name and/or description.
    /// </summary>
    /// <param name="bookmarkId">The bookmark ID to update.</param>
    /// <param name="name">New name, or null to keep existing.</param>
    /// <param name="description">New description, or null to keep existing.</param>
    /// <returns>True if the bookmark was found and updated.</returns>
    bool UpdateBookmark(string bookmarkId, string? name = null, string? description = null);

    /// <summary>
    /// Checks if a bookmark already exists for the given path/change and type.
    /// </summary>
    bool BookmarkExists(string path, BookmarkType type);

    /// <summary>
    /// Gets a bookmark by its ID.
    /// </summary>
    Bookmark? GetBookmark(string bookmarkId);
}
