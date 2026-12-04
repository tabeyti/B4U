using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using B4U.Common;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using ILogger = Serilog.ILogger;
using Avalonia.Layout;
using B4U.Models;
using B4U.Models.MergeCopy;

namespace B4U.ViewModels.Tools.MergeCopy;

/// <summary>
/// Dockable tool for branch spec management and merge/copy/integrate operations.
/// </summary>
public partial class MergeCopyToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly IBranchService _branchService;
    private readonly INotificationService _notificationService;
    private readonly IDiffCoordinatorService _diffCoordinator;
    private readonly PerforceService _perforceService;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private bool _hasLoaded;

    public ObservableCollection<BranchListItemViewModel> Branches { get; } = [];
    public FlatTreeDataGridSource<BranchListItemViewModel> BranchesSource { get; }
    public BranchSpecDetailViewModel DetailPanel { get; }
    public MergeCopyOperationViewModel OperationPanel { get; }

    [Reactive] private bool _hasDetailSpec;
    [Reactive] private bool _showingBranchDiff;
    [Reactive] private BranchDiffDocumentViewModel? _branchDiffPanel;
    [Reactive] private int _selectedPageIndex;

    [Reactive] private BranchListItemViewModel? _selectedBranch;
    [Reactive] private string _nameFilter = string.Empty;
    [Reactive] private bool _showMyBranchesOnly;
    [Reactive] private int _totalCount;

    public MergeCopyToolViewModel(
        ILogger logger,
        IBranchService branchService,
        INotificationService notificationService,
        IDiffCoordinatorService diffCoordinator,
        PerforceService perforceService,
        MergeCopyOperationViewModel operationPanel,
        IDepotPathSuggestionService depotPathSuggestionService)
    {
        _logger = logger;
        _branchService = branchService;
        _notificationService = notificationService;
        _diffCoordinator = diffCoordinator;
        _perforceService = perforceService;
        OperationPanel = operationPanel;
        OperationPanel.Reset();

        IconKey = AppIconKeys.ToolMergeCopy;
        Id = Title = "Merge & Copy";

        DetailPanel = new BranchSpecDetailViewModel(branchService, logger, depotPathSuggestionService);
        DetailPanel.Saved += OnBranchSpecSaved;

        DetailPanel.WhenAnyValue(d => d.HasSpec)
            .Subscribe(hasSpec => HasDetailSpec = hasSpec);

        BranchesSource = new FlatTreeDataGridSource<BranchListItemViewModel>(Branches)
        {
            Columns =
            {
                new TextColumn<BranchListItemViewModel, string>("Name", x => x.Name, width: new GridLength(250)),
                new TextColumn<BranchListItemViewModel, string>("Owner", x => x.Owner, width: new GridLength(120)),
                new TextColumn<BranchListItemViewModel, string>("Description", x => x.Description.Trim(), width: new GridLength(3, GridUnitType.Star)),
                new TextColumn<BranchListItemViewModel, DateTime?>("Updated", x => x.Updated, width: new GridLength(160)),
            }
        };

        BranchesSource.RowSelection!.SingleSelect = true;
        BranchesSource.RowSelection.SelectionChanged += OnSelectionChanged;

        // Debounced name filter triggers refresh
        this.WhenAnyValue(vm => vm.NameFilter)
            .Throttle(TimeSpan.FromMilliseconds(300))
            .DistinctUntilChanged()
            .Subscribe(async _ =>
            {
                if (!_hasLoaded) return;
                await Refresh();
            });

        // "My Branches" toggle triggers refresh
        this.WhenAnyValue(vm => vm.ShowMyBranchesOnly)
            .Skip(1)
            .Subscribe(async _ =>
            {
                if (!_hasLoaded) return;
                await Refresh();
            });

        // Branch specs are secondary; load them only when their page is visible.
        this.WhenAnyValue(
                vm => vm.IsActive,
                vm => vm.IsSelected,
                vm => vm.SelectedPageIndex,
                (active, selected, pageIndex) => (active || selected) && pageIndex == 1)
            .Where(visible => visible)
            .Subscribe(_ =>
            {
                if (_hasLoaded || IsLoading || _perforceService.User is null) return;
                Dispatcher.UIThread.Post(async () => await Refresh());
            });
    }

    [ReactiveCommand]
    private async Task Refresh()
    {
        await _refreshGate.WaitAsync();
        try
        {
            await RunOnUiThreadAsync(() => IsLoading = true);

            string? ownerFilter = ShowMyBranchesOnly ? _perforceService.User : null;
            string? nameFilter = string.IsNullOrWhiteSpace(NameFilter) ? null : $"*{NameFilter.Trim()}*";

            IReadOnlyList<BranchRecord> records = await _branchService.ListBranchesAsync(
                nameFilter, ownerFilter, maxResults: 500).ConfigureAwait(false);

            await RunOnUiThreadAsync(() =>
            {
                Branches.Clear();
                foreach (BranchRecord record in records)
                {
                    Branches.Add(new BranchListItemViewModel(record));
                }

                TotalCount = Branches.Count;
                _hasLoaded = true;
            });

        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to refresh branch list");
            await _notificationService.NotifyError(ex, "Failed to load branches");
        }
        finally
        {
            await RunOnUiThreadAsync(() => IsLoading = false);
            _refreshGate.Release();
        }
    }

    [ReactiveCommand]
    private void NewBranch()
    {
        SelectedPageIndex = 1;
        CloseBranchDiff();
        BranchesSource.RowSelection?.Clear();
        string currentUser = _perforceService.User ?? string.Empty;
        DetailPanel.StartNew(currentUser);
        SelectedBranch = null;
    }

    [ReactiveCommand]
    private async Task DeleteBranch()
    {
        BranchListItemViewModel? target = SelectedBranch;
        if (target is null) return;

        bool deleted = await _branchService.DeleteBranchSpecAsync(target.Name);
        if (deleted)
        {
            Branches.Remove(target);
            TotalCount = Branches.Count;
            DetailPanel.Clear();
            await _notificationService.NotifySuccess($"Deleted branch spec '{target.Name}'.", "Delete Branch");
        }
        else
        {
            await _notificationService.NotifyError($"Failed to delete branch spec '{target.Name}'.", "Delete Branch");
        }
    }

    [ReactiveCommand]
    private async Task EditSelectedBranch()
    {
        string? branchName = SelectedBranch?.Name;
        if (string.IsNullOrWhiteSpace(branchName))
        {
            await _notificationService.NotifyWarning("Select a branch mapping first.", "Edit Mapping");
            return;
        }

        CloseBranchDiff();
        await DetailPanel.LoadAsync(branchName);
        DetailPanel.BeginEdit();
    }

    [ReactiveCommand]
    private async Task ShowBranchDiff()
    {
        string? branchName = SelectedBranch?.Name ?? DetailPanel.BranchName;
        if (string.IsNullOrWhiteSpace(branchName))
        {
            await _notificationService.NotifyWarning("Select a branch spec first.", "Branch Diff");
            return;
        }

        var diffVm = new BranchDiffDocumentViewModel(
            _logger, _branchService, _perforceService, _notificationService, _diffCoordinator);
        BranchDiffPanel = diffVm;
        ShowingBranchDiff = true;
        await diffVm.LoadAsync(branchName);
    }

    [ReactiveCommand]
    private void CloseBranchDiff()
    {
        ShowingBranchDiff = false;
        BranchDiffPanel = null;
    }

    [ReactiveCommand]
    private Task OpenIntegrate()
    {
        return OpenSelectedOperationAsync(MergeOperationType.Integrate);
    }

    [ReactiveCommand]
    private Task OpenCopy()
    {
        return OpenSelectedOperationAsync(MergeOperationType.Copy);
    }

    /// <summary>
    /// Opens the docked operation workspace with the requested initial state.
    /// </summary>
    public async Task OpenOperationAsync(MergeCopyLaunchRequest request)
    {
        CloseBranchDiff();
        await OperationPanel.LoadAsync(request);
        SelectedPageIndex = 0;
    }

    private async Task OpenSelectedOperationAsync(MergeOperationType operationType)
    {
        string? branchName = SelectedBranch?.Name ?? DetailPanel.BranchName;
        if (string.IsNullOrWhiteSpace(branchName))
        {
            await _notificationService.NotifyWarning("Select a branch mapping first.", "Merge & Copy");
            return;
        }

        await OpenOperationAsync(new MergeCopyLaunchRequest
        {
            BranchSpec = branchName,
            OperationType = operationType
        });
    }

    public void ResetForConnectionChange()
    {
        _hasLoaded = false;
        Branches.Clear();
        TotalCount = 0;
        SelectedBranch = null;
        DetailPanel.Clear();
        CloseBranchDiff();
        OperationPanel.Reset();
        SelectedPageIndex = 0;
    }

    /// <summary>
    /// Loads and selects a branch spec by exact name.
    /// </summary>
    public async Task ShowBranchAsync(string branchName)
    {
        if (string.IsNullOrWhiteSpace(branchName))
        {
            return;
        }

        SelectedPageIndex = 1;

        NameFilter = branchName.Trim();
        ShowMyBranchesOnly = false;
        await Refresh();

        BranchListItemViewModel? match = Branches.FirstOrDefault(branch =>
            string.Equals(branch.Name, branchName.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match is null)
        {
            await _notificationService.NotifyWarning($"Branch mapping '{branchName}' was not found.", "Go To Spec");
            return;
        }

        int index = Branches.IndexOf(match);
        if (index >= 0)
        {
            BranchesSource.RowSelection?.Select(index);
        }

        await DetailPanel.LoadAsync(match.Name);
    }

    public async Task OnConnectionChangedAsync(bool reloadIfVisible = true)
    {
        ResetForConnectionChange();
        if (reloadIfVisible && (IsActive || IsSelected) && SelectedPageIndex == 1)
        {
            await Refresh();
        }
    }

    private void OnSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<BranchListItemViewModel> args)
    {
        CloseBranchDiff();
        SelectedBranch = BranchesSource.RowSelection?.SelectedItem;
        if (SelectedBranch is not null)
        {
            _ = DetailPanel.LoadAsync(SelectedBranch.Name);
        }
        else
        {
            DetailPanel.Clear();
        }
    }

    private async void OnBranchSpecSaved(object? sender, string branchName)
    {
        await Refresh();
        BranchListItemViewModel? savedBranch = Branches.FirstOrDefault(branch =>
            string.Equals(branch.Name, branchName, StringComparison.OrdinalIgnoreCase));
        int index = savedBranch is null ? -1 : Branches.IndexOf(savedBranch);
        if (index >= 0)
        {
            BranchesSource.RowSelection?.Select(index);
        }
    }

    private static Task RunOnUiThreadAsync(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }

        return Dispatcher.UIThread.InvokeAsync(action).GetTask();
    }
}
