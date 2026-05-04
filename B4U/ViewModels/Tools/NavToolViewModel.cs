using Avalonia.Controls;
using System;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using Avalonia.Threading;
using DynamicData;
using B4U.Common;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;

namespace B4U.ViewModels.Tools;

public partial class NavToolViewModel : ToolViewModelBase
{
    private const int MaxConcurrentStatusRefreshes = 4;
    private const int MaxConcurrentBranchRefreshes = 4;

    // Depot tree
    [JsonIgnore]
    public ObservableCollection<NavTreeItemViewModel> DepotRootItems { get; } = [];

    [JsonIgnore]
    public HierarchicalTreeDataGridSource<NavTreeItemViewModel> DepotItemsSource { get; set; } = null!;

    // Workspace tree
    [JsonIgnore]
    public ObservableCollection<WorkspacesTreeItemViewModel> WorkspaceRootItems { get; } = [];

    [JsonIgnore]
    public HierarchicalTreeDataGridSource<WorkspacesTreeItemViewModel> WorkspaceItemsSource { get; set; } = null!;

    // Legacy property for backward compatibility - points to depot tree
    [JsonIgnore]
    public ObservableCollection<NavTreeItemViewModel> RootItems => DepotRootItems;

    [JsonIgnore]
    public HierarchicalTreeDataGridSource<NavTreeItemViewModel> ItemsSource => DepotItemsSource;

    [JsonIgnore]
    public AppState AppState { get; }

    /// <summary>
    /// Current navigation view mode (Depot or Workspace).
    /// </summary>
    [Reactive] private NavViewMode _selectedNavMode = NavViewMode.Depot;

    /// <summary>
    /// Available navigation modes for the SelectionList.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<NavViewMode> NavModes { get; } = [NavViewMode.Depot, NavViewMode.Workspace];

    /// <summary>
    /// Whether the depot tree is currently visible.
    /// </summary>
    [JsonIgnore]
    public bool IsDepotMode => SelectedNavMode == NavViewMode.Depot;

    /// <summary>
    /// Whether the workspace tree is currently visible.
    /// </summary>
    [JsonIgnore]
    public bool IsWorkspaceMode => SelectedNavMode == NavViewMode.Workspace;

    /// <summary>
    /// The workspace root path from the current connection.
    /// </summary>
    [Reactive] private string _workspaceRoot = string.Empty;

    /// <summary>
    /// Last selected local path in the workspace tree (for cross-selection sync).
    /// </summary>
    private string? _lastSelectedWorkspacePath;

    /// <summary>
    /// Last selected depot path in the depot tree (for cross-selection sync).
    /// </summary>
    private string? _lastSelectedDepotPath;

    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;

    private int _suppressPathSyncCount;
    private int _suppressExternalDepotPathNavigationCount;
    private bool _isSwitchingModes;
    private int _refreshVersion;
    private bool _shouldScrollToSelectionOnRefresh;

    internal Func<Task<IReadOnlyList<DepotRecord>>>? LoadDepotsOverride { get; set; }
    internal Func<Task>? RefreshDepotTreeOverride { get; set; }
    internal Func<Task>? RefreshWorkspaceTreeOverride { get; set; }
    internal Func<string, Task>? RestoreDepotSelectionOverride { get; set; }
    internal Func<string, Task>? RestoreWorkspaceSelectionOverride { get; set; }
    internal Func<string, Task<IReadOnlyList<FStatRecord>>>? RefreshFileStatusFstatOverride { get; set; }
    internal Func<string, bool, Task>? NavigateToPathOverride { get; set; }

    public NavToolViewModel(
        ILogger logger,
        PerforceService perforceService,
        INotificationService notificationService,
        AppState appState)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        AppState = appState;
        IconKey = AppIconKeys.ToolNav;
        Id = Title = "Nav";

        AppState.WhenAnyValue(app => app.CurrentDepotPath).Skip(1).Subscribe(path =>
        {
            // Navigate to the specified path if it exists (only in depot mode)
            if (SelectedNavMode == NavViewMode.Depot
                && Volatile.Read(ref _suppressExternalDepotPathNavigationCount) == 0)
            {
                Dispatcher.UIThread.Post(
                    () => _ = NavigateToPathAsync(path),
                    DeferredDispatchPriority);
            }
        });

        // Subscribe to nav mode changes for cross-selection sync
        this.WhenAnyValue(vm => vm.SelectedNavMode)
            .Skip(1)
            .Subscribe(mode =>
            {
                Dispatcher.UIThread.Post(
                    () => _ = OnNavModeChangedAsync(mode),
                    DeferredDispatchPriority);
            });

        this.WhenAnyValue(vm => vm.IsActive, vm => vm.IsSelected, (a, s) => a || s)
            .DistinctUntilChanged()
            .Where(isVisible => isVisible)
            .Subscribe(__ =>
            {
                // When tool becomes visible, scroll to restore selection
                _shouldScrollToSelectionOnRefresh = true;
                Dispatcher.UIThread.Post(
                    () => _ = RefreshCurrentViewAsync(),
                    DeferredDispatchPriority);
            });

