using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using Avalonia.Threading;
using B4U.Common;
using B4U.Models;
using B4U.Services;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Dockable tool for managing user bookmarks to depot files, folders, and changelists.
/// </summary>
public partial class BookmarkToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly IBookmarkService _bookmarkService;
    private readonly INotificationService _notificationService;
    private readonly IClipboardService _clipboardService;
    private readonly ConnectionManager _connectionManager;
    private readonly IFileOpenService _fileOpenService;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly IPathResolutionService _pathResolutionService;
    private readonly IFileContextMenuCommandRelay _commandRelay;

    /// <summary>
    /// All bookmarks for the current connection.
    /// </summary>
    public ObservableCollection<Bookmark> AllBookmarks { get; } = [];

    /// <summary>
    /// Filtered bookmarks bound to the TreeDataGrid.
    /// </summary>
    public ObservableCollection<Bookmark> VisibleBookmarks { get; } = [];

    /// <summary>
    /// Data source for grid rendering.
    /// </summary>
    public FlatTreeDataGridSource<Bookmark> BookmarkSource { get; }

    [Reactive] private Bookmark? _selectedBookmark;
    [Reactive] private string _textFilter = string.Empty;
    [Reactive] private string _resultTotals = "0 / 0";
    [Reactive] private bool _hasBookmarks;

    public BookmarkToolViewModel(
        ILogger logger,
        IBookmarkService bookmarkService,
        INotificationService notificationService,
        IClipboardService clipboardService,
        ConnectionManager connectionManager,
        IFileOpenService fileOpenService,
        IToolNavigationService toolNavigationService,
        IPathResolutionService pathResolutionService,
        IFileContextMenuCommandRelay commandRelay)
    {
        _logger = logger;
        _bookmarkService = bookmarkService;
        _notificationService = notificationService;
        _clipboardService = clipboardService;
        _connectionManager = connectionManager;
        _fileOpenService = fileOpenService;
        _toolNavigationService = toolNavigationService;
        _pathResolutionService = pathResolutionService;
        _commandRelay = commandRelay;
        IconKey = AppIconKeys.ToolBookmark;
        Id = Title = "Bookmarks";

        BookmarkSource = new FlatTreeDataGridSource<Bookmark>(VisibleBookmarks)
        {
            Columns =
            {
                new TemplateColumn<Bookmark>(
                    "Type",
                    "BookmarkTypeCell",
                    width: new GridLength(50),
                    options: new TemplateColumnOptions<Bookmark>
                    {
                        CompareAscending = (x, y) => x?.Type.CompareTo(y?.Type) ?? 0,
                        CompareDescending = (x, y) => y?.Type.CompareTo(x?.Type) ?? 0
                    }),
                new TextColumn<Bookmark, string>(
                    "Name",
                    x => x.Name,
                    width: new GridLength(1.5, GridUnitType.Star),
                    options: new TextColumnOptions<Bookmark>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Name, y?.Name),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Name, x?.Name)
                    }),
                new TextColumn<Bookmark, string>(
                    "Path",
                    x => x.DisplayPath,
                    width: new GridLength(2.5, GridUnitType.Star),
                    options: new TextColumnOptions<Bookmark>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Path, y?.Path),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Path, x?.Path)
                    }),
                new TextColumn<Bookmark, string>(
                    "Created",
                    x => x.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                    width: new GridLength(140),
                    options: new TextColumnOptions<Bookmark>
                    {
                        CompareAscending = (x, y) => (x?.CreatedUtc ?? DateTime.MinValue).CompareTo(y?.CreatedUtc ?? DateTime.MinValue),
                        CompareDescending = (x, y) => (y?.CreatedUtc ?? DateTime.MinValue).CompareTo(x?.CreatedUtc ?? DateTime.MinValue)
                    })
            }
        };

        BookmarkSource.RowSelection!.SingleSelect = true;
        BookmarkSource.RowSelection.SelectionChanged += OnSelectionChanged;
        AllBookmarks.CollectionChanged += (_, _) => UpdateHasBookmarks();

        this.WhenAnyValue(vm => vm.TextFilter)
            .Throttle(TimeSpan.FromMilliseconds(200))
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => ApplyFilter());

        this.WhenAnyValue(vm => vm.VisibleBookmarks.Count, vm => vm.AllBookmarks.Count,
                (visible, total) => $"{visible} / {total}")
            .BindTo(this, vm => vm.ResultTotals);

        _connectionManager.WhenAnyValue(cm => cm.ActiveConnection)
            .Skip(1)
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => ResetForConnectionChange());

        _bookmarkService.BookmarkAdded += OnBookmarkAdded;
        _bookmarkService.BookmarkRemoved += OnBookmarkRemoved;
        _bookmarkService.BookmarkUpdated += OnBookmarkUpdated;

        RefreshBookmarks();
    }

    #region Commands

    /// <summary>
    /// Opens the selected bookmark based on its type.
    /// </summary>
    [ReactiveCommand]
    public Task OpenSelectedBookmark()
    {
        if (null == SelectedBookmark) return Task.CompletedTask;
        return OpenBookmark(SelectedBookmark);
    }

    
    [ReactiveCommand]
    public async Task OpenBookmark(Bookmark bookmark)
    {
        try
        {
            switch (bookmark.Type)
            {
                case BookmarkType.File:
                    await _fileOpenService.OpenFileInEditorAsync(bookmark.Path, isLocal: false);
                    break;

                case BookmarkType.Folder:
                    await OpenFolderInExplorerAsync(bookmark.Path);
                    break;

                case BookmarkType.Changelist:
                    await _toolNavigationService.OpenSubmittedChangeAsync(bookmark.Path);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open bookmark {BookmarkId}", bookmark.Id);
            await _notificationService.NotifyError(ex, "Failed to open bookmark");
        }
    }

    /// <summary>
    /// Applies the main-window bookmark flyout default behavior.
    /// </summary>
    [ReactiveCommand]
    public async Task OpenBookmarkFromFlyout(Bookmark bookmark)
    {
        if (bookmark.Type == BookmarkType.Changelist)
        {
            await _toolNavigationService.OpenSubmittedChangeAsync(bookmark.Path);
            return;
        }

        await ShowBookmarkInNav(bookmark);
    }

    /// <summary>
    /// Shows the selected bookmark in the Navigator tool.
    /// </summary>
    [ReactiveCommand]
    private Task ShowSelectedBookmarkInNav()
    {
        if (SelectedBookmark == null) return Task.CompletedTask;
        return ShowBookmarkInNav(SelectedBookmark);
    }

    [ReactiveCommand]
    private async Task ShowBookmarkInNav(Bookmark bookmark)
    {
        if (bookmark.Type == BookmarkType.Changelist)
        {
            await _notificationService.NotifyWarning("Changelists cannot be shown in Navigator", "Bookmark");
            return;
        }

        await _toolNavigationService.ShowInNavigatorAsync(bookmark.Path);
    }

    /// <summary>
    /// Checks out the selected file or folder bookmark.
    /// </summary>
    [ReactiveCommand]
    private Task CheckoutSelectedBookmark()
    {
        return SelectedBookmark == null
            ? Task.CompletedTask
            : CheckoutBookmark(SelectedBookmark);
    }

    /// <summary>
    /// Shows the selected file bookmark in Pending view if it's checked out.
    /// </summary>
    [ReactiveCommand]
    private async Task ShowInPending()
    {
        if (SelectedBookmark == null || SelectedBookmark.Type != BookmarkType.File)
        {
            await _notificationService.NotifyWarning("Only file bookmarks can be shown in Pending", "Bookmark");
            return;
        }

        await _notificationService.NotifyInfo("Show in Pending not yet implemented", "Bookmark");
    }

    /// <summary>
    /// Deletes the selected bookmark.
    /// </summary>
    [ReactiveCommand]
    private async Task DeleteBookmark()
    {
        if (SelectedBookmark == null) return;

        bool removed = _bookmarkService.RemoveBookmark(SelectedBookmark.Id);
        if (removed)
        {
            await _notificationService.NotifySuccess(string.Empty, $"Removed bookmark: {SelectedBookmark.Name}");
        }
    }

    /// <summary>
    /// Copies the bookmark path to clipboard.
    /// </summary>
    [ReactiveCommand]
    private async Task CopyPath()
    {
        if (SelectedBookmark == null) return;

        bool copied = await _clipboardService.SetTextAsync(SelectedBookmark.Path);
        if (copied)
        {
            await _notificationService.NotifySuccess(string.Empty, "Path copied to clipboard");
        }
    }

    /// <summary>
    /// Refreshes the bookmark list from the service.
    /// </summary>
    [ReactiveCommand]
    private void Refresh()
    {
        RefreshBookmarks();
    }

    #endregion

    #region Event Handlers

    private void OnBookmarkAdded(object? sender, Bookmark bookmark)
    {
        Dispatcher.UIThread.Post(() =>
        {
            AllBookmarks.Insert(0, bookmark);
            ApplyFilter();
        });
    }

    private void OnBookmarkRemoved(object? sender, Bookmark bookmark)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Bookmark? existing = AllBookmarks.FirstOrDefault(b => b.Id == bookmark.Id);
            if (existing != null)
            {
                AllBookmarks.Remove(existing);
                ApplyFilter();
            }
        });
    }

    private void OnBookmarkUpdated(object? sender, Bookmark bookmark)
    {
        Dispatcher.UIThread.Post(() =>
        {
            int index = -1;
            for (int i = 0; i < AllBookmarks.Count; i++)
            {
                if (AllBookmarks[i].Id == bookmark.Id)
                {
                    index = i;
                    break;
                }
            }

            if (index >= 0)
            {
                AllBookmarks.RemoveAt(index);
                AllBookmarks.Insert(index, bookmark);
                ApplyFilter();
            }
        });
    }

    private void OnSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<Bookmark> args)
    {
        SelectedBookmark = BookmarkSource.RowSelection?.SelectedItem;
    }

    #endregion

    #region Private Methods

    private void RefreshBookmarks()
    {
        AllBookmarks.Clear();

        foreach (Bookmark bookmark in _bookmarkService.GetBookmarksForCurrentConnection())
        {
            AllBookmarks.Add(bookmark);
        }

        UpdateHasBookmarks();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        string filter = TextFilter?.Trim() ?? string.Empty;
        bool hasFilter = !string.IsNullOrWhiteSpace(filter);

        VisibleBookmarks.Clear();
        foreach (Bookmark bookmark in AllBookmarks)
        {
            if (hasFilter && !PassesFilter(bookmark, filter))
            {
                continue;
            }

            VisibleBookmarks.Add(bookmark);
        }
    }

    private static bool PassesFilter(Bookmark bookmark, string filter)
    {
        return bookmark.Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
               bookmark.Path.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
               bookmark.Description.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private void UpdateHasBookmarks()
    {
        HasBookmarks = AllBookmarks.Count > 0;
    }

    /// <summary>
    /// Checks out a file or folder bookmark.
    /// </summary>
    [ReactiveCommand]
    public async Task CheckoutBookmark(Bookmark bookmark)
    {
        if (bookmark.Type == BookmarkType.Changelist)
        {
            await _notificationService.NotifyWarning("Changelist bookmarks cannot be checked out.", "Checkout Bookmark");
            return;
        }

        string? selectedChangeId = _commandRelay.GetSelectedPendingChangeId();
        string? targetChangeId = await _commandRelay.PickPendingChangelistAsync(
            "Checkout Bookmark",
            "Checkout",
            selectedChangeId);

        if (string.IsNullOrWhiteSpace(targetChangeId))
        {
            return;
        }

        string checkoutPath = bookmark.Type == BookmarkType.Folder
            ? ToRecursiveDepotPath(bookmark.Path)
            : bookmark.Path;
        CommandResult result = await _commandRelay.CheckoutFilesAsync([checkoutPath], targetChangeId);
        await _commandRelay.ApplyRefreshPlanAsync(result.Refresh);

        if (!result.Success)
        {
            await _notificationService.NotifyWarning(result.Message ?? "Checkout failed.", "Checkout Bookmark");
        }
    }

    private static string ToRecursiveDepotPath(string depotPath)
    {
        return depotPath.EndsWith("/...", StringComparison.Ordinal)
            ? depotPath
            : $"{depotPath.TrimEnd('/')}/...";
    }

    private async Task OpenFolderInExplorerAsync(string depotPath)
    {
        try
        {
            var localPaths = await _pathResolutionService.GetLocalPathsAsync([depotPath]);
            if (localPaths.Count == 0)
            {
                await _notificationService.NotifyWarning($"Could not resolve local path for: {depotPath}", "Bookmark");
                return;
            }

            string localPath = localPaths[0];
            if (System.IO.Directory.Exists(localPath))
            {
                B4U.Core.Common.Util.OpenFolder(localPath);
            }
            else
            {
                await _notificationService.NotifyWarning($"Local folder does not exist: {localPath}", "Bookmark");
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open folder in explorer: {DepotPath}", depotPath);
            await _notificationService.NotifyError(ex, "Failed to open folder");
        }
    }

    /// <summary>
    /// Resets the tool state when connection changes.
    /// </summary>
    public void ResetForConnectionChange()
    {
        SelectedBookmark = null;
        RefreshBookmarks();
    }

    #endregion
}
