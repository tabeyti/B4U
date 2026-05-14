using Avalonia.Threading;
using DynamicData;
using B4U.Common;
using B4U.Extensions;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels;
using Splat;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Tools.Pending;

/// <summary>
/// Sorting modes for the pending changes list
/// </summary>
public enum PendingSortMode
{
    /// <summary>
    /// Sort groups alphabetically by title, then changes alphabetically by description
    /// </summary>
    Alphabetical,
    
    /// <summary>
    /// Sort changes by date (newest first)
    /// </summary>
    ByDateDescending,
    
    /// <summary>
    /// Sort changes by date (oldest first)
    /// </summary>
    ByDateAscending
}

/// <summary>
/// Visual layout modes for the Pending tool.
/// </summary>
public enum PendingLayoutMode
{
    /// <summary>
    /// Show changelists and selected changelist details side by side.
    /// </summary>
    Split,

    /// <summary>
    /// Show only the changelist browser.
    /// </summary>
    Changelists,

    /// <summary>
    /// Show only selected changelist details.
    /// </summary>
    Details
}

public partial class PendingViewModel : ToolViewModelBase
{
    private sealed class PendingRefreshSnapshot
    {
        public required IReadOnlyList<ChangeRecord> Changes { get; init; }
        public required IReadOnlyDictionary<string, PendingChangeStatusInfo> StatusInfos { get; init; }
        public required IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?> SwarmStatuses { get; init; }
    }

    private sealed class PendingRefreshWork
    {
        public required PendingRefreshSnapshot Snapshot { get; init; }
        public required Task<IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>> SwarmStatusesTask { get; init; }
    }

    private const string NewChangelistInitialDescription = "<enter description here>";
    private const string DefaultChangelistId = PendingChangeViewModel.DefaultChangeId;

    public ObservableCollection<PendingChangeViewModel> PendingChanges { get; set; } = new();
    
    /// <summary>
    /// Unified list containing both group headers and individual pending changes
    /// </summary>
    public ObservableCollection<IPendingListItem> UnifiedPendingList { get; set; } = new();
    /// <summary>
    /// The details panel ViewModel for the right-hand side of the Pending view.
    /// </summary>
    public PendingChangeDetailsViewModel DetailsPanel { get; }

    public ChangeGroupsViewModel ChangeGroups { get; }

    public IReadOnlyList<PendingLayoutMode> LayoutModes { get; } =
    [
        PendingLayoutMode.Split,
        PendingLayoutMode.Changelists,
        PendingLayoutMode.Details
    ];

    /// <summary>
    /// Reusable SelectionList options for Pending layout mode selection.
    /// </summary>
    public IReadOnlyList<SelectionListOption> LayoutModeOptions { get; } =
    [
        new SelectionListOption("Split", PendingLayoutMode.Split, AppIconKeys.PendingLayoutSplit),
        new SelectionListOption("Changelists", PendingLayoutMode.Changelists, AppIconKeys.PendingLayoutChangelists),
        new SelectionListOption("Details", PendingLayoutMode.Details, AppIconKeys.PendingLayoutDetails)
    ];

    public bool ShowChangelistPane => LayoutMode != PendingLayoutMode.Details;
    public bool ShowDetailsPane => LayoutMode != PendingLayoutMode.Changelists;
    public bool IsSplitLayoutMode => LayoutMode == PendingLayoutMode.Split;
    public int ChangelistPaneColumnSpan => LayoutMode == PendingLayoutMode.Changelists ? 3 : 1;
    public int DetailsPaneColumn => LayoutMode == PendingLayoutMode.Details ? 0 : 2;
    public int DetailsPaneColumnSpan => LayoutMode == PendingLayoutMode.Details ? 3 : 1;

    [Reactive] private PendingChangeViewModel? _selectedChange;
    [Reactive] private IPendingListItem? _selectedListItem;
    [Reactive] private PendingLayoutMode _layoutMode = PendingLayoutMode.Split;
    [Reactive] private SelectionListOption? _selectedLayoutModeOption;

    [Reactive] private string _header = string.Empty;

    // Sorting and filtering
    [Reactive] private PendingSortMode _sortMode = PendingSortMode.Alphabetical;
    [Reactive] private string _descriptionFilter = string.Empty;

    // User switching support
    [Reactive] private string _selectedUser = string.Empty;
    [Reactive] private string _userSearchText = string.Empty;
    [Reactive] private bool _isViewingOtherUser;

    // Workspace filtering support
    [Reactive] private bool _filterByCurrentWorkspace = true;
    [Reactive] private bool _showGroups = true;

    /// <summary>
    /// User suggestions for the autocomplete box.
    /// </summary>
    public ObservableCollection<string> UserSuggestions { get; } = [];

    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly ISwarmService _swarmService;
    private readonly IDialogService _dialogService;
    private readonly IUserCacheService _userCacheService;
    private readonly IFileOperationService _fileOperationService;
    private readonly IChangeGroupService _changeGroupService;
    private readonly IToolNavigationService _toolNavigationService;
    private bool _hasInitialized;
    private bool _isVisibilityRefreshInProgress;
    private int _pendingRefreshGeneration;
    private DateTimeOffset _lastVisibilityRefreshUtc = DateTimeOffset.MinValue;