        // Subscribe to UserInfo changes to initialize workspace tree when ClientRoot becomes available
        AppState.WhenAnyValue(app => app.UserInfo)
            .Where(info => !string.IsNullOrWhiteSpace(info?.ClientRoot))
            .Take(1)
            .Subscribe(__ =>
            {
                Dispatcher.UIThread.Post(
                    () => _ = InitializeWorkspaceTreeAsync(),
                    DeferredDispatchPriority);
            });

        CreateDepotTreeHierarchy();
        CreateWorkspaceTreeHierarchy();
    }

    public async Task Initialize()
    {
        await InitializeDepotTreeAsync();
        await InitializeWorkspaceTreeAsync();
    }

    private async Task RefreshCurrentViewAsync()
    {
        try
        {
            IsLoading = true;
            int refreshVersion = Interlocked.Increment(ref _refreshVersion);
            bool shouldScroll = _shouldScrollToSelectionOnRefresh;
            _shouldScrollToSelectionOnRefresh = false;

            if (SelectedNavMode == NavViewMode.Depot)
            {
                string selectedPath = AppState.CurrentDepotPath;
                if (RefreshDepotTreeOverride != null)
                {
                    await RefreshDepotTreeOverride();
                }
                else
                {
                    await RefreshDepotTreeInPlaceAsync();
                }

                // Only scroll to selection on specific triggers (mode switch, path bar, explicit nav selection)
                if (shouldScroll
                    && refreshVersion == Volatile.Read(ref _refreshVersion)
                    && !string.IsNullOrWhiteSpace(selectedPath)
                    && SelectedNavMode == NavViewMode.Depot)
                {
                    // Override is for testing purposes
                    await (RestoreDepotSelectionOverride?.Invoke(selectedPath) ?? NavigateToPathAsync(selectedPath));
                }
            }
            else
            {
                string selectedPath = AppState.CurrentLocalPath;
                if (RefreshWorkspaceTreeOverride != null)
                {
                    await RefreshWorkspaceTreeOverride();
                }
                else
                {
                    await RefreshWorkspaceTreeInPlaceAsync();
                }

                // Only scroll to selection on specific triggers (mode switch, path bar, explicit nav selection)
                if (shouldScroll
                    && refreshVersion == Volatile.Read(ref _refreshVersion)
                    && !string.IsNullOrWhiteSpace(selectedPath)
                    && SelectedNavMode == NavViewMode.Workspace)
                {
                    // Override is for testing purposes
                    await (RestoreWorkspaceSelectionOverride?.Invoke(selectedPath) ?? NavigateToWorkspacePathAsync(selectedPath));
                }
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    [ReactiveCommand]
    private async Task Refresh()
    {
        await RefreshCurrentViewAsync();
    }

    private async Task RefreshDepotTreeInPlaceAsync()
    {
        IReadOnlyList<DepotRecord> depots = await (LoadDepotsOverride?.Invoke() ?? _perforceService.DepotsAsync());
        ReconcileDepotRootItems(depots);

        List<NavTreeItemViewModel> expandedRoots = DepotRootItems
            .Where(item => item.HasLoadedChildren && item.IsExpanded)
            .ToList();

        foreach (NavTreeItemViewModel[] batch in expandedRoots.Chunk(MaxConcurrentBranchRefreshes))
        {
            await Task.WhenAll(batch.Select(rootItem => rootItem.RefreshLoadedChildrenAsync()));
        }
    }

    internal IDisposable SuppressExternalDepotPathNavigation()
    {
        Interlocked.Increment(ref _suppressExternalDepotPathNavigationCount);
        return new ExternalDepotPathNavigationSuppression(this);
    }

    private async Task RefreshWorkspaceTreeInPlaceAsync()
    {
        string clientRoot = AppState.UserInfo.ClientRoot;
        if (string.IsNullOrWhiteSpace(clientRoot) || !Directory.Exists(clientRoot))
        {
            return;
        }

        ReconcileWorkspaceRoot(clientRoot);
        foreach (WorkspacesTreeItemViewModel rootItem in WorkspaceRootItems.Where(item => item.HasLoadedChildren && item.IsExpanded).ToList())
        {
            await rootItem.RefreshLoadedChildrenAsync();
        }
    }

    private void ReconcileDepotRootItems(IReadOnlyList<DepotRecord> depots)
    {
        Dictionary<string, NavTreeItemViewModel> existingByPath = DepotRootItems
            .Where(item => !string.IsNullOrWhiteSpace(item.Path))
            .ToDictionary(item => item.Path, StringComparer.OrdinalIgnoreCase);
        HashSet<string> incomingPaths = new(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < depots.Count; index++)
        {
            DepotRecord incoming = depots[index];
            string path = $"//{incoming.Name}";
            incomingPaths.Add(path);
            if (existingByPath.TryGetValue(path, out NavTreeItemViewModel? existing))
            {
                existing.UpdateFrom(incoming);
                int currentIndex = DepotRootItems.IndexOf(existing);
                if (currentIndex >= 0 && currentIndex != index)
                {
                    DepotRootItems.Move(currentIndex, index);
                }
            }
            else
            {
                DepotRootItems.Insert(index, new NavTreeItemViewModel(incoming, _perforceService));
            }
        }

        for (int index = DepotRootItems.Count - 1; index >= 0; index--)
        {
            if (!incomingPaths.Contains(DepotRootItems[index].Path))
            {
                DepotRootItems.RemoveAt(index);
            }
        }
    }

    private void ReconcileWorkspaceRoot(string clientRoot)
    {
        if (WorkspaceRootItems.Count == 0)
        {
            WorkspaceRootItems.Add(new WorkspacesTreeItemViewModel(clientRoot, _perforceService));
            return;
        }

        WorkspacesTreeItemViewModel rootItem = WorkspaceRootItems[0];
        if (!string.Equals(rootItem.LocalPath, clientRoot, StringComparison.OrdinalIgnoreCase))
        {
            WorkspaceRootItems.Clear();
            WorkspaceRootItems.Add(new WorkspacesTreeItemViewModel(clientRoot, _perforceService));
            return;
        }

        rootItem.UpdateFrom(new DirectoryInfo(clientRoot), isRoot: true);
    }

    private async Task InitializeDepotTreeAsync()
    {
        try
        {
            IReadOnlyList<DepotRecord> depots = await (LoadDepotsOverride?.Invoke() ?? _perforceService.DepotsAsync());
            if (depots is not null)
            {
                ReconcileDepotRootItems(depots);
                // Initial sorting by path/name column
                DepotItemsSource.SortBy(DepotItemsSource.Columns[0], System.ComponentModel.ListSortDirection.Ascending);
            }
        }
        catch (Exception ex)
        {
            await _notificationService.NotifyError("Failed to load depot tree", ex.Message);
        }
    }

    private async Task InitializeWorkspaceTreeAsync()
    {
        try
        {
            string clientRoot = AppState.UserInfo.ClientRoot;
            if (string.IsNullOrWhiteSpace(clientRoot) || !Directory.Exists(clientRoot))
            {
                _logger.Warning("Workspace root not available or does not exist: {ClientRoot}", clientRoot);
                return;
            }

            WorkspaceRoot = clientRoot;

            ReconcileWorkspaceRoot(clientRoot);

            // Initial sorting by path/name column
            WorkspaceItemsSource.SortBy(WorkspaceItemsSource.Columns[0], System.ComponentModel.ListSortDirection.Ascending);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to initialize workspace tree");
            await _notificationService.NotifyError("Failed to load workspace tree", ex.Message);
        }
    }

    private void CreateDepotTreeHierarchy()
    {
        DepotItemsSource = new HierarchicalTreeDataGridSource<NavTreeItemViewModel>(DepotRootItems)
        {
            Columns =
            {
                new HierarchicalExpanderColumn<NavTreeItemViewModel>(
                    new TemplateColumn<NavTreeItemViewModel>(
                        "Name",
                        "DepotNameCell",
                        "DepotNameCell",
                        new GridLength(1, GridUnitType.Star),
                        new TemplateColumnOptions<NavTreeItemViewModel>
                        {
                            CompareAscending = NavTreeItemViewModel.SortAscending(vm => vm.Name),
                            CompareDescending = NavTreeItemViewModel.SortDescending(vm => vm.Name),
                            IsTextSearchEnabled = true,
                            BeginEditGestures = BeginEditGestures.None,
                            TextSearchValueSelector = vm => vm.Name
                        }),
                    vm => vm.Children,
                    vm => vm.IsDirectory,
                    vm => vm.IsExpanded),
                new TemplateColumn<NavTreeItemViewModel>(
                    "",
                    "CheckoutStatusCell",
                    null,
                    new GridLength(24, GridUnitType.Pixel),
                    new TemplateColumnOptions<NavTreeItemViewModel>
                    {
                        CanUserResizeColumn = false,
                        CanUserSortColumn = false
                    }),
                new TextColumn<NavTreeItemViewModel, string>(
                    "Type",
                    vm => vm.Type),
                new TemplateColumn<NavTreeItemViewModel>(
                    "Size",
                    "DepotSizeCell",
                    "DepotSizeCell",
                    new GridLength(1, GridUnitType.Star),
                    new TemplateColumnOptions<NavTreeItemViewModel>()
                    {
                        CompareAscending = NavTreeItemViewModel.SortAscending(x => x.Size),
                        CompareDescending = NavTreeItemViewModel.SortDescending(x => x.Size),
                    }),
                new TemplateColumn<NavTreeItemViewModel>(
                    "Modified",
                    "DepotModifiedCell",
                    "DepotModifiedCell",
                    new GridLength(1, GridUnitType.Star),
                    new TemplateColumnOptions<NavTreeItemViewModel>()
                    {
                        CompareAscending = NavTreeItemViewModel.SortAscending(x => x.ModTime),
                        CompareDescending = NavTreeItemViewModel.SortDescending(x => x.ModTime),
                    })
            }
        };
        DepotItemsSource.RowSelection!.SelectionChanged += OnDepotRowSelectionChanged;
    }

    private void CreateWorkspaceTreeHierarchy()
    {
        WorkspaceItemsSource = new HierarchicalTreeDataGridSource<WorkspacesTreeItemViewModel>(WorkspaceRootItems)
        {
            Columns =
            {
                new HierarchicalExpanderColumn<WorkspacesTreeItemViewModel>(
                    new TemplateColumn<WorkspacesTreeItemViewModel>(
                        "Name",
                        "WorkspaceNameCell",
                        "WorkspaceNameCell",
                        new GridLength(1, GridUnitType.Star),
                        new TemplateColumnOptions<WorkspacesTreeItemViewModel>
                        {
                            CompareAscending = WorkspacesTreeItemViewModel.SortAscending(vm => vm.Name),
                            CompareDescending = WorkspacesTreeItemViewModel.SortDescending(vm => vm.Name),
                            IsTextSearchEnabled = true,
                            BeginEditGestures = BeginEditGestures.None,
                            TextSearchValueSelector = vm => vm.Name
                        }),
                    vm => vm.Children,
                    vm => vm.IsDirectory,
                    vm => vm.IsExpanded),
                new TemplateColumn<WorkspacesTreeItemViewModel>(
                    "",
                    "WorkspaceStatusCell",
                    null,
                    new GridLength(48, GridUnitType.Pixel),
                    new TemplateColumnOptions<WorkspacesTreeItemViewModel>
                    {
                        CanUserResizeColumn = false,
                        CanUserSortColumn = false
                    }),
                new TemplateColumn<WorkspacesTreeItemViewModel>(
                    "Size",
                    "WorkspaceSizeCell",
                    "WorkspaceSizeCell",
                    new GridLength(1, GridUnitType.Star),
                    new TemplateColumnOptions<WorkspacesTreeItemViewModel>()
                    {
                        CompareAscending = WorkspacesTreeItemViewModel.SortAscending(x => x.Size),
                        CompareDescending = WorkspacesTreeItemViewModel.SortDescending(x => x.Size),
                    }),
                new TemplateColumn<WorkspacesTreeItemViewModel>(
                    "Modified",
                    "WorkspaceModifiedCell",
                    "WorkspaceModifiedCell",
                    new GridLength(1, GridUnitType.Star),
                    new TemplateColumnOptions<WorkspacesTreeItemViewModel>()
                    {
                        CompareAscending = WorkspacesTreeItemViewModel.SortAscending(x => x.ModTime),
                        CompareDescending = WorkspacesTreeItemViewModel.SortDescending(x => x.ModTime),
                    })
            }
        };
        WorkspaceItemsSource.RowSelection!.SelectionChanged += OnWorkspaceRowSelectionChanged;
    }

    private void OnDepotRowSelectionChanged(object? s, EventArgs e)
    {
        if (s is not TreeDataGridRowSelectionModel<NavTreeItemViewModel> source)
            return;

        if (source.SelectedItems is not IReadOnlyList<NavTreeItemViewModel> selectedItems || selectedItems.Count == 0)
            return;

        NavTreeItemViewModel? selectedItem = selectedItems[0];
        if (selectedItem == null)
            return;

        AppState.ActiveFileRecord = selectedItem.FstatRecord;
        _lastSelectedDepotPath = selectedItem.Path;

        if (_suppressPathSyncCount > 0 || _isSwitchingModes)
        {
            return;
        }

        AppState.CurrentDepotPath = selectedItem.Path;
    }

    private void OnWorkspaceRowSelectionChanged(object? s, EventArgs e)
    {
        if (s is not TreeDataGridRowSelectionModel<WorkspacesTreeItemViewModel> source)
            return;

        if (source.SelectedItems is not IReadOnlyList<WorkspacesTreeItemViewModel> selectedItems || selectedItems.Count == 0)
            return;

        WorkspacesTreeItemViewModel? selectedItem = selectedItems[0];
        if (selectedItem == null)
            return;

        _lastSelectedWorkspacePath = selectedItem.LocalPath;

        if (_suppressPathSyncCount > 0 || _isSwitchingModes)
        {
            return;
        }

        // Update AppState with the local path for path bar sync
        AppState.CurrentLocalPath = selectedItem.LocalPath;
    }

    /// <summary>
    /// Handles navigation mode changes and performs cross-selection sync.
    /// </summary>
    private async Task OnNavModeChangedAsync(NavViewMode newMode)
    {
        _isSwitchingModes = true;
        // Mode switches should scroll to the synced selection
        _shouldScrollToSelectionOnRefresh = true;
        try
        {
            if (newMode == NavViewMode.Depot && !string.IsNullOrEmpty(_lastSelectedWorkspacePath))
            {
                // Switching from Workspace to Depot; try to find corresponding depot path
                await SyncWorkspaceToDepotSelectionAsync(_lastSelectedWorkspacePath);
            }
            else if (newMode == NavViewMode.Workspace && !string.IsNullOrEmpty(_lastSelectedDepotPath))
            {
                // Switching from Depot to Workspace; try to find corresponding local path
                await SyncDepotToWorkspaceSelectionAsync(_lastSelectedDepotPath);
            }

            // Notify property changes for visibility bindings
            this.RaisePropertyChanged(nameof(IsDepotMode));
            this.RaisePropertyChanged(nameof(IsWorkspaceMode));
        }
        finally
        {
            _isSwitchingModes = false;
        }
    }

    /// <summary>
    /// When switching from Workspace to Depot, find and select the corresponding depot path.
    /// </summary>
    private async Task SyncWorkspaceToDepotSelectionAsync(string localPath)
    {
        try
        {
            var whereResult = await _perforceService.WhereAsync(localPath);
            if (whereResult != null && !whereResult.Unmap && !string.IsNullOrEmpty(whereResult.DepotFile))
            {
                await NavigateToPathAsync(whereResult.DepotFile);
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to sync workspace selection to depot: {LocalPath}", localPath);
        }
    }

    /// <summary>
    /// When switching from Depot to Workspace, find and select the corresponding local path.
    /// </summary>
    private async Task SyncDepotToWorkspaceSelectionAsync(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            return;
        }

        // TODO: There has to be a cleaner/nicer way of doing this. Shit like this is bloating the code-base.
        // Skip depot root paths (e.g., "//depot" or "//stream-name") - they can't be mapped to local paths
        // A valid mappable path should have at least 3 segments: //depot/something
        string trimmed = depotPath.TrimEnd('/');
        int slashCount = trimmed.Count(c => c == '/');
        if (slashCount < 3)
        {
            _logger.Debug("Skipping depot root path for workspace sync: {DepotPath}", depotPath);
            return;
        }

        try
        {
            var whereResult = await _perforceService.WhereAsync(depotPath);
            if (whereResult != null && !whereResult.Unmap && !string.IsNullOrEmpty(whereResult.Path))
            {
                await NavigateToWorkspacePathAsync(whereResult.Path);
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to sync depot selection to workspace: {DepotPath}", depotPath);
        }
    }

    /// <summary>
    /// Navigates to a local path in the workspace tree.
    /// Uses full path matching against LocalPath property of tree items.
    /// </summary>
    public async Task NavigateToWorkspacePathAsync(string localPath)
    {
        if (string.IsNullOrEmpty(localPath) || string.IsNullOrEmpty(WorkspaceRoot))
            return;

        try
        {
            // Normalize the path
            localPath = System.IO.Path.GetFullPath(localPath);

            // Ensure the path exists
            if (!File.Exists(localPath) && !Directory.Exists(localPath))
            {
                _logger.Warning("Local path does not exist: {Path}", localPath);
                return;
            }

            // Ensure path is under workspace root
            if (!localPath.StartsWith(WorkspaceRoot, StringComparison.OrdinalIgnoreCase))
            {
                _logger.Warning("Path is outside workspace root: {Path}", localPath);
                return;
            }

            // WorkspaceRootItems contains the workspace root folder itself
            if (WorkspaceRootItems.Count == 0)
                return;

            var rootItem = WorkspaceRootItems[0];
            var rootIndexPath = new IndexPath(0);

            // If the target is the workspace root itself
            if (localPath.Equals(WorkspaceRoot, StringComparison.OrdinalIgnoreCase) ||
                localPath.Equals(WorkspaceRoot.TrimEnd(System.IO.Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            {
                await SelectWorkspaceItemAsync(rootIndexPath);
                return;
            }

            // Expand the root item first
            var children = rootItem.Children;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                rootItem.IsExpanded = true;
                WorkspaceItemsSource.Expand(rootIndexPath);
            }, DispatcherPriority.Default);

            // Navigate by matching LocalPath directly
            await ExpandToWorkspacePathByLocalPathAsync(children, localPath, rootIndexPath);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error navigating to workspace path: {Path}", localPath);
        }
    }

    /// <summary>
    /// Recursively expands tree items by matching against LocalPath.
    /// </summary>
    private async Task<bool> ExpandToWorkspacePathByLocalPathAsync(
        ObservableCollection<WorkspacesTreeItemViewModel> items,
        string targetPath,
        IndexPath parentIndexPath)
    {
        WorkspacesTreeItemViewModel? matchingItem = null;
        int itemIndex = -1;

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            // Check if target path equals this item's path (exact match)
            if (targetPath.Equals(item.LocalPath, StringComparison.OrdinalIgnoreCase))
            {
                matchingItem = item;
                itemIndex = i;
                break;
            }
            // Check if this directory is on the path to our target
            if (item.IsDirectory &&
                targetPath.StartsWith(item.LocalPath + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                matchingItem = item;
                itemIndex = i;
                break;
            }
        }

        if (matchingItem == null || itemIndex == -1)
            return false;

        var currentIndexPath = new IndexPath(parentIndexPath.Append(itemIndex));

        // If this is the target, select it
        if (targetPath.Equals(matchingItem.LocalPath, StringComparison.OrdinalIgnoreCase))
        {
            await SelectWorkspaceItemAsync(currentIndexPath);
            return true;
        }

        // Otherwise, expand and continue
        if (matchingItem.IsDirectory && matchingItem.HasChildren)
        {
            var children = matchingItem.Children;

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                matchingItem.IsExpanded = true;
                WorkspaceItemsSource.Expand(currentIndexPath);
            }, DispatcherPriority.Default);

            return await ExpandToWorkspacePathByLocalPathAsync(children, targetPath, currentIndexPath);
        }

        return false;
    }

    /// <summary>
    /// Selects a workspace tree item at the given index path.
    /// </summary>
    private async Task SelectWorkspaceItemAsync(IndexPath indexPath)
    {
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var rowSelection = WorkspaceItemsSource.RowSelection;
            if (rowSelection != null)
            {
                _suppressPathSyncCount++;
                rowSelection.Clear();
                try
                {
                    rowSelection.Select(indexPath);
                }
                finally
                {
                    _suppressPathSyncCount--;
                }
            }
        });
    }

    /// <summary>
    /// Checks if the specified depot path exists using Perforce CLI
    /// </summary>
    /// <param name="path">The depot path to check</param>
    /// <returns>True if the path exists, false otherwise</returns>
    private async Task<bool> PathExistsAsync(string path)
    {
        try
        {
            // For directories, use DirsAsync to check if the directory exists
            if (path.EndsWith("/") || !Path.HasExtension(path))
            {
                var dirs = await _perforceService.DirsAsync([path]);
                return dirs.Any();
            }
            else
            {
                // For files, use FstatAsync to check if the file exists
                var files = await _perforceService.FstatAsync(path);
                return files.Any(f => f.DepotFile == path);
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error checking if path exists: {Path}", path);
            return false;
        }
    }

    /// <summary>
    /// Navigates to the specified path by recursively expanding tree items
    /// </summary>
    /// <param name="targetPath">The target depot path to navigate to</param>
    public async Task NavigateToPathAsync(string targetPath, bool verifyExists = true)
    {
        if (NavigateToPathOverride != null)
        {
            await NavigateToPathOverride(targetPath, verifyExists);
            return;
        }

        if (string.IsNullOrEmpty(targetPath))
            return;

        try
        {
            // First check if the path exists
            if (verifyExists && !await PathExistsAsync(targetPath))
            {
                _logger.Warning("Path does not exist: {Path}", targetPath);
                return;
            }

            // Split the path into segments for navigation
            var pathSegments = targetPath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (pathSegments.Length == 0)
                return;

            // Start navigation from root items
            await ExpandToPathRecursiveAsync(RootItems, pathSegments, 0, targetPath);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error navigating to path: {Path}", targetPath);
            await _notificationService.NotifyError("Navigation failed", $"Could not navigate to path: {targetPath}");
        }
    }

    /// <summary>
    /// Recursively expands tree items to reach the target path
    /// </summary>
    /// <param name="items">Current collection of tree items to search</param>
    /// <param name="pathSegments">Array of path segments</param>
    /// <param name="currentDepth">Current depth in the path hierarchy</param>
    /// <param name="targetPath">The full target path for final selection</param>
    /// <param name="parentIndexPath">The IndexPath of the parent item</param>
    private async Task<bool> ExpandToPathRecursiveAsync(
        ObservableCollection<NavTreeItemViewModel> items,
        string[] pathSegments,
        int currentDepth,
        string targetPath,
        IndexPath? parentIndexPath = null)
    {
        if (currentDepth >= pathSegments.Length)
            return false;

        var currentSegment = pathSegments[currentDepth];

        // Find the matching item in the current collection
        NavTreeItemViewModel? matchingItem = null;

        int itemIndex = -1;

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item.Name.Equals(currentSegment, StringComparison.OrdinalIgnoreCase) ||
                item.Path.EndsWith($"/{currentSegment}", StringComparison.OrdinalIgnoreCase))
            {
                matchingItem = item;
                itemIndex = i;
                break;
            }
        }

        if (matchingItem == null || itemIndex == -1)
            return false;

        // Create the current IndexPath by appending the current item index to the parent path
        var currentIndexPath = parentIndexPath != null
            ? new IndexPath(parentIndexPath.Append(itemIndex))
            : new IndexPath(itemIndex);

        // If this is the final segment, select the item
        if (currentDepth == pathSegments.Length - 1)
        {
            // Use Dispatcher to ensure UI operations happen on the UI thread
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                // Select the item in the TreeDataGrid using IndexPath
                var rowSelection = ItemsSource.RowSelection;
                if (rowSelection != null)
                {
                    _suppressPathSyncCount++;
                    rowSelection.Clear();
                    try
                    {
                        rowSelection.Select(currentIndexPath);
                    }
                    finally
                    {
                        _suppressPathSyncCount--;
                    }
                }
            });
            return true;
        }

        // If this is not the final segment, expand the item and continue recursively
        if (matchingItem.IsDirectory && matchingItem.HasChildren)
        {
            // First ensure children are loaded (they load synchronously in LoadChildrenAsync)
            var children = matchingItem.Children;

            // Use Dispatcher with Background priority to ensure the UI has time to process
            // the expansion before we continue with the next level
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                // Expand the item
                matchingItem.IsExpanded = true;

                // Explicitly tell the TreeDataGrid to expand this item using IndexPath
                ItemsSource.Expand(currentIndexPath);
            }, DispatcherPriority.Default);

            // Continue recursively with the children and the current IndexPath
            return await ExpandToPathRecursiveAsync(children, pathSegments, currentDepth + 1, targetPath, currentIndexPath);
        }

        return false;
    }

    /// <summary>
    /// Finds the IndexPath for a specific NavTreeItemViewModel in the tree
    /// </summary>
    /// <param name="targetItem">The item to find in the tree</param>
    /// <returns>The IndexPath if found, null otherwise</returns>
    public IndexPath? GetIndexPathForItem(NavTreeItemViewModel targetItem)
    {
        // Search in root items first
        for (int i = 0; i < RootItems.Count; i++)
        {
            if (RootItems[i].Path == targetItem.Path)
            {
                return new IndexPath(i);
            }
        }

        // If not found in root items, search recursively
        return FindItemRecursive(RootItems, targetItem, null);
    }

    /// <summary>
    /// Recursively searches for an item in the tree and builds its IndexPath
    /// </summary>
    /// <param name="items">Collection to search in</param>
    /// <param name="targetItem">Item to find</param>
    /// <param name="parentPath">Parent path accumulated so far</param>
    /// <returns>IndexPath if found, null otherwise</returns>
    private IndexPath? FindItemRecursive(
        ObservableCollection<NavTreeItemViewModel> items,
        NavTreeItemViewModel targetItem,
        IndexPath? parentPath)
    {
        // Check each item in the current collection
        for (int i = 0; i < items.Count; i++)
        {
            var currentItem = items[i];

            // Build the current path
            var currentPath = parentPath != null
                ? new IndexPath(parentPath.Append(i))
                : new IndexPath(i);

            if (currentItem.Path == targetItem.Path)
            {
                return currentPath;
            }

            if (currentItem.HasLoadedChildren && currentItem.Children.Count > 0)
            {
                var foundInChildren = FindItemRecursive(currentItem.Children, targetItem, currentPath);
                if (foundInChildren != null)
                {
                    return foundInChildren;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Refresh file statuses for the specified depot files after sync operations.
    /// Updates out-of-date and checked-out indicators for visible tree items.
    /// </summary>
    public async Task RefreshFileStatusesAsync(IReadOnlyList<string> depotFiles)
    {
        if (depotFiles.Count == 0)
        {
            return;
        }

        try
        {
            _logger.Debug("Refreshing file statuses for {Count} files after sync", depotFiles.Count);

            List<(NavTreeItemViewModel Item, string DepotFile)> refreshTargets = [];
            HashSet<string> seenPaths = new(StringComparer.OrdinalIgnoreCase);

            foreach (string depotFile in depotFiles)
            {
                if (!seenPaths.Add(depotFile))
                {
                    continue;
                }

                NavTreeItemViewModel? item = FindTreeItemByPath(depotFile);
                if (item == null)
                {
                    continue;
                }

                refreshTargets.Add((item, depotFile));
            }

            if (refreshTargets.Count == 0)
            {
                return;
            }

            _logger.Debug(
                "Refreshing nav file statuses with up to {MaxConcurrency} parallel fstat requests for {Count} visible files",
                MaxConcurrentStatusRefreshes,
                refreshTargets.Count);

            List<(NavTreeItemViewModel Item, FStatRecord? Record)> refreshResults = [];
            foreach ((NavTreeItemViewModel Item, string DepotFile)[] batch in refreshTargets.Chunk(MaxConcurrentStatusRefreshes))
            {
                (NavTreeItemViewModel Item, FStatRecord? Record)[] batchResults = await Task
                    .WhenAll(batch.Select(LoadStatusForRefreshAsync));

                refreshResults.AddRange(batchResults);
            }

            foreach ((NavTreeItemViewModel item, FStatRecord? fstat) in refreshResults)
            {
                if (fstat != null)
                {
                    // Update the observable properties that the UI binds to
                    item.IsOutOfDate = fstat.HaveRev > 0 && fstat.HaveRev < fstat.HeadRev;
                    item.IsCheckedOut = !string.IsNullOrEmpty(fstat.Action);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error refreshing file statuses after sync");
        }
    }

    private async Task<(NavTreeItemViewModel Item, FStatRecord? Record)> LoadStatusForRefreshAsync(
        (NavTreeItemViewModel Item, string DepotFile) refreshTarget)
    {
        IReadOnlyList<FStatRecord> statuses = RefreshFileStatusFstatOverride != null
            ? await RefreshFileStatusFstatOverride(refreshTarget.DepotFile).ConfigureAwait(false)
            : await _perforceService.FstatAsync(refreshTarget.DepotFile).ConfigureAwait(false);

        return (refreshTarget.Item, statuses.FirstOrDefault());
    }

    /// <summary>
    /// Refresh file statuses for workspace tree items matching the specified depot files.
    /// Updates checked-out, out-of-date, and needs-resolve indicators.
    /// </summary>
    public async Task RefreshWorkspaceFileStatusesAsync(IReadOnlyList<string> depotFiles)
    {
        if (depotFiles.Count == 0 || WorkspaceRootItems.Count == 0)
        {
            return;
        }

        try
        {
            _logger.Debug("Refreshing workspace file statuses for {Count} depot files", depotFiles.Count);

            List<(WorkspacesTreeItemViewModel Item, string DepotFile)> refreshTargets = [];
            HashSet<string> seenPaths = new(StringComparer.OrdinalIgnoreCase);

            foreach (string depotFile in depotFiles)
            {
                if (!seenPaths.Add(depotFile))
                {
                    continue;
                }

                WorkspacesTreeItemViewModel? item = FindWorkspaceItemByDepotPath(depotFile);
                if (item == null)
                {
                    continue;
                }

                refreshTargets.Add((item, depotFile));
            }

            if (refreshTargets.Count == 0)
            {
                return;
            }

            _logger.Debug("Refreshing {Count} workspace items", refreshTargets.Count);

            List<string> depotPaths = refreshTargets.Select(t => t.DepotFile).ToList();
            IReadOnlyList<FStatRecord> fstatRecords = await _perforceService.FstatAsync(depotPaths).ConfigureAwait(false);

            Dictionary<string, FStatRecord> fstatByDepotPath = fstatRecords
                .Where(r => !string.IsNullOrWhiteSpace(r.DepotFile))
                .ToDictionary(r => r.DepotFile, StringComparer.OrdinalIgnoreCase);

            foreach ((WorkspacesTreeItemViewModel item, string depotFile) in refreshTargets)
            {
                if (fstatByDepotPath.TryGetValue(depotFile, out FStatRecord? fstat))
                {
                    item.IsCheckedOut = !string.IsNullOrWhiteSpace(fstat.Action);
                    item.IsOutOfDate = fstat.HaveRev > 0 && fstat.HaveRev < fstat.HeadRev;
                    item.IsNeedsResolve = !string.IsNullOrWhiteSpace(fstat.Unresolved);
                }
                else
                {
                    // File no longer open - clear status
                    item.IsCheckedOut = false;
                    item.IsNeedsResolve = false;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error refreshing workspace file statuses");
        }
    }

    /// <summary>
    /// Find a workspace tree item by its depot path.
    /// </summary>
    private WorkspacesTreeItemViewModel? FindWorkspaceItemByDepotPath(string depotPath)
    {
        return FindWorkspaceItemByDepotPathRecursive(WorkspaceRootItems, depotPath);
    }

    private WorkspacesTreeItemViewModel? FindWorkspaceItemByDepotPathRecursive(
        ObservableCollection<WorkspacesTreeItemViewModel> items,
        string depotPath)
    {
        foreach (var item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.DepotPath) &&
                item.DepotPath.Equals(depotPath, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }

            if (item.HasLoadedChildren && item.Children.Count > 0)
            {
                var found = FindWorkspaceItemByDepotPathRecursive(item.Children, depotPath);
                if (found != null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Find a tree item by its depot path.
    /// </summary>
    private NavTreeItemViewModel? FindTreeItemByPath(string depotPath)
    {
        return FindTreeItemByPathRecursive(DepotRootItems, depotPath);
    }

    private NavTreeItemViewModel? FindTreeItemByPathRecursive(
        ObservableCollection<NavTreeItemViewModel> items,
        string depotPath)
    {
        foreach (var item in items)
        {
            if (item.Path.Equals(depotPath, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }

            if (item.HasLoadedChildren && item.Children.Count > 0)
            {
                var found = FindTreeItemByPathRecursive(item.Children, depotPath);
                if (found != null)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private sealed class ExternalDepotPathNavigationSuppression : IDisposable
    {
        private readonly NavToolViewModel _owner;
        private int _disposed;

        public ExternalDepotPathNavigationSuppression(NavToolViewModel owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            Interlocked.Decrement(ref _owner._suppressExternalDepotPathNavigationCount);
        }
    }
}
