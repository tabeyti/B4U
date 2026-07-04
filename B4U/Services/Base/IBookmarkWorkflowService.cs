using System;
using System.Threading.Tasks;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Handles bookmark creation flows with user feedback.
/// </summary>
public interface IBookmarkWorkflowService
{
    /// <summary>
    /// Raised when a bookmark is added, removed, or updated.
    /// </summary>
    event EventHandler<Bookmark>? BookmarkChanged;

    /// <summary>
    /// Adds a file bookmark for the specified depot path.
    /// </summary>
    Task AddFileBookmarkAsync(string depotPath);

    /// <summary>
    /// Adds a folder bookmark for the specified depot path.
    /// </summary>
    Task AddFolderBookmarkAsync(string depotPath);

    /// <summary>
    /// Adds a changelist bookmark for the specified change number.
    /// </summary>
    Task AddChangelistBookmarkAsync(string changeNumber);

    /// <summary>
    /// Checks whether the specified changelist is bookmarked for the current connection.
    /// </summary>
    bool ChangelistBookmarkExists(string changeNumber);

    /// <summary>
    /// Adds or removes a changelist bookmark for the specified change number.
    /// </summary>
    Task ToggleChangelistBookmarkAsync(string changeNumber);
}
