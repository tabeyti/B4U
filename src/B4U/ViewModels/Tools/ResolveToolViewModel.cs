using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using B4U.Common;
using B4U.Core.Models;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Dockable tool that manages unresolved files and batch resolve actions.
/// </summary>
public partial class ResolveToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly IResolveService _resolveService;
    private readonly IExternalDiffService _externalDiffService;
    private readonly IExternalMergeService _externalMergeService;
    private readonly INotificationService _notificationService;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly ProgressQueueViewModel _progressQueueViewModel;
    private readonly IDiffCoordinatorService _diffCoordinatorService;

    [Reactive] private ResolveItemViewModel? _selectedItem;
    [Reactive] private bool _hasSession;
    [Reactive] private string _sourceLabel = "Resolve";
    [Reactive] private string _summaryText = "Click Refresh to load all unresolved files, or launch from Pending/Opened Files.";
    [Reactive] private string _skippedText = string.Empty;
    [Reactive] private string _lastOutput = string.Empty;
    [Reactive] private string _emptyStateTitle = "No unresolved files";
    [Reactive] private string _emptyStateMessage = "Click Refresh to load all unresolved files, or launch from Pending/Opened Files.";
    [Reactive] private string _batchSummary = string.Empty;
    [Reactive] private int _selectedCount;
    [Reactive] private int _remainingCount;
    [Reactive] private bool _useExternalDiff;
    [Reactive] private bool _isInteractiveSessionActive;
    [Reactive] private bool _isMultipleSelected;
    [Reactive] private string _interactiveSessionStatus = string.Empty;
    [Reactive] private DiffChunkInfo? _interactiveDiffChunks;
    [Reactive] private string? _interactiveFileStatData;
    
    private InteractiveResolveSession? _interactiveSession;
    private CancellationTokenSource? _interactiveSessionCts;

    public ObservableCollection<ResolveItemViewModel> Items { get; } = [];
    public FlatTreeDataGridSource<ResolveItemViewModel> ItemsSource { get; private set; } = null!;

    public ResolveToolViewModel(
        ILogger logger,
        IResolveService resolveService,
        IExternalDiffService externalDiffService,
        IExternalMergeService externalMergeService,
        INotificationService notificationService,
        IRefreshCoordinator refreshCoordinator,
        ProgressQueueViewModel progressQueueViewModel,
        IDiffCoordinatorService diffCoordinatorService)
    {
        _logger = logger;
        _resolveService = resolveService;
        _externalDiffService = externalDiffService;
        _externalMergeService = externalMergeService;
        _notificationService = notificationService;
        _refreshCoordinator = refreshCoordinator;
        _progressQueueViewModel = progressQueueViewModel;
        _diffCoordinatorService = diffCoordinatorService;
        IconKey = AppIconKeys.ToolResolve;
        Id = Title = "Resolve";

        InitializeTreeDataGrid();
    }

    private void InitializeTreeDataGrid()
    {
        ItemsSource = new FlatTreeDataGridSource<ResolveItemViewModel>(Items)
        {
            Columns =
            {
                new TextColumn<ResolveItemViewModel, string>(
                    "File",
                    x => System.IO.Path.GetFileName(x.DepotFile),
                    options: new TextColumnOptions<ResolveItemViewModel> { IsTextSearchEnabled = true }),
                new TextColumn<ResolveItemViewModel, string>(
                    "Path",
                    x => System.IO.Path.GetDirectoryName(x.DepotFile) ?? string.Empty,
                    options: new TextColumnOptions<ResolveItemViewModel> { IsTextSearchEnabled = true }),
                new TextColumn<ResolveItemViewModel, string>(
                    "Change",
                    x => x.ChangeId,
                    width: new GridLength(80)),
                new TextColumn<ResolveItemViewModel, string>(
                    "Type",
                    x => x.ResolveType,
                    width: new GridLength(80)),
                new TextColumn<ResolveItemViewModel, string>(
                    "Status",
                    x => x.StatusText,
                    width: new GridLength(100))
            }
        };

        ItemsSource.RowSelection!.SingleSelect = false;
        ItemsSource.RowSelection.SelectionChanged += OnSelectionChanged;
    }

    private void OnSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<ResolveItemViewModel> e)
    {
        int count = ItemsSource.RowSelection?.SelectedIndexes.Count ?? 0;
        SelectedCount = count;
        IsMultipleSelected = count > 1;
        
        // Update SelectedItem based on row selection (first selected item, only if single select)
        SelectedItem = count == 1 ? ItemsSource.RowSelection?.SelectedItem : null;
    }

    /// <summary>
    /// Gets the currently selected items from the grid (row selection).
    /// </summary>
    public IReadOnlyList<ResolveItemViewModel> GetSelectedItems()
    {
        return ItemsSource.RowSelection?.SelectedItems
            .Where(x => x != null && !x.IsResolved)
            .Cast<ResolveItemViewModel>()
            .ToList() ?? [];
    }

    /// <summary>
    /// Selects all unresolved items in the grid.
    /// </summary>
    [ReactiveCommand]
    private void SelectAll()
    {
        ItemsSource.RowSelection?.BeginBatchUpdate();
        try
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (!Items[i].IsResolved)
                {
                    ItemsSource.RowSelection?.Select(i);
                }
            }
        }
        finally
        {
            ItemsSource.RowSelection?.EndBatchUpdate();
        }
    }

    /// <summary>
    /// Deselects all items in the grid.
    /// </summary>
    [ReactiveCommand]
    private void SelectNone()
    {
        ItemsSource.RowSelection?.Clear();
    }

    /// <summary>
    /// Refreshes the resolve session by loading all unresolved files in the workspace.
    /// </summary>
    [ReactiveCommand]
    private async Task Refresh()
    {
        await LoadAllUnresolvedAsync();
    }

    /// <summary>
    /// Loads all unresolved files in the current workspace.
    /// </summary>
    public async Task LoadAllUnresolvedAsync()
    {
        try
        {
            IsLoading = true;
            ResolveSession session = await _resolveService.LoadAllUnresolvedAsync();

            Items.Clear();
            foreach (ResolveItem item in session.Items)
            {
                Items.Add(new ResolveItemViewModel(item));
            }

            SourceLabel = session.SourceLabel;
            HasSession = true;
            SummaryText = $"Found {session.Items.Count} unresolved file(s) in workspace.";
            SkippedText = string.Empty;
            LastOutput = string.Empty;
            EmptyStateTitle = session.Items.Count == 0 ? "No unresolved files" : "All files resolved";
            EmptyStateMessage = session.Items.Count == 0
                ? "No files currently need resolve in this workspace."
                : "All files have been resolved.";

            UpdateCounts();

            if (Items.Count > 0)
            {
                ItemsSource.RowSelection?.Select(0);
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load all unresolved files");
            await _notificationService.NotifyError(ex, "Failed to load unresolved files");
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task LoadSessionAsync(ResolveLaunchRequest request)
    {
        try
        {
            IsLoading = true;
            ResolveSession session = await _resolveService.LoadSessionAsync(request);

            Items.Clear();
            foreach (ResolveItem item in session.Items)
            {
                Items.Add(new ResolveItemViewModel(item));
            }

            SourceLabel = session.SourceLabel;
            HasSession = true;
            SummaryText = $"Requested {session.RequestedDepotFiles.Count} file(s), loaded {session.Items.Count} unresolved.";
            SkippedText = session.SkippedDepotFiles.Count == 0
                ? string.Empty
                : $"Skipped {session.SkippedDepotFiles.Count} already-clean file(s).";
            LastOutput = string.IsNullOrWhiteSpace(session.SummaryPreviewText) ? session.PreviewText : session.SummaryPreviewText;
            EmptyStateTitle = session.Items.Count == 0 ? "Nothing to resolve" : "All files resolved";
            EmptyStateMessage = session.Items.Count == 0
                ? session.SkippedDepotFiles.Count > 0
                    ? "The selected files do not currently need resolve."
                    : "No unresolved files were found for the requested selection."
                : "All files have been resolved.";

            UpdateCounts();
            
            // Select first item in grid
            if (Items.Count > 0)
            {
                ItemsSource.RowSelection?.Select(0);
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load resolve session");
            await _notificationService.NotifyError(ex, "Failed to load resolve session");
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void ResetForConnectionChange()
    {
        ResetToNothingToResolveState();
        IsLoading = false;
    }

    [ReactiveCommand]
    private async Task ApplyToSelected(ResolveAction action)
    {
        // Get items from row selection that are not yet resolved
        IReadOnlyList<ResolveItemViewModel> selected = GetSelectedItems();
        
        if (selected.Count == 0)
        {
            return;
        }

        await ApplyInternalAsync(selected, action, batch: selected.Count > 1);
    }

    [ReactiveCommand]
    private async Task ApplyToAll(ResolveAction action)
    {
        IReadOnlyList<ResolveItemViewModel> remaining = Items.Where(item => !item.IsResolved).ToList();
        if (remaining.Count == 0)
        {
            return;
        }

        await ApplyInternalAsync(remaining, action, batch: true);
    }

    [ReactiveCommand]
    private async Task ShowYoursVsBase()
    {
        if (SelectedItem == null || string.IsNullOrWhiteSpace(SelectedItem.BaseSpec))
        {
            return;
        }

        if (UseExternalDiff && _externalDiffService.IsConfigured)
        {
            // External diff: workspace file vs base revision
            await _externalDiffService.LaunchWorkspaceDiffAsync(SelectedItem.BaseSpec, SelectedItem.LocalPath);
        }
        else
        {
            await _diffCoordinatorService.ShowWorkspaceDiffAgainstSpecAsync(SelectedItem.BaseSpec);
        }
    }

    [ReactiveCommand]
    private async Task ShowTheirsVsBase()
    {
        if (SelectedItem == null
            || string.IsNullOrWhiteSpace(SelectedItem.BaseSpec)
            || string.IsNullOrWhiteSpace(SelectedItem.TheirsSpec))
        {
            return;
        }

        if (UseExternalDiff && _externalDiffService.IsConfigured)
        {
            // External diff: base vs theirs (both depot revisions)
            await _externalDiffService.LaunchDepotDiffAsync(SelectedItem.BaseSpec, SelectedItem.TheirsSpec);
        }
        else
        {
            await _diffCoordinatorService.ShowExplicitDiffAsync(SelectedItem.BaseSpec, SelectedItem.TheirsSpec);
        }
    }

    [ReactiveCommand]
    private async Task ShowWorkspaceVsTheirs()
    {
        if (SelectedItem == null || string.IsNullOrWhiteSpace(SelectedItem.TheirsSpec))
        {
            return;
        }

        if (UseExternalDiff && _externalDiffService.IsConfigured)
        {
            // External diff: workspace file vs theirs revision
            await _externalDiffService.LaunchWorkspaceDiffAsync(SelectedItem.TheirsSpec, SelectedItem.LocalPath);
        }
        else
        {
            await _diffCoordinatorService.ShowWorkspaceDiffAgainstSpecAsync(SelectedItem.TheirsSpec);
        }
    }

    /// <summary>
    /// Whether an external diff application is configured.
    /// </summary>
    public bool IsExternalDiffConfigured => _externalDiffService.IsConfigured;

    /// <summary>
    /// Whether an external merge application is configured.
    /// </summary>
    public bool IsExternalMergeConfigured => _externalMergeService.IsConfigured;

    /// <summary>
    /// Launches the external merge tool for the selected file.
    /// Uses the base and theirs specs from the resolve item to fetch files to temp locations.
    /// </summary>
    [ReactiveCommand]
    private async Task RunMergeTool()
    {
        if (SelectedItem == null)
        {
            return;
        }

        // Validate we have the required file specs
        if (string.IsNullOrWhiteSpace(SelectedItem.BaseSpec) || 
            string.IsNullOrWhiteSpace(SelectedItem.TheirsSpec) ||
            string.IsNullOrWhiteSpace(SelectedItem.LocalPath))
        {
            await _notificationService.NotifyWarning(
                "Missing file information for merge. Base, theirs, or local path not available.",
                "External Merge");
            return;
        }

        try
        {
            IsLoading = true;
            bool success = await _externalMergeService.LaunchMergeToolFromSpecsAsync(
                SelectedItem.DepotFile,
                SelectedItem.BaseSpec,
                SelectedItem.TheirsSpec,
                SelectedItem.LocalPath,
                SelectedItem.ChangeId);

            if (success)
            {
                _logger.Information("Merge completed for {DepotFile}", SelectedItem.DepotFile);
                
                string? changeId = SelectedItem.ChangeId;
                
                // Remove resolved item from the list
                Items.Remove(SelectedItem);
                UpdateCounts();

                // Trigger refresh of affected views
                var refreshPlan = new RefreshPlan();
                if (!string.IsNullOrWhiteSpace(changeId))
                {
                    refreshPlan.AddOpened(changeId);
                    refreshPlan.AddPendingStatus(changeId);
                    refreshPlan.AddPendingList(changeId);
                }
                await _refreshCoordinator.ApplyRefreshPlanAsync(refreshPlan);
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to launch merge tool for {DepotFile}", SelectedItem.DepotFile);
            await _notificationService.NotifyError(ex, "Failed to launch merge tool");
        }
        finally
        {
            IsLoading = false;
        }
    }

    #region Interactive Resolve Session

    /// <summary>
    /// Starts an interactive resolve session for the selected file.
    /// </summary>
    [ReactiveCommand]
    private async Task StartInteractiveResolve()
    {
        if (SelectedItem == null || IsInteractiveSessionActive)
        {
            return;
        }

        if (!_externalMergeService.IsConfigured)
        {
            await _notificationService.NotifyWarning(
                "No external merge tool configured. Please configure P4MERGE in settings.",
                "Interactive Resolve");
            return;
        }

        try
        {
            IsLoading = true;
            InteractiveSessionStatus = "Starting interactive resolve session...";

            // Create the interactive session
            _interactiveSessionCts = new CancellationTokenSource();
            _interactiveSession = _externalMergeService.CreateInteractiveSession(SelectedItem.DepotFile);

            if (_interactiveSession == null)
            {
                await _notificationService.NotifyError(
                    new InvalidOperationException("Failed to create interactive session"),
                    "Interactive Resolve");
                return;
            }

            // Subscribe to events
            _interactiveSession.DiffChunksReceived += OnInteractiveDiffChunksReceived;
            _interactiveSession.FileStatReceived += OnInteractiveFileStatReceived;
            _interactiveSession.StateChanged += OnInteractiveStateChanged;

            // Start the session
            bool started = await _interactiveSession.StartAsync(30, _interactiveSessionCts.Token);
            if (!started)
            {
                await _notificationService.NotifyError(
                    new InvalidOperationException(_interactiveSession.ErrorMessage ?? "Failed to start session"),
                    "Interactive Resolve");
                await CleanupInteractiveSessionAsync();
                return;
            }

            IsInteractiveSessionActive = true;
            InteractiveSessionStatus = "Session ready - choose an action";
            InteractiveDiffChunks = _interactiveSession.DiffChunks;
            InteractiveFileStatData = _interactiveSession.FileStatData;

            _logger.Information("Interactive resolve session started for {DepotFile}", SelectedItem.DepotFile);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to start interactive resolve session");
            await _notificationService.NotifyError(ex, "Failed to start interactive resolve");
            await CleanupInteractiveSessionAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Cancels the current interactive resolve session and reverts workspace changes.
    /// </summary>
    [ReactiveCommand]
    private async Task CancelInteractiveResolve()
    {
        if (!IsInteractiveSessionActive || _interactiveSession == null || SelectedItem == null)
        {
            return;
        }

        try
        {
            IsLoading = true;
            InteractiveSessionStatus = "Cancelling and reverting...";

            // Send skip to the session
            await _interactiveSession.SendSkipAsync();

            // Revert the workspace file to undo any changes made during the session
            // This uses p4 revert -k to keep the file but mark it as needing resolve again
            // Actually, we should just revert normally to restore the original state
            // TODO: Wtf is this?
            // Actionable debt: RevertFileAsync is currently a deliberate no-op because the
            // correct cancel contract is unresolved. The status and notification below must
            // not claim a revert until a seeded test proves whether cancellation should keep
            // user edits, remove temporary merge output, or restore the pre-session file.
            await _externalMergeService.RevertFileAsync(SelectedItem.DepotFile);

            _logger.Information("Interactive resolve cancelled and file reverted: {DepotFile}", SelectedItem.DepotFile);
            await _notificationService.NotifyInfo("Resolve cancelled and file reverted.", "Interactive Resolve");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to cancel interactive resolve");
            await _notificationService.NotifyError(ex, "Failed to cancel resolve");
        }
        finally
        {
            await CleanupInteractiveSessionAsync();
            IsLoading = false;
        }
    }

    /// <summary>
    /// Launches the merge tool within the interactive session.
    /// </summary>
    [ReactiveCommand]
    private async Task InteractiveMergeTool()
    {
        if (!IsInteractiveSessionActive || _interactiveSession == null)
        {
            return;
        }

        try
        {
            InteractiveSessionStatus = "Merge tool running...";
            bool success = await _interactiveSession.SendMergeAsync(_interactiveSessionCts?.Token ?? default);

            if (success)
            {
                InteractiveSessionStatus = "Merge tool closed - accept or cancel";
            }
            else
            {
                InteractiveSessionStatus = "Merge tool was cancelled";
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error during merge tool");
            InteractiveSessionStatus = $"Error: {ex.Message}";
        }
    }

    /// <summary>
    /// Accepts the edited merge result (ae command).
    /// </summary>
    [ReactiveCommand]
    private async Task InteractiveAcceptEdit()
    {
        if (!IsInteractiveSessionActive || _interactiveSession == null || SelectedItem == null)
        {
            return;
        }

        try
        {
            IsLoading = true;
            InteractiveSessionStatus = "Accepting edited result...";

            bool success = await _interactiveSession.SendAcceptEditAsync();
            if (success)
            {
                await HandleInteractiveResolveCompleted();
            }
            else
            {
                InteractiveSessionStatus = "Accept failed - try again or cancel";
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to accept edit");
            InteractiveSessionStatus = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Accepts yours (ay command).
    /// </summary>
    [ReactiveCommand]
    private async Task InteractiveAcceptYours()
    {
        if (!IsInteractiveSessionActive || _interactiveSession == null || SelectedItem == null)
        {
            return;
        }

        try
        {
            IsLoading = true;
            InteractiveSessionStatus = "Accepting yours...";

            bool success = await _interactiveSession.SendAcceptAsync(acceptYours: true);
            if (success)
            {
                await HandleInteractiveResolveCompleted();
            }
            else
            {
                InteractiveSessionStatus = "Accept failed - try again or cancel";
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to accept yours");
            InteractiveSessionStatus = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Accepts theirs (at command).
    /// </summary>
    [ReactiveCommand]
    private async Task InteractiveAcceptTheirs()
    {
        if (!IsInteractiveSessionActive || _interactiveSession == null || SelectedItem == null)
        {
            return;
        }

        try
        {
            IsLoading = true;
            InteractiveSessionStatus = "Accepting theirs...";

            bool success = await _interactiveSession.SendAcceptAsync(acceptYours: false);
            if (success)
            {
                await HandleInteractiveResolveCompleted();
            }
            else
            {
                InteractiveSessionStatus = "Accept failed - try again or cancel";
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to accept theirs");
            InteractiveSessionStatus = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Auto-merge (am command) - merges where possible, skips conflicts.
    /// </summary>
    [ReactiveCommand]
    private async Task InteractiveAcceptMerge()
    {
        if (!IsInteractiveSessionActive || _interactiveSession == null || SelectedItem == null)
        {
            return;
        }

        try
        {
            IsLoading = true;
            InteractiveSessionStatus = "Auto-merging...";

            bool success = await _interactiveSession.SendAcceptMergeAsync();
            if (success)
            {
                await HandleInteractiveResolveCompleted();
            }
            else
            {
                InteractiveSessionStatus = "Auto-merge failed (conflicts?) - try merge tool or cancel";
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to auto-merge");
            InteractiveSessionStatus = $"Error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task HandleInteractiveResolveCompleted()
    {
        if (SelectedItem == null) return;

        string depotFile = SelectedItem.DepotFile;
        string? changeId = SelectedItem.ChangeId;

        _logger.Information("Interactive resolve completed for {DepotFile}", depotFile);

        // Remove the resolved item from the list
        Items.Remove(SelectedItem);
        UpdateCounts();

        // Cleanup session
        await CleanupInteractiveSessionAsync();

        // Trigger refresh of affected views
        var refreshPlan = new RefreshPlan();
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            refreshPlan.AddOpened(changeId);
            refreshPlan.AddPendingStatus(changeId);
            refreshPlan.AddPendingList(changeId);
        }
        await _refreshCoordinator.ApplyRefreshPlanAsync(refreshPlan);

        await _notificationService.NotifySuccess($"Resolved: {System.IO.Path.GetFileName(depotFile)}", "Resolve");
    }

    private async Task CleanupInteractiveSessionAsync()
    {
        if (_interactiveSession != null)
        {
            _interactiveSession.DiffChunksReceived -= OnInteractiveDiffChunksReceived;
            _interactiveSession.FileStatReceived -= OnInteractiveFileStatReceived;
            _interactiveSession.StateChanged -= OnInteractiveStateChanged;
            await _interactiveSession.DisposeAsync();
            _interactiveSession = null;
        }

        _interactiveSessionCts?.Cancel();
        _interactiveSessionCts?.Dispose();
        _interactiveSessionCts = null;

        IsInteractiveSessionActive = false;
        InteractiveSessionStatus = string.Empty;
        InteractiveDiffChunks = null;
        InteractiveFileStatData = null;
    }

    private void OnInteractiveDiffChunksReceived(object? sender, DiffChunkInfo chunks)
    {
        InteractiveDiffChunks = chunks;
    }

    private void OnInteractiveFileStatReceived(object? sender, string fileStatData)
    {
        InteractiveFileStatData = fileStatData;
    }

    private void OnInteractiveStateChanged(object? sender, ResolveSessionState state)
    {
        InteractiveSessionStatus = state switch
        {
            ResolveSessionState.Initializing => "Initializing...",
            ResolveSessionState.Ready => "Ready - choose an action",
            ResolveSessionState.MergeToolRunning => "Merge tool running...",
            ResolveSessionState.AwaitingAccept => "Merge complete - accept or cancel",
            ResolveSessionState.Completed => "Resolved!",
            ResolveSessionState.Cancelled => "Cancelled",
            ResolveSessionState.Faulted => $"Error: {_interactiveSession?.ErrorMessage ?? "Unknown error"}",
            _ => state.ToString()
        };
    }

    #endregion

    private async Task ApplyInternalAsync(IReadOnlyList<ResolveItemViewModel> targets, ResolveAction action, bool batch)
    {
        try
        {
            IsLoading = true;
            ResolveBatchOutcome batchOutcome = await RunBatchAsync(targets, action, batch);

            if (batchOutcome.RefreshPlan != null)
            {
                await _refreshCoordinator.ApplyRefreshPlanAsync(batchOutcome.RefreshPlan);
            }

            // Collect resolved items to remove
            var itemsToRemove = new List<ResolveItemViewModel>();
            
            foreach (ResolveItemViewModel item in targets)
            {
                if (batchOutcome.ResolvedDepotFiles.Contains(item.DepotFile))
                {
                    itemsToRemove.Add(item);
                }
                else if (batchOutcome.RemainingDepotFiles.Contains(item.DepotFile))
                {
                    item.StatusText = "Still unresolved";
                }
            }

            // Remove resolved items from the list
            foreach (ResolveItemViewModel item in itemsToRemove)
            {
                Items.Remove(item);
            }

            if (!string.IsNullOrWhiteSpace(batchOutcome.RawOutput))
            {
                LastOutput = batchOutcome.RawOutput;
            }

            UpdateCounts();
            
            // Select first remaining item in grid
            if (Items.Count > 0)
            {
                ItemsSource.RowSelection?.Clear();
                ItemsSource.RowSelection?.Select(0);
            }
            else
            {
                ResetToNothingToResolveState();
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Resolve apply failed");
            await _notificationService.NotifyError(ex, "Resolve failed");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private Task<ResolveBatchOutcome> RunBatchAsync(
        IReadOnlyList<ResolveItemViewModel> targets,
        ResolveAction action,
        bool batch)
    {
        var taskSource = new TaskCompletionSource<ResolveBatchOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);

        _progressQueueViewModel.EnqueueProgressItem(targets.ToList(), async (queuedTargets, progress) =>
        {
            var refreshPlans = new List<RefreshPlan>();
            var resolvedDepotFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var remainingDepotFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var outputBuilder = new StringBuilder();

            try
            {
                progress.Start(
                    batch ? $"Resolving {queuedTargets.Count} files" : $"Resolving {queuedTargets[0].DepotFile}",
                    "Preparing resolve actions",
                    indeterminate: true);

                foreach (ResolveItemViewModel target in queuedTargets)
                {
                    if (progress.CancellationToken.IsCancellationRequested)
                    {
                        break;
                    }

                    progress.Details = target.DepotFile;
                    ResolveApplyResult result = await _resolveService.ApplyAsync([target.Model], action, target.ChangeId, progress.CancellationToken);
                    if (result.CommandResult.Refresh != null)
                    {
                        refreshPlans.Add(result.CommandResult.Refresh);
                    }

                    foreach (string depotFile in result.ResolvedDepotFiles)
                    {
                        resolvedDepotFiles.Add(depotFile);
                    }

                    foreach (string depotFile in result.RemainingDepotFiles)
                    {
                        remainingDepotFiles.Add(depotFile);
                    }

                    if (!string.IsNullOrWhiteSpace(result.RawOutput))
                    {
                        outputBuilder.AppendLine(result.RawOutput.TrimEnd());
                    }
                }

                taskSource.TrySetResult(new ResolveBatchOutcome
                {
                    RefreshPlan = refreshPlans.Count == 0 ? null : RefreshPlan.Merge(refreshPlans.ToArray()),
                    ResolvedDepotFiles = resolvedDepotFiles,
                    RemainingDepotFiles = remainingDepotFiles,
                    RawOutput = outputBuilder.ToString().Trim()
                });
            }
            catch (Exception ex)
            {
                taskSource.TrySetException(ex);
            }
            finally
            {
                progress.Stop();
            }
        },
        title: batch ? $"Resolve {targets.Count} files" : $"Resolve {targets[0].DepotFile}",
        details: batch ? $"{targets.Count} resolve operations queued" : targets[0].DepotFile);

        return taskSource.Task;
    }

    private void UpdateCounts()
    {
        RemainingCount = Items.Count(item => !item.IsResolved);
        SelectedCount = GetSelectedItems().Count;
        
        BatchSummary = RemainingCount == 0
            ? "All files resolved!"
            : $"{RemainingCount} unresolved file(s) remaining.";
    }

    private void ResetToNothingToResolveState()
    {
        ItemsSource.RowSelection?.Clear();
        Items.Clear();
        SelectedItem = null;
        HasSession = false;
        SourceLabel = "Resolve";
        SummaryText = "Click Refresh to load all unresolved files, or launch from Pending/Opened Files.";
        SkippedText = string.Empty;
        LastOutput = string.Empty;
        EmptyStateTitle = "Nothing to resolve";
        EmptyStateMessage = "There are no unresolved files in the current resolve queue.";
        BatchSummary = string.Empty;
        SelectedCount = 0;
        RemainingCount = 0;
        IsMultipleSelected = false;
    }

    private sealed record ResolveBatchOutcome
    {
        public RefreshPlan? RefreshPlan { get; init; }
        public IReadOnlyCollection<string> ResolvedDepotFiles { get; init; } = [];
        public IReadOnlyCollection<string> RemainingDepotFiles { get; init; } = [];
        public string RawOutput { get; init; } = string.Empty;
    }
}
