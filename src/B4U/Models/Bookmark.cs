using System;
using System.Text.Json.Serialization;
using B4U.Common;

namespace B4U.Models;

/// <summary>
/// Type of bookmark indicating what kind of item is bookmarked.
/// </summary>
public enum BookmarkType
{
    /// <summary>
    /// A file in the depot.
    /// </summary>
    File,

    /// <summary>
    /// A folder/directory in the depot.
    /// </summary>
    Folder,

    /// <summary>
    /// A submitted changelist.
    /// </summary>
    Changelist
}

/// <summary>
/// Represents a user-created bookmark to a depot file, folder, or changelist.
/// </summary>
public class Bookmark
{
    /// <summary>
    /// Unique identifier for this bookmark.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// User-provided name/label for the bookmark.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Type of the bookmarked item.
    /// </summary>
    public BookmarkType Type { get; set; }

    /// <summary>
    /// The depot path for File/Folder bookmarks, or the change number for Changelist bookmarks.
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    /// Connection key identifying which P4 connection and user this bookmark belongs to.
    /// </summary>
    public ConnectionKey ConnectionKey { get; set; } = new();

    /// <summary>
    /// Optional description or notes for the bookmark.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// When the bookmark was created.
    /// </summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Display icon key based on bookmark type.
    /// </summary>
    [JsonIgnore]
    public string IconKey => Type switch
    {
        BookmarkType.File => AppIconKeys.EntityFileOutline,
        BookmarkType.Folder => AppIconKeys.EntityFolderOutline,
        BookmarkType.Changelist => AppIconKeys.EntityCommit,
        _ => AppIconKeys.EntityBookmarkOutline
    };

    /// <summary>
    /// Display text showing the path or change number.
    /// </summary>
    [JsonIgnore]
    public string DisplayPath => Type == BookmarkType.Changelist ? $"Change {Path}" : Path;
}
