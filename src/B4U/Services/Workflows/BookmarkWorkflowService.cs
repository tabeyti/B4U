using System;
using System.Linq;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Workflows;

/// <summary>
/// Handles bookmark creation flows with user feedback.
/// </summary>
public class BookmarkWorkflowService : IBookmarkWorkflowService
{
    private readonly ILogger _logger;
    private readonly IBookmarkService _bookmarkService;
    private readonly INotificationService _notificationService;

    public event EventHandler<Bookmark>? BookmarkChanged;

    /// <summary>
    /// Initializes a new instance of the <see cref="BookmarkWorkflowService"/> class.
    /// </summary>
    public BookmarkWorkflowService(
        ILogger logger,
        IBookmarkService bookmarkService,
        INotificationService notificationService)
    {
        _logger = logger;
        _bookmarkService = bookmarkService;
        _notificationService = notificationService;
        _bookmarkService.BookmarkAdded += OnBookmarkChanged;
        _bookmarkService.BookmarkRemoved += OnBookmarkChanged;
        _bookmarkService.BookmarkUpdated += OnBookmarkChanged;
    }

    /// <inheritdoc />
    public async Task AddFileBookmarkAsync(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            await _notificationService.NotifyWarning("No file path specified", "Bookmark");
            return;
        }

        try
        {
            if (_bookmarkService.BookmarkExists(depotPath, BookmarkType.File))
            {
                await _notificationService.NotifyInfo("Bookmark already exists for this file", "Bookmark");
                return;
            }

            var bookmark = _bookmarkService.AddFileBookmark(depotPath);
            await _notificationService.NotifySuccess(string.Empty, $"Bookmarked: {bookmark.Name}");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to add file bookmark for {DepotPath}", depotPath);
            await _notificationService.NotifyError(ex, "Failed to add bookmark");
        }
    }

    /// <inheritdoc />
    public async Task AddFolderBookmarkAsync(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            await _notificationService.NotifyWarning("No folder path specified", "Bookmark");
            return;
        }

        try
        {
            if (_bookmarkService.BookmarkExists(depotPath, BookmarkType.Folder))
            {
                await _notificationService.NotifyInfo("Bookmark already exists for this folder", "Bookmark");
                return;
            }

            var bookmark = _bookmarkService.AddFolderBookmark(depotPath);
            await _notificationService.NotifySuccess(string.Empty, $"Bookmarked: {bookmark.Name}");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to add folder bookmark for {DepotPath}", depotPath);
            await _notificationService.NotifyError(ex, "Failed to add bookmark");
        }
    }

    /// <inheritdoc />
    public async Task AddChangelistBookmarkAsync(string changeNumber)
    {
        if (string.IsNullOrWhiteSpace(changeNumber))
        {
            await _notificationService.NotifyWarning("No changelist specified", "Bookmark");
            return;
        }

        try
        {
            if (_bookmarkService.BookmarkExists(changeNumber, BookmarkType.Changelist))
            {
                await _notificationService.NotifyInfo("Bookmark already exists for this changelist", "Bookmark");
                return;
            }

            var bookmark = _bookmarkService.AddChangelistBookmark(changeNumber);
            await _notificationService.NotifySuccess(string.Empty, $"Bookmarked: {bookmark.Name}");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to add changelist bookmark for {ChangeNumber}", changeNumber);
            await _notificationService.NotifyError(ex, "Failed to add bookmark");
        }
    }

    /// <inheritdoc />
    public bool ChangelistBookmarkExists(string changeNumber)
    {
        return !string.IsNullOrWhiteSpace(changeNumber)
            && _bookmarkService.BookmarkExists(changeNumber, BookmarkType.Changelist);
    }

    /// <inheritdoc />
    public async Task ToggleChangelistBookmarkAsync(string changeNumber)
    {
        if (string.IsNullOrWhiteSpace(changeNumber))
        {
            await _notificationService.NotifyWarning("No changelist specified", "Bookmark");
            return;
        }

        try
        {
            Bookmark? existing = _bookmarkService.GetBookmarksForCurrentConnection()
                .FirstOrDefault(bookmark =>
                    bookmark.Type == BookmarkType.Changelist &&
                    string.Equals(bookmark.Path, changeNumber, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                if (_bookmarkService.RemoveBookmark(existing.Id))
                {
                    await _notificationService.NotifySuccess(string.Empty, $"Removed bookmark: Change {changeNumber}");
                }
                return;
            }

            await AddChangelistBookmarkAsync(changeNumber);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to toggle changelist bookmark for {ChangeNumber}", changeNumber);
            await _notificationService.NotifyError(ex, "Failed to update bookmark");
        }
    }

    private void OnBookmarkChanged(object? sender, Bookmark bookmark)
    {
        BookmarkChanged?.Invoke(this, bookmark);
    }
}