    public PendingViewModel(
        ILogger logger, 
        PerforceService perforceService, 
        INotificationService notificationService,
        ISwarmService swarmService,
        IDialogService dialogService,
        IUserCacheService userCacheService,
        PendingChangeDetailsViewModel detailsPanel,
        ChangeGroupsViewModel changeGroupsViewModel,
        IFileOperationService fileOperationService,
        IChangeGroupService changeGroupService,
        IToolNavigationService toolNavigationService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _swarmService = swarmService;
        _dialogService = dialogService;
        _userCacheService = userCacheService;
        _fileOperationService = fileOperationService;
        _changeGroupService = changeGroupService;
        _toolNavigationService = toolNavigationService;
        DetailsPanel = detailsPanel;
        ChangeGroups = changeGroupsViewModel;
        IconKey = AppIconKeys.StatusPending;
        Id = Title = "Pending";

        // Forward selected change to details panel
        this.WhenAnyValue(vm => vm.SelectedChange).Subscribe(change =>
        {
            DetailsPanel.SetSelectedChange(change);
        });
        
        // Sync between SelectedListItem and SelectedChange
        this.WhenAnyValue(vm => vm.SelectedListItem).Subscribe(item =>
        {
            if (item is ChangelistBrowserEntry changeItem)
            {
                SelectedChange = changeItem.Changelist;
                return;
            }

            if (item is ChangeGroupItemEntry)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (SelectedChange != null)
                    {
                        RestoreSelectionByChangeId(SelectedChange.Change);
                    }
                    else
                    {
                        SelectedListItem = null;
                    }
                }, DispatcherPriority.Background);
            }
        });
        
        // Subscribe to group collection changes to rebuild the unified list
        ChangeGroups.Groups.CollectionChanged += (_, _) => RefreshUnifiedList();
        
        // Subscribe to sorting and filtering changes
        this.WhenAnyValue(vm => vm.SortMode, vm => vm.DescriptionFilter, vm => vm.ShowGroups)
            .Throttle(TimeSpan.FromMilliseconds(200))
            .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => RefreshUnifiedList());

        this.WhenAnyValue(vm => vm.IsActive, vm => vm.IsSelected, (isActive, isSelected) => isActive || isSelected)
            .DistinctUntilChanged()
            .Where(isVisible => isVisible)
            .Subscribe(__ =>
            {
                Dispatcher.UIThread.Post(
                    () => _ = RefreshOnToolVisibleAsync(),
                    DeferredDispatchPriority);
            });

        // Workspace filtering: refresh when filter toggle changes
        this.WhenAnyValue(vm => vm.FilterByCurrentWorkspace)
            .Skip(1) // Skip initial value to avoid double-load on startup
            .Subscribe(_ => RefreshUnifiedList());

        this.WhenAnyValue(vm => vm.LayoutMode)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(ShowChangelistPane));
                this.RaisePropertyChanged(nameof(ShowDetailsPane));
                this.RaisePropertyChanged(nameof(IsSplitLayoutMode));
                this.RaisePropertyChanged(nameof(ChangelistPaneColumnSpan));
                this.RaisePropertyChanged(nameof(DetailsPaneColumn));
                this.RaisePropertyChanged(nameof(DetailsPaneColumnSpan));
                SelectedLayoutModeOption = ResolveLayoutModeOption(LayoutMode);
            });

        this.WhenAnyValue(vm => vm.SelectedLayoutModeOption)
            .Where(option => option?.Value is PendingLayoutMode)
            .Subscribe(option =>
            {
                if (option?.Value is PendingLayoutMode mode && mode != LayoutMode)
                {
                    LayoutMode = mode;
                }
            });

        SelectedLayoutModeOption = ResolveLayoutModeOption(LayoutMode);
    }

    public async Task Initialize()
    {
        _logger.Information("Initialize() started");
        IsLoading = true;

        // Load user suggestions for autocomplete
        await EnsureUserSuggestionsLoadedAsync();

        // Set default selected user to current user if not already set
        if (string.IsNullOrWhiteSpace(SelectedUser))
        {
            SelectedUser = _userCacheService.CurrentUser ?? string.Empty;
        }

        // Determine which user's pending changes to load
        string userToLoad = string.IsNullOrWhiteSpace(SelectedUser) 
            ? _userCacheService.CurrentUser ?? string.Empty 
            : SelectedUser;
        int refreshGeneration = BeginPendingRefresh();
        PendingRefreshWork refreshWork = await FetchPendingRefreshWorkAsync(userToLoad);
        ReplacePendingChanges(refreshWork.Snapshot);
        
        // Only reload groups when viewing current user's changes
        // Groups are user-specific and shouldn't be reset when viewing another user
        if (!IsViewingOtherUser)
        {
            ChangeGroups.InitializeFromSettings();
        }
        
        // Build the unified hierarchical view
        BuildUnifiedList();

        IsLoading = false;
        _hasInitialized = true;
        ObserveSwarmStatusesAsync(refreshWork.SwarmStatusesTask, refreshGeneration);
    }

    public async Task RefreshPendingListPassiveAsync(IReadOnlyCollection<string>? changeIds = null)
    {
        try
        {
            IsLoading = true;

            string userToLoad = string.IsNullOrWhiteSpace(SelectedUser)
                ? _userCacheService.CurrentUser ?? string.Empty
                : SelectedUser;

            int refreshGeneration = BeginPendingRefresh();
            PendingRefreshWork refreshWork = await FetchPendingRefreshWorkAsync(userToLoad);
            ReconcilePendingChanges(refreshWork.Snapshot);
            ObserveSwarmStatusesAsync(refreshWork.SwarmStatusesTask, refreshGeneration);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void ApplyPendingStatuses(IReadOnlyDictionary<string, B4U.Extensions.PendingChangeStatusInfo> statuses)
    {
        if (statuses == null || statuses.Count == 0)
        {
            return;
        }

        foreach (PendingChangeViewModel change in PendingChanges)
        {
            if (statuses.TryGetValue(change.Change, out var statusInfo))
            {
                change.ApplyStatusInfo(statusInfo);
            }
        }
    }

    /// <summary>
    /// Loads user suggestions from the centralized cache.
    /// </summary>
    private async Task EnsureUserSuggestionsLoadedAsync()
    {
        // Skip if already loaded
        if (UserSuggestions.Count > 0)
        {
            return;
        }

        try
        {
            await _userCacheService.EnsureLoadedAsync();

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                foreach (string user in _userCacheService.UserNames)
                {
                    UserSuggestions.Add(user);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load user suggestions");
        }
    }

    /// <summary>
    /// Switches to viewing another user's pending changes.
    /// </summary>
    [ReactiveCommand]
    private async Task SwitchUser(string? user)
    {
        UpdateViewingOtherUserFlags(user);

        if (string.IsNullOrWhiteSpace(user))
        {
            // Reset to current user
            SelectedUser = _userCacheService.CurrentUser ?? string.Empty;
            FilterByCurrentWorkspace = true;
        }
        else
        {
            SelectedUser = user;
            FilterByCurrentWorkspace = false;
        }

        // Clear right-side info when switching users to avoid showing stale data
        ClearDetailsPanelInfo();

        await Initialize();
    }

    /// <summary>
    /// Resets to viewing the current user's pending changes.
    /// </summary>
    [ReactiveCommand]
    private async Task ResetToCurrentUser()
    {
        SelectedUser = _userCacheService.CurrentUser ?? string.Empty;
        UpdateViewingOtherUserFlags(SelectedUser);
        UserSearchText = string.Empty;

        // Clear right-side info when switching users to avoid showing stale data
        ClearDetailsPanelInfo();

        await Initialize();
    }

    private void UpdateViewingOtherUserFlags(string? user)
    {
        string currentUser = _userCacheService.CurrentUser ?? string.Empty;
        IsViewingOtherUser = !string.IsNullOrWhiteSpace(user) &&
                             !string.Equals(user, currentUser, StringComparison.OrdinalIgnoreCase);
        DetailsPanel.SetIsViewingOtherUser(IsViewingOtherUser);
    }

    /// <summary>
    /// Clears the details panel info (right side) to avoid showing stale data when switching users.
    /// </summary>
    private void ClearDetailsPanelInfo()
    {
        SelectedListItem = null;
        SelectedChange = null;
        DetailsPanel.Clear();
    }

    public void ResetForConnectionChange()
    {
        _hasInitialized = false;
        _isVisibilityRefreshInProgress = false;
        _lastVisibilityRefreshUtc = DateTimeOffset.MinValue;
        SelectedListItem = null;
        SelectedChange = null;
        PendingChanges.Clear();
        UnifiedPendingList.Clear();
        DetailsPanel.ResetForConnectionChange();
        // Reset user switching state
        SelectedUser = string.Empty;
        UserSearchText = string.Empty;
        IsViewingOtherUser = false;
        UserSuggestions.Clear();
    }

    public async Task RefreshOnToolVisibleAsync()
    {
        if (!_hasInitialized || IsLoading || _isVisibilityRefreshInProgress)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (now - _lastVisibilityRefreshUtc < TimeSpan.FromSeconds(2))
        {
            return;
        }

        _isVisibilityRefreshInProgress = true;
        _lastVisibilityRefreshUtc = now;

        try
        {
            await RefreshPendingListPassiveAsync();

            if (SelectedChange != null)
            {
                DetailsPanel.RefreshActiveChange();
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Passive pending refresh on tool visibility failed");
        }
        finally
        {
            _isVisibilityRefreshInProgress = false;
        }
    }

    [ReactiveCommand]
    private async Task RefreshPendingList()
    {
        try
        {
            await RefreshPendingListPassiveAsync();
            
            // Also refresh opened/shelved files for the currently selected change
            if (SelectedChange != null)
            {
                DetailsPanel.RefreshActiveChange();
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RefreshPendingList failed");
            await _notificationService.NotifyError(ex, "Failed to refresh pending changes");
        }
    }

    /// <summary>
    /// Builds the unified list showing groups with their members and ungrouped changes
    /// </summary>
    private void BuildUnifiedList()
    {
        PruneStaleGroupMembers();
        var unifiedList = new List<IPendingListItem>();
        bool shouldDisplayGroups = ShowGroups && !IsViewingOtherUser;
        
        // Track which changes are already in groups
        var groupedChangeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        // Get sorted groups based on current sort mode
        var sortedGroups = shouldDisplayGroups
            ? GetSortedGroups()
            : [];
        
        // Add groups with their member changes
        foreach (var group in sortedGroups)
        {
            // Check if any changes in this group match the filter
            var groupChanges = GetFilteredAndSortedGroupChanges(group);
            
            // Skip empty groups when filtering (but show them when no filter is active)
            if (!string.IsNullOrWhiteSpace(DescriptionFilter) && groupChanges.Count == 0)
            {
                // Still track these change IDs to exclude from ungrouped
                foreach (var changeId in group.ChangeIds)
                {
                    if (IsDefaultChangeId(changeId))
                    {
                        continue;
                    }

                    groupedChangeIds.Add(changeId);
                }
                continue;
            }
            
            var groupItem = new ChangeGroupItemEntry(group, this);
            
            // Wire up expansion change event to refresh list
            groupItem.ExpandedChanged += RefreshUnifiedList;
            
            unifiedList.Add(groupItem);
            
            // Add member changes under this group (only if expanded)
            if (groupItem.IsExpanded)
            {
                foreach (var pendingChange in groupChanges)
                {
                    var changeItem = new ChangelistBrowserEntry(pendingChange, this, groupItem);
                    groupItem.Changelists.Add(changeItem);
                    unifiedList.Add(changeItem);
                }
            }
            
            // Track all group members to exclude from ungrouped section
            foreach (var changeId in group.ChangeIds)
            {
                if (IsDefaultChangeId(changeId))
                {
                    continue;
                }

                groupedChangeIds.Add(changeId);
            }
        }

        // Default CL goes below groups
        PendingChangeViewModel? defaultChange = PendingChanges.FirstOrDefault(pc => IsDefaultChangeId(pc.Change));
        if (defaultChange != null)
        {
            var defaultItem = new ChangelistBrowserEntry(defaultChange, this);
            unifiedList.Add(defaultItem);
        }

        // Add ungrouped changes (filtered and sorted)
        var ungroupedChanges = GetFilteredAndSortedUngroupedChanges(groupedChangeIds);
        foreach (var change in ungroupedChanges)
        {
            var changeItem = new ChangelistBrowserEntry(change, this);
            unifiedList.Add(changeItem);
        }

        UnifiedPendingList.Clear();
        UnifiedPendingList.AddRange(unifiedList);
    }

    private void PruneStaleGroupMembers()
    {
        // Don't prune if PendingChanges is empty. This prevents wiping group members
        // during initial load before pending changes are fetched from the server.
        // Also, no pruning for non current users.
        if (PendingChanges.Count == 0 || ChangeGroups.Groups.Count == 0 || IsViewingOtherUser)
        {
            return;
        }

        // Only prune if we have at least one non-default pending change loaded
        // This ensures we don't accidentally clear groups when data hasn't loaded yet
        bool hasNonDefaultChanges = PendingChanges.Any(pc => !IsDefaultChangeId(pc.Change));
        if (!hasNonDefaultChanges)
        {
            return;
        }

        HashSet<string> activeChangeIds = PendingChanges
            .Where(pc => !IsDefaultChangeId(pc.Change))
            .Select(pc => pc.Change)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (ChangeGroupItemViewModel group in ChangeGroups.Groups)
        {
            bool changed = false;
            for (int i = group.ChangeIds.Count - 1; i >= 0; i--)
            {
                string changeId = group.ChangeIds[i];
                if (IsDefaultChangeId(changeId) || !activeChangeIds.Contains(changeId))
                {
                    group.ChangeIds.RemoveAt(i);
                    changed = true;
                }
            }

            if (changed)
            {
                group.SyncToModel();
            }
        }
    }
    
    /// <summary>
    /// Gets groups sorted according to the current sort mode
    /// </summary>
    private List<ChangeGroupItemViewModel> GetSortedGroups()
    {
        return SortMode switch
        {
            PendingSortMode.Alphabetical => ChangeGroups.Groups
                .OrderBy(g => g.Title, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            PendingSortMode.ByDateDescending => ChangeGroups.Groups
                .OrderByDescending(g => GetGroupLatestChangeTime(g))
                .ToList(),
            PendingSortMode.ByDateAscending => ChangeGroups.Groups
                .OrderBy(g => GetGroupEarliestChangeTime(g))
                .ToList(),
            _ => ChangeGroups.Groups.ToList()
        };
    }
    
    /// <summary>
    /// Gets the latest change time from a group's changes
    /// </summary>
    private long GetGroupLatestChangeTime(ChangeGroupItemViewModel group)
    {
        var times = group.ChangeIds
            .Select(id => PendingChanges.FirstOrDefault(pc => pc.Change == id))
            .Where(pc => pc != null)
            .Select(pc => pc!.ChangeRecord.Time);
        return times.Any() ? times.Max() : 0;
    }
    
    /// <summary>
    /// Gets the earliest change time from a group's changes
    /// </summary>
    private long GetGroupEarliestChangeTime(ChangeGroupItemViewModel group)
    {
        var times = group.ChangeIds
            .Select(id => PendingChanges.FirstOrDefault(pc => pc.Change == id))
            .Where(pc => pc != null)
            .Select(pc => pc!.ChangeRecord.Time);
        return times.Any() ? times.Min() : long.MaxValue;
    }
    
    /// <summary>
    /// Gets filtered and sorted changes for a specific group
    /// </summary>
    private List<PendingChangeViewModel> GetFilteredAndSortedGroupChanges(ChangeGroupItemViewModel group)
    {
        var changes = group.ChangeIds
            .Select(id => PendingChanges.FirstOrDefault(pc => pc.Change == id))
            .Where(pc => pc != null
                && !IsDefaultChangeId(pc!.Change)
                && MatchesFilters(pc!))
            .Select(pc => pc!)
            .ToList();
        
        return SortChanges(changes);
    }
    
    /// <summary>
    /// Gets filtered and sorted ungrouped changes
    /// </summary>
    private List<PendingChangeViewModel> GetFilteredAndSortedUngroupedChanges(HashSet<string> groupedChangeIds)
    {
        var changes = PendingChanges
            .Where(pc => !IsDefaultChangeId(pc.Change)
                && !groupedChangeIds.Contains(pc.Change)
                && MatchesFilters(pc))
            .ToList();
        
        return SortChanges(changes);
    }
    
    /// <summary>
    /// Sorts a list of changes according to the current sort mode
    /// </summary>
    private List<PendingChangeViewModel> SortChanges(List<PendingChangeViewModel> changes)
    {
        return SortMode switch
        {
            PendingSortMode.Alphabetical => changes
                .OrderBy(c => c.Description, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            PendingSortMode.ByDateDescending => changes
                .OrderByDescending(c => c.ChangeRecord.Time)
                .ToList(),
            PendingSortMode.ByDateAscending => changes
                .OrderBy(c => c.ChangeRecord.Time)
                .ToList(),
            _ => changes
        };
    }
    
    /// <summary>
    /// Checks if a pending change matches the current filters (description and workspace)
    /// </summary>
    private bool MatchesFilters(PendingChangeViewModel change)
    {
        // Check workspace filter first
        if (FilterByCurrentWorkspace)
        {
            string currentWorkspace = _perforceService.Client ?? string.Empty;
            string changeWorkspace = change.ChangeRecord?.Client ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(currentWorkspace) &&
                !string.Equals(changeWorkspace, currentWorkspace, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        // Then check description filter
        if (string.IsNullOrWhiteSpace(DescriptionFilter))
            return true;
        
        var filter = DescriptionFilter.Trim();
        
        // Check description
        if (change.Description?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true)
            return true;
        
        // Check change number
        if (change.Change?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true)
            return true;
        
        return false;
    }
    
    /// <summary>
    /// Rebuilds the unified list when group expansion states change
    /// </summary>
    public void RefreshUnifiedList()
    {
        // Don't refresh during initialization - Initialize() will call BuildUnifiedList() explicitly
        if (IsLoading)
        {
            return;
        }
        
        BuildUnifiedList();
        RestoreSelectionByChangeId(SelectedChange?.Change);
    }

    [ReactiveCommand]
    public void LoadSelectedChange(PendingChangeViewModel vm)
    {
        // Handle selection in the unified list
        foreach (var item in UnifiedPendingList)
        {
            if (item is ChangelistBrowserEntry changeItem)
            {
                changeItem.IsSelected = changeItem.Changelist == vm;
                changeItem.Changelist.IsSelected = changeItem.Changelist == vm;
            }
        }
        
        // Update selected list item to match
        var matchingListItem = UnifiedPendingList.OfType<ChangelistBrowserEntry>()
            .FirstOrDefault(item => item.Changelist == vm);
        if (matchingListItem != null)
        {
            SelectedListItem = matchingListItem;
        }
        
        // Also update the original collection for backward compatibility
        foreach (var change in PendingChanges)
        {
            change.IsSelected = vm == change;
        }
    }

    [ReactiveCommand]
    public async Task DeleteChangelist(ChangelistBrowserEntry item)
    {
        try
        {
            var changeId = item.Changelist.Change;
            CommandResult result = await _fileOperationService.DeleteChangelistsAsync(new[] { changeId });
            await GetRefreshCoordinator().ApplyRefreshPlanAsync(result.Refresh);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "DeleteChangelist failed");
            await _notificationService.NotifyError(ex, "Delete changelist failed");
        }
    }

    [ReactiveCommand]
    public async Task RevertAllFiles(ChangelistBrowserEntry item)
    {
        try
        {
            var changeId = item.Changelist.Change;
            var res = await _fileOperationService.RevertAllFilesInChangeAsync(changeId);
            await GetRefreshCoordinator().ApplyRefreshPlanAsync(res.Refresh);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RevertAllFiles failed");
            await _notificationService.NotifyError(ex, "Revert all files failed");
        }
    }

    [ReactiveCommand]
    public async Task RevertAllUnchangedFiles(ChangelistBrowserEntry item)
    {
        try
        {
            var changeId = item.Changelist.Change;
            var res = await _fileOperationService.RevertAllUnchangedFilesInChangeAsync(changeId);
            await GetRefreshCoordinator().ApplyRefreshPlanAsync(res.Refresh);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "RevertAllUnchangedFiles failed");
            await _notificationService.NotifyError(ex, "Revert all unchanged files failed");
        }
    }

    [ReactiveCommand]
    public async Task ShelveAllFiles(ChangelistBrowserEntry item)
    {
        try
        {
            var changeId = item.Changelist.Change;
            var res = await _fileOperationService.ShelveAllFilesInChangeAsync(changeId);
            await GetRefreshCoordinator().ApplyRefreshPlanAsync(res.Refresh);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "ShelveAllFiles failed");
            await _notificationService.NotifyError(ex, "Shelve all files failed");
        }
    }

    [ReactiveCommand]
    public async Task DeleteAllShelvedFiles(ChangelistBrowserEntry item)
    {
        try
        {
            var changeId = item.Changelist.Change;
            var res = await _fileOperationService.DeleteAllShelvedFilesInChangeAsync(changeId);
            await GetRefreshCoordinator().ApplyRefreshPlanAsync(res.Refresh);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "DeleteAllShelvedFiles failed");
            await _notificationService.NotifyError(ex, "Delete all shelved files failed");
        }
    }

    public async Task ShowCodeReview(ChangelistBrowserEntry item)
    {
        if (item?.Changelist == null
            || !item.Changelist.HasSwarmReview
            || item.Changelist.SwarmReviewId <= 0)
        {
            await _notificationService.NotifyWarning("No code review is associated with this changelist.", "Show Code Review");
            return;
        }

        if (!_swarmService.IsConfigured)
        {
            await _notificationService.NotifyWarning("Swarm is not configured.", "Show Code Review");
            return;
        }

        await _toolNavigationService.OpenReviewAsync(item.Changelist.SwarmReviewId);
    }

    public async Task CreateReview(ChangelistBrowserEntry item)
    {
        if (item?.Changelist == null)
        {
            return;
        }

        if (item.Changelist.HasSwarmReview)
        {
            await _notificationService.NotifyWarning("This changelist already has an associated code review.", "Create Review");
            return;
        }

        if (!_swarmService.IsConfigured)
        {
            await _notificationService.NotifyWarning("Swarm is not configured. Please check your connection settings.", "Create Review");
            return;
        }

        var changeId = item.Changelist.Change;
        var description = item.Changelist.Description;
        var workspace = item.Changelist.ChangeRecord?.Client ?? _perforceService.Client ?? string.Empty;

        var result = await _dialogService.ShowCreateReviewDialogAsync(changeId, description, workspace);
        
        if (result?.IsConfirmed == true)
        {
            // Refresh the pending list to show the new review status
            await RefreshPendingList();
        }
    }

    [ReactiveCommand]
    public async Task UngroupChange(ChangelistBrowserEntry item)
    {
        try
        {
            var changeId = item.Changelist.Change;
            await _changeGroupService.RemoveChangesFromGroupsAsync(new[] { changeId });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "DeleteChangelist failed");
            await _notificationService.NotifyError(ex, "Delete changelist failed");
        }
    }

    [ReactiveCommand]
    public async Task CreateNewChangelist()
    {
        await CreateNewChangelistCoreAsync(null);
    }

    [ReactiveCommand]
    public async Task CreateNewChangelistInGroup(ChangeGroupItemViewModel? group)
    {
        if (group == null)
        {
            await _notificationService.NotifyWarning("No change group selected.");
            return;
        }

        await CreateNewChangelistCoreAsync(group);
    }

    private async Task CreateNewChangelistCoreAsync(ChangeGroupItemViewModel? targetGroup)
    {
        try
        {
            CreatePendingChangeOutcome createOutcome = await _perforceService.CreatePendingChangeDetailedAsync(NewChangelistInitialDescription);
            foreach (PerforceIssue issue in createOutcome.Issues)
            {
                if (issue.Severity == PerforceIssueSeverity.Warning)
                {
                    await _notificationService.NotifyWarning(issue.Message, "Create Changelist");
                }
                else if (issue.Severity == PerforceIssueSeverity.Error)
                {
                    await _notificationService.NotifyError(issue.Message, "Create Changelist");
                }
            }

            string? changeId = createOutcome.ChangeId;
            if (string.IsNullOrWhiteSpace(changeId))
            {
                await _notificationService.NotifyError("Failed to create changelist.", "Create Changelist");
                return;
            }

            if (targetGroup != null)
            {
                targetGroup.IsExpanded = true;
                var assignResult = await _changeGroupService.AssignChangesToGroupAsync(targetGroup.Id, new[] { changeId });
                if (!assignResult.Success)
                {
                    await _notificationService.NotifyWarning(assignResult.Message ?? "Failed to assign changelist to group.", "Create Changelist");
                }
            }

            await RefreshPendingListPassiveAsync([changeId]);
            bool selected = SelectChangeById(changeId);
            if (!selected)
            {
                await _notificationService.NotifyWarning($"Created changelist {changeId}, but could not auto-select it.");
                return;
            }

            DetailsPanel.BeginDescriptionEdit();
            await _notificationService.NotifySuccess($"Created changelist {changeId}.");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "CreateNewChangelist failed");
            await _notificationService.NotifyError(ex, "Failed to create changelist");
        }
    }

    private bool SelectChangeById(string changeId)
    {
        // First search top-level changelists
        ChangelistBrowserEntry? listItem = UnifiedPendingList
            .OfType<ChangelistBrowserEntry>()
            .FirstOrDefault(item => string.Equals(item.Changelist.Change, changeId, StringComparison.OrdinalIgnoreCase));

        // If not found, search within groups
        if (listItem == null)
        {
            foreach (ChangeGroupItemEntry group in UnifiedPendingList.OfType<ChangeGroupItemEntry>())
            {
                listItem = group.Changelists
                    .FirstOrDefault(item => string.Equals(item.Changelist.Change, changeId, StringComparison.OrdinalIgnoreCase));
                if (listItem != null)
                {
                    // Ensure the group is expanded so the changelist is visible
                    group.IsExpanded = true;
                    break;
                }
            }
        }

        if (listItem == null)
        {
            return false;
        }

        SelectedListItem = listItem;
        LoadSelectedChange(listItem.Changelist);
        return true;
    }

    private int BeginPendingRefresh()
    {
        return Interlocked.Increment(ref _pendingRefreshGeneration);
    }

    private async Task<PendingRefreshWork> FetchPendingRefreshWorkAsync(string userToLoad)
    {
        IReadOnlyList<ChangeRecord> changes = await FetchPendingChangesCoreAsync(userToLoad);

        List<string> changeIds = changes
            .Select(change => change.Change)
            .Where(changeId => !string.IsNullOrWhiteSpace(changeId))
            .ToList();

        Task<IReadOnlyDictionary<string, PendingChangeStatusInfo>> statusInfosTask = FetchPendingStatusInfosCoreAsync(changeIds);
        Task<IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>> swarmStatusesTask =
            FetchSwarmStatusesAsync(changeIds);

        return new PendingRefreshWork
        {
            Snapshot = new PendingRefreshSnapshot
            {
                Changes = changes,
                StatusInfos = await statusInfosTask,
                SwarmStatuses = new Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>(StringComparer.OrdinalIgnoreCase)
            },
            SwarmStatusesTask = swarmStatusesTask
        };
    }

    /// <summary>
    /// Fetches pending changelists. Virtual for unit tests that verify async refresh ordering without live Perforce calls.
    /// </summary>
    protected virtual Task<IReadOnlyList<ChangeRecord>> FetchPendingChangesCoreAsync(string userToLoad)
    {
        return IsViewingOtherUser
            ? _perforceService.GetPendingChangesForUserAsync(userToLoad)
            : _perforceService.GetPendingChangesIncludingDefaultAsync();
    }

    /// <summary>
    /// Fetches pending changelist status. Virtual for unit tests that verify async refresh ordering without live Perforce calls.
    /// </summary>
    protected virtual async Task<IReadOnlyDictionary<string, PendingChangeStatusInfo>> FetchPendingStatusInfosCoreAsync(
        IReadOnlyList<string> changeIds)
    {
        return changeIds.Count > 0
            ? await _perforceService.GetPendingChangeStatusBatchAsync(changeIds)
            : new Dictionary<string, PendingChangeStatusInfo>(StringComparer.OrdinalIgnoreCase);
    }

    private void ObserveSwarmStatusesAsync(
        Task<IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>> swarmStatusesTask,
        int refreshGeneration)
    {
        _ = ApplySwarmStatusesWhenReadyAsync(swarmStatusesTask, refreshGeneration);
    }

    private async Task ApplySwarmStatusesWhenReadyAsync(
        Task<IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>> swarmStatusesTask,
        int refreshGeneration)
    {
        IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?> swarmStatuses;
        try
        {
            swarmStatuses = await swarmStatusesTask.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to apply Swarm review statuses for pending view");
            return;
        }

        if (refreshGeneration != Volatile.Read(ref _pendingRefreshGeneration))
        {
            return;
        }

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (refreshGeneration == Volatile.Read(ref _pendingRefreshGeneration))
            {
                ApplySwarmStatuses(swarmStatuses);
            }
        });
    }

    private async Task<IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>> FetchSwarmStatusesAsync(
        IReadOnlyList<string> changeIds)
    {
        bool isSwarmConfigured = false;
        try
        {
            await _swarmService.RefreshConfigurationAsync();
            isSwarmConfigured = _swarmService.IsConfigured;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to refresh Swarm configuration for pending view");
        }

        if (!isSwarmConfigured || changeIds.Count == 0)
        {
            return new Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>(StringComparer.OrdinalIgnoreCase);
        }

        _logger.Information("Fetching Swarm review statuses for user {User}", IsViewingOtherUser ? SelectedUser : "current");
        try
        {
            return IsViewingOtherUser
                ? await _swarmService.GetReviewStatusesForAuthorAsync(changeIds, SelectedUser)
                : await _swarmService.GetReviewStatusesAsync(changeIds);
        }
        catch (Exception ex)
        {
            _logger.Warning("Failed to fetch Swarm review statuses: {Message}", ex.Message);
            return new Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private void ReplacePendingChanges(PendingRefreshSnapshot snapshot)
    {
        List<PendingChangeViewModel> pendingChangeViewModels = snapshot.Changes
            .Select(record => CreatePendingChangeViewModel(record, snapshot))
            .ToList();

        PendingChanges.Clear();
        PendingChanges.AddRange(pendingChangeViewModels);
    }

    private void ReconcilePendingChanges(PendingRefreshSnapshot snapshot)
    {
        string? selectedChangeId = SelectedChange?.Change;
        Dictionary<string, PendingChangeViewModel> existingById = PendingChanges
            .Where(change => !string.IsNullOrWhiteSpace(change.Change))
            .ToDictionary(change => change.Change, StringComparer.OrdinalIgnoreCase);
        HashSet<string> incomingIds = new(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < snapshot.Changes.Count; index++)
        {
            ChangeRecord record = snapshot.Changes[index];
            if (string.IsNullOrWhiteSpace(record.Change))
            {
                continue;
            }

            incomingIds.Add(record.Change);
            if (existingById.TryGetValue(record.Change, out PendingChangeViewModel? existing))
            {
                ApplySnapshotToChangelist(existing, record, snapshot);
                int currentIndex = PendingChanges.IndexOf(existing);
                if (currentIndex >= 0 && currentIndex != index)
                {
                    PendingChanges.Move(currentIndex, index);
                }
            }
            else
            {
                PendingChangeViewModel created = CreatePendingChangeViewModel(record, snapshot);
                PendingChanges.Insert(index, created);
                existingById[record.Change] = created;
            }
        }

        for (int index = PendingChanges.Count - 1; index >= 0; index--)
        {
            PendingChangeViewModel existing = PendingChanges[index];
            if (incomingIds.Contains(existing.Change))
            {
                continue;
            }

            PendingChanges.RemoveAt(index);
        }

        BuildUnifiedList();
        RestoreSelectionByChangeId(selectedChangeId);
    }

    private void ApplySwarmStatuses(IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?> swarmStatuses)
    {
        foreach (PendingChangeViewModel change in PendingChanges)
        {
            swarmStatuses.TryGetValue(change.Change, out B4U.Models.Swarm.SwarmReviewStatus? swarmStatus);
            change.UpdateSwarmStatus(swarmStatus);
        }
    }

    private PendingChangeViewModel CreatePendingChangeViewModel(ChangeRecord record, PendingRefreshSnapshot snapshot)
    {
        PendingChangeViewModel vm = new(record);
        ApplySnapshotToChangelist(vm, record, snapshot);
        return vm;
    }

    private static void ApplySnapshotToChangelist(
        PendingChangeViewModel vm,
        ChangeRecord record,
        PendingRefreshSnapshot snapshot)
    {
        vm.UpdateFrom(record);
        string changeId = record.Change ?? string.Empty;
        if (snapshot.StatusInfos.TryGetValue(changeId, out PendingChangeStatusInfo? statusInfo) && statusInfo != null)
        {
            vm.ApplyStatusInfo(statusInfo);
        }
        else
        {
            vm.HasOpened = false;
            vm.HasUnresolved = false;
        }

        snapshot.SwarmStatuses.TryGetValue(changeId, out B4U.Models.Swarm.SwarmReviewStatus? swarmStatus);
        vm.UpdateSwarmStatus(swarmStatus);
    }

    private void RestoreSelectionByChangeId(string? changeId)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            SelectedListItem = null;
            SelectedChange = null;
            DetailsPanel.Clear();
            return;
        }

        PendingChangeViewModel? matchingChange = PendingChanges.FirstOrDefault(change =>
            string.Equals(change.Change, changeId, StringComparison.OrdinalIgnoreCase));
        if (matchingChange == null)
        {
            SelectedListItem = null;
            SelectedChange = null;
            DetailsPanel.Clear();
            return;
        }

        LoadSelectedChange(matchingChange);
    }

    private static bool IsDefaultChangeId(string? changeId) =>
        string.Equals(changeId, DefaultChangelistId, StringComparison.OrdinalIgnoreCase);

    private static IRefreshCoordinator GetRefreshCoordinator() =>
        Locator.Current.GetService<IRefreshCoordinator>() ?? throw new InvalidOperationException("Unable to resolve refresh coordinator.");

    private SelectionListOption ResolveLayoutModeOption(PendingLayoutMode mode)
    {
        return LayoutModeOptions.First(option => option.Value is PendingLayoutMode candidate && candidate == mode);
    }
}
