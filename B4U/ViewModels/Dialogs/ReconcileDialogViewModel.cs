using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Threading;
using DynamicData;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Dialog view model for previewing and applying offline reconcile results.
/// </summary>
public partial class ReconcileDialogViewModel : DialogViewModelBase, IFlatFileGridViewModel
{
    private const string AllTypesOption = "All";
    private readonly PerforceService _perforceService;
    private readonly List<string> _scopePaths = [];
    private readonly List<ReconcilePreviewItem> _allItems = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="ReconcileDialogViewModel"/> class.
    /// </summary>
    public ReconcileDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        PerforceService perforceService,
        IDialogService dialogService)
        : base(logger, notificationService)
    {
        _perforceService = perforceService;
        ChangeTargetSelector = new PendingChangelistSelectorViewModel(
            logger,
            notificationService,
            perforceService,
            dialogService)
        {
            PlaceholderText = "Select a changelist",
            PickerTitle = "Apply Reconcile To Changelist",
            ConfirmText = "Use Changelist"
        };
        TypeOptions.Add(AllTypesOption);

        PreviewSource = new FlatTreeDataGridSource<ReconcilePreviewItem>(VisibleItems)
        {
            Columns =
            {
                new TemplateColumn<ReconcilePreviewItem>(
                    string.Empty,
                    "IncludeCell",
                    width: new GridLength(54),
                    options: new TemplateColumnOptions<ReconcilePreviewItem>
                    {
                        CanUserResizeColumn = false,
                        CompareAscending = static (x, y) => (x?.IsSelected ?? false).CompareTo(y?.IsSelected ?? false),
                        CompareDescending = static (x, y) => (y?.IsSelected ?? false).CompareTo(x?.IsSelected ?? false)
                    }),
                new TemplateColumn<ReconcilePreviewItem>(
                    "Action",
                    "ActionCell",
                    width: new GridLength(72),
                    options: new TemplateColumnOptions<ReconcilePreviewItem>
                    {
                        CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Action, y?.Action),
                        CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Action, x?.Action)
                    }),
                new TemplateColumn<ReconcilePreviewItem>(
                    "Workspace File",
                    "PathCell",
                    width: new GridLength(2, GridUnitType.Star),
                    options: new TemplateColumnOptions<ReconcilePreviewItem>
                    {
                        CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.LocalPath, y?.LocalPath),
                        CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.LocalPath, x?.LocalPath)
                    }),
                new TemplateColumn<ReconcilePreviewItem>(
                    "Type",
                    "TypeCell",
                    width: new GridLength(92),
                    options: new TemplateColumnOptions<ReconcilePreviewItem>
                    {
                        CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Type, y?.Type),
                        CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Type, x?.Type)
                    }),
                new TemplateColumn<ReconcilePreviewItem>(
                    "Depot",
                    "DepotCell",
                    width: new GridLength(2, GridUnitType.Star),
                    options: new TemplateColumnOptions<ReconcilePreviewItem>
                    {
                        CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.DepotFile, y?.DepotFile),
                        CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.DepotFile, x?.DepotFile)
                    }),
                new TemplateColumn<ReconcilePreviewItem>(
                    "Move Pair",
                    "MoveCell",
                    width: new GridLength(1.4, GridUnitType.Star),
                    options: new TemplateColumnOptions<ReconcilePreviewItem>
                    {
                        CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.MovedFile, y?.MovedFile),
                        CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.MovedFile, x?.MovedFile)
                    })
            }
        };

        this.WhenAnyValue(
                vm => vm.TextFilter,
                vm => vm.TypeFilter,
                vm => vm.PageSize)
            .Subscribe(_ =>
            {
                CurrentPage = 1;
                RefreshVisibleItems();
            });

        this.WhenAnyValue(vm => vm.VisibleItems.Count, vm => vm.TotalCount)
            .Subscribe(tuple => ResultTotals = $"{tuple.Item1} / {tuple.Item2}");

        this.WhenAnyValue(vm => vm.IsLoadingPreview)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(IsLoading)));

        this.WhenAnyValue(vm => vm.IsWorking)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(IsLoading)));
    }

    /// <summary>
    /// Gets the filtered page currently shown in the shared grid control.
    /// </summary>
    public ObservableCollection<ReconcilePreviewItem> VisibleItems { get; } = [];

    /// <summary>
    /// Gets the available type filter options.
    /// </summary>
    public ObservableCollection<string> TypeOptions { get; } = [];

    /// <summary>
    /// Gets the TreeDataGrid source shown in the dialog.
    /// </summary>
    public FlatTreeDataGridSource<ReconcilePreviewItem> PreviewSource { get; }

    /// <summary>
    /// Gets the reusable pending changelist selector for reconcile apply.
    /// </summary>
    public PendingChangelistSelectorViewModel ChangeTargetSelector { get; }

    /// <summary>
    /// Gets the reconcile request prepared by the dialog.
    /// </summary>
    public ReconcileRequest? ResultRequest { get; private set; }

    // God, it's so much shit
    [Reactive] private string _scopeSummary = string.Empty;
    [Reactive] private string _textFilter = string.Empty;
    [Reactive] private string _typeFilter = AllTypesOption;
    [Reactive] private int _currentPage = 1;
    [Reactive] private int _pageSize = 50;
    [Reactive] private int _totalCount;
    [Reactive] private string _resultTotals = string.Empty;
    [Reactive] private bool _useIgnoreRules = true;
    [Reactive] private bool _detectMoves = true;
    [Reactive] private bool _showFileNameOnly = true;
    [Reactive] private bool _isLoadingPreview;
    [Reactive] private string _loadingMessage = "Reconciling workspace...";
    [Reactive] private string _loadingDetails = string.Empty;
    [Reactive] private bool _previewProgressIndeterminate = true;
    [Reactive] private double _previewProgressValue;
    [Reactive] private int _editCount;
    [Reactive] private int _addCount;
    [Reactive] private int _deleteCount;
    [Reactive] private int _moveCount;
    [Reactive] private int _selectedCount;
    [Reactive] private string _actionFilter = ActionType.All.ToString();

    /// <inheritdoc/>
    public string HeaderText => "Offline Reconcile Preview";

    /// <inheritdoc/>
    /// <inheritdoc/>
    public string TextFilterWatermark => "Filter by file name, path, action, type, or move pair";

    /// <inheritdoc/>
    public string ActionFilterGroupName => "ReconcileDialogActionFilter";

    /// <inheritdoc/>
    public bool ShowTypeFilter => true;

    /// <inheritdoc/>
    public bool ShowActionFilter => true;

    /// <inheritdoc/>
    public bool ShowNameOnlyToggle => true;

    /// <inheritdoc/>
    public bool ShowResultTotals => true;

    /// <inheritdoc/>
    public bool CanUserSortColumns => true;

    /// <inheritdoc/>
    public bool EnableSmoothScroll => true;

    /// <inheritdoc/>
    public bool EnableFileContextMenu => false;

    /// <inheritdoc/>
    public bool EnableDiffOnDoubleTap => false;

    /// <inheritdoc/>
    public bool EnableDragDrop => false;

    /// <inheritdoc/>
    public bool EnableDropTarget => false;

    /// <inheritdoc/>
    public string DragDropControlId => string.Empty;

    /// <inheritdoc/>
    public string DropTargetAcceptedTypes => string.Empty;

    /// <inheritdoc/>
    public string PageSizeOptions => "25, 50, 100, 250";

    /// <inheritdoc/>
    public bool IsLoading => IsLoadingPreview || IsWorking;

    /// <inheritdoc/>
    public ITreeDataGridSource? GridSource => PreviewSource;

    /// <inheritdoc/>
    public IReadOnlyList<string> AvailableTypeOptions => TypeOptions;

    /// <inheritdoc/>
    public ICommand ActionFilterCommand => OnlyFilterCommand;

    /// <inheritdoc/>
    public ICommand TypeFilterCommand => ApplyTypeFilterCommand;

    /// <inheritdoc/>
    public ICommand LoadPageCommand => ChangePageCommand;

    /// <inheritdoc/>
    public ICommand? RowDoubleTapCommand => null;

    /// <summary>
    /// Gets the current selection summary.
    /// </summary>
    public string SelectedSummary =>
        SelectedCount == 0
            ? "Nothing selected"
            : $"{SelectedCount} file(s) selected";

    /// <summary>
    /// Gets the current scope line displayed in the dialog header.
    /// </summary>
    public string ScopeLine =>
        string.IsNullOrWhiteSpace(ScopeSummary)
            ? "No reconcile scope"
            : ScopeSummary;

    /// <summary>
    /// Initializes the dialog for the provided local paths.
    /// </summary>
    public void Prepare(IReadOnlyList<string> localPaths)
    {
        _scopePaths.Clear();
        _scopePaths.AddRange(localPaths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase));

        ScopeSummary = _scopePaths.Count switch
        {
            0 => "No reconcile scope selected",
            1 => _scopePaths[0],
            _ => $"{_scopePaths.Count} workspace targets"
        };
    }

    /// <summary>
    /// Initializes the dialog for the prepared local paths.
    /// </summary>
    public async Task InitializeAsync(string? preferredChangeId = null)
    {
        await ChangeTargetSelector.InitializeAsync(
            preferredChangeId,
            pickerTitle: "Apply Reconcile To Changelist",
            confirmText: "Use Changelist",
            allowCreate: true,
            includeDefault: true);
        await RefreshPreviewAsync();
    }

    /// <summary>
    /// Applies an action-only filter and refreshes the grid.
    /// </summary>
    /// <param name="action">The action filter to apply.</param>
    [ReactiveCommand]
    public void OnlyFilter(string action)
    {
        ActionFilter = action;
        RefreshVisibleItems();
    }

    /// <summary>
    /// Applies a file type filter and refreshes the grid.
    /// </summary>
    /// <param name="type">The type filter to apply.</param>
    [ReactiveCommand]
    public void ApplyTypeFilter(string type)
    {
        TypeFilter = type;
        RefreshVisibleItems();
    }

    [ReactiveCommand]
    private void ChangePage(int pageNumber)
    {
        CurrentPage = Math.Max(1, pageNumber);
        RefreshVisibleItems();
    }

    [ReactiveCommand]
    private async Task RefreshPreview()
    {
        await RefreshPreviewAsync();
    }

    [ReactiveCommand]
    private void SelectVisible()
    {
        foreach (ReconcilePreviewItem item in VisibleItems)
        {
            item.IsSelected = true;
        }
    }

    [ReactiveCommand]
    private void ClearVisible()
    {
        foreach (ReconcilePreviewItem item in VisibleItems)
        {
            item.IsSelected = false;
        }
    }

    [ReactiveCommand]
    private void InvertVisible()
    {
        foreach (ReconcilePreviewItem item in VisibleItems)
        {
            item.IsSelected = !item.IsSelected;
        }
    }

    protected override async Task<bool> ValidateAsync()
    {
        if (_scopePaths.Count == 0)
        {
            await _notificationService.NotifyWarning("No workspace paths were provided for reconcile.", "Reconcile");
            return false;
        }

        if (_allItems.Count == 0)
        {
            await _notificationService.NotifyInfo("No offline differences were found in the selected scope.", "Reconcile");
            return false;
        }

        if (!_allItems.Any(item => item.IsSelected))
        {
            await _notificationService.NotifyWarning("Select at least one item to reconcile.", "Reconcile");
            return false;
        }

        if (string.IsNullOrWhiteSpace(ChangeTargetSelector.SelectedChangeId))
        {
            await _notificationService.NotifyWarning("Select a pending changelist target.", "Reconcile");
            return false;
        }

        return true;
    }

    protected override async Task<bool> OnOKAsync()
    {
        if (!await ValidateAsync())
        {
            return false;
        }

        List<ReconcilePreviewItem> selectedItems = _allItems
            .Where(item => item.IsSelected)
            .ToList();

        IReadOnlyList<string> selectedPaths = selectedItems
            .Select(item => item.LocalPath)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        bool includeEdits = selectedItems.Any(static item => item.IsEdit);
        bool includeAdds = selectedItems.Any(static item => item.IsAdd);
        bool includeDeletes = selectedItems.Any(static item => item.IsDelete);

        string? targetChange = ChangeTargetSelector.SelectedChangeId;
        if (string.Equals(targetChange, "default", StringComparison.OrdinalIgnoreCase))
        {
            targetChange = null;
        }

        ResultRequest = new ReconcileRequest
        {
            LocalPaths = selectedPaths,
            IncludeEdits = includeEdits,
            IncludeAdds = includeAdds,
            IncludeDeletes = includeDeletes,
            UseIgnoreRules = UseIgnoreRules,
            DetectMoves = DetectMoves,
            ChangeId = targetChange,
            SelectedCount = selectedItems.Count
        };

        DialogResult = true;
        Close();
        return true;
    }

    private async Task RefreshPreviewAsync()
    {
        IsLoadingPreview = true;
        try
        {
            ClearLoadedItems();
            ApplyPreviewProgress(new ReconcilePreviewProgress
            {
                Phase = ReconcilePreviewPhase.Scanning,
                Description = "Reconciling workspace..."
            });

            IReadOnlyList<ReconcilePreviewRecord> previewRecords = await LoadPreviewWithProgressAsync();

            foreach (ReconcilePreviewRecord previewRecord in previewRecords)
            {
                var item = new ReconcilePreviewItem(previewRecord);
                item.PropertyChanged += OnPreviewItemPropertyChanged;
                _allItems.Add(item);
            }

            RefreshTypeOptions();
            RefreshVisibleItems();
            RecalculateSummaries();
        }
        finally
        {
            ApplyPreviewProgress(new ReconcilePreviewProgress
            {
                Phase = ReconcilePreviewPhase.Completed,
                Description = _allItems.Count == 0
                    ? "No offline differences found."
                    : $"Preview ready with {_allItems.Count} item(s)."
            });
            IsLoadingPreview = false;
        }
    }

    private async Task<IReadOnlyList<ReconcilePreviewRecord>> LoadPreviewWithProgressAsync()
    {
        var accumulator = new ReconcilePreviewProgressAccumulator();
        long lastVersion = -1;

        using var samplingTimer = new System.Timers.Timer(100);
        samplingTimer.AutoReset = true;
        samplingTimer.Elapsed += (_, _) =>
        {
            long currentVersion = accumulator.Version;
            if (currentVersion == lastVersion)
            {
                return;
            }

            lastVersion = currentVersion;
            ReconcilePreviewProgress snapshot = accumulator.GetSnapshot();
            Dispatcher.UIThread.Post(() => ApplyPreviewProgress(snapshot));
        };

        samplingTimer.Start();
        try
        {
            return await _perforceService.StatusPreviewWithAccumulatorAsync(
                _scopePaths,
                accumulator,
                includeEdits: true,
                includeAdds: true,
                includeDeletes: true,
                useIgnoreFile: UseIgnoreRules,
                detectMoves: DetectMoves,
                minimizeDigest: true,
                parallelism: 4);
        }
        finally
        {
            samplingTimer.Stop();
            ApplyPreviewProgress(accumulator.GetSnapshot());
        }
    }

    private void ClearLoadedItems()
    {
        foreach (ReconcilePreviewItem item in _allItems)
        {
            item.PropertyChanged -= OnPreviewItemPropertyChanged;
        }

        _allItems.Clear();
        VisibleItems.Clear();
        TotalCount = 0;
        ResultTotals = string.Empty;
        ResetTypeOptions();
        RecalculateSummaries();
    }

    private void RefreshTypeOptions()
    {
        List<string> types = _allItems
            .Select(item => item.Type)
            .Where(type => !string.IsNullOrWhiteSpace(type))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(type => type, StringComparer.OrdinalIgnoreCase)
            .ToList();

        TypeOptions.Clear();
        TypeOptions.Add(AllTypesOption);
        foreach (string type in types)
        {
            TypeOptions.Add(type);
        }

        if (!TypeOptions.Contains(TypeFilter, StringComparer.OrdinalIgnoreCase))
        {
            TypeFilter = AllTypesOption;
        }
    }

    private void ResetTypeOptions()
    {
        TypeOptions.Clear();
        TypeOptions.Add(AllTypesOption);
        TypeFilter = AllTypesOption;
    }

    private void RefreshVisibleItems()
    {
        List<ReconcilePreviewItem> filteredItems = _allItems
            .Where(MatchesFilter)
            .ToList();

        TotalCount = filteredItems.Count;

        int totalPages = Math.Max(1, (int)Math.Ceiling((double)Math.Max(TotalCount, 1) / PageSize));
        if (CurrentPage > totalPages)
        {
            CurrentPage = totalPages;
        }

        IReadOnlyList<ReconcilePreviewItem> pagedItems = filteredItems
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        VisibleItems.Clear();
        VisibleItems.AddRange(pagedItems);
    }

    private bool MatchesFilter(ReconcilePreviewItem item)
    {
        if (!string.IsNullOrWhiteSpace(TextFilter))
        {
            string filter = TextFilter.Trim();
            bool matchesText = MatchesTextFilter(item, filter);
            if (!matchesText)
            {
                return false;
            }
        }

        string action = GetItemAction(item);
        if (!string.IsNullOrEmpty(ActionFilter) &&
            !ActionFilter.Equals(ActionType.All.ToString(), StringComparison.OrdinalIgnoreCase) &&
            !action.Equals(ActionFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(TypeFilter)
            && !string.Equals(TypeFilter, AllTypesOption, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(item.Type, TypeFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    internal static bool MatchesTextFilter(ReconcilePreviewItem item, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return true;
        }

        return item.LocalPath.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.FileName.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.Folder.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.DepotFile.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.Action.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.Type.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.Category.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.MovedFile.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private void OnPreviewItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReconcilePreviewItem.IsSelected))
        {
            RecalculateSummaries();
        }
    }

    private void RecalculateSummaries()
    {
        EditCount = _allItems.Count(static item => item.IsEdit);
        AddCount = _allItems.Count(static item => item.IsAdd);
        DeleteCount = _allItems.Count(static item => item.IsDelete);
        MoveCount = _allItems.Count(static item => item.IsMove);
        SelectedCount = _allItems.Count(static item => item.IsSelected);
        this.RaisePropertyChanged(nameof(SelectedSummary));
        this.RaisePropertyChanged(nameof(ScopeLine));
    }

    private void ApplyPreviewProgress(ReconcilePreviewProgress progress)
    {
        LoadingMessage = BuildPreviewProgressMessage(progress);
        LoadingDetails = BuildPreviewProgressDetails(progress);

        if (progress.ItemsTotal > 0)
        {
            PreviewProgressIndeterminate = false;
            PreviewProgressValue = Math.Clamp(
                progress.ItemsCompleted * 100.0 / progress.ItemsTotal,
                0,
                100);
            return;
        }

        PreviewProgressIndeterminate = true;
        PreviewProgressValue = 0;
    }

    private static string BuildPreviewProgressMessage(ReconcilePreviewProgress progress)
    {
        if (progress.Phase == ReconcilePreviewPhase.Completed)
        {
            return "Reconcile preview complete";
        }

        string description = progress.Description?.Trim() ?? string.Empty;
        if (progress.ItemsTotal > 0)
        {
            if (description.Contains("match", StringComparison.OrdinalIgnoreCase))
            {
                return $"Matching files {progress.ItemsCompleted} of {progress.ItemsTotal}";
            }

            return $"Reconciling files {progress.ItemsCompleted} of {progress.ItemsTotal}";
        }

        if (!string.IsNullOrWhiteSpace(description))
        {
            return description;
        }

        return progress.Phase switch
        {
            ReconcilePreviewPhase.Matching => "Matching moved files...",
            ReconcilePreviewPhase.Reconciling => "Reconciling workspace...",
            _ => "Scanning workspace..."
        };
    }

    private static string BuildPreviewProgressDetails(ReconcilePreviewProgress progress)
    {
        if (!string.IsNullOrWhiteSpace(progress.Description)
            && !string.Equals(progress.Description, BuildPreviewProgressMessage(progress), StringComparison.Ordinal))
        {
            return progress.Description;
        }

        return progress.Phase switch
        {
            ReconcilePreviewPhase.Matching => "Comparing candidate adds and deletes for move pairing.",
            ReconcilePreviewPhase.Completed => string.Empty,
            _ => "Collecting offline edits, adds, deletes, and move candidates."
        };
    }

    public string GetItemAction(ReconcilePreviewItem item) =>
        item.Action.Replace("/", "", StringComparison.OrdinalIgnoreCase);
    
}

/// <summary>
/// Selectable row shown in the reconcile preview grid.
/// </summary>
public partial class ReconcilePreviewItem : ReactiveObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ReconcilePreviewItem"/> class.
    /// </summary>
    public ReconcilePreviewItem(ReconcilePreviewRecord record)
    {
        Action = record.Action;
        Category = record.Category;
        DepotFile = record.DepotFile;
        FileName = record.FileName;
        Folder = record.Folder;
        LocalPath = record.LocalPath;
        MovedFile = record.MovedFile;
        Revision = string.IsNullOrWhiteSpace(record.Rev) ? record.HaveRev : record.Rev;
        Type = string.IsNullOrWhiteSpace(record.Type) ? "unknown" : record.Type;
    }

    [Reactive] private bool _isSelected = true;
    [Reactive] private string _action = string.Empty;
    [Reactive] private string _category = string.Empty;
    [Reactive] private string _depotFile = string.Empty;
    [Reactive] private string _fileName = string.Empty;
    [Reactive] private string _folder = string.Empty;
    [Reactive] private string _localPath = string.Empty;
    [Reactive] private string _movedFile = string.Empty;
    [Reactive] private string _revision = string.Empty;
    [Reactive] private string _type = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the action is an edit reconcile.
    /// </summary>
    public bool IsEdit => string.Equals(Category, "Edit", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets a value indicating whether the action is an add reconcile.
    /// </summary>
    public bool IsAdd =>
        string.Equals(Category, "Add", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Action, "move/add", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets a value indicating whether the action is a delete reconcile.
    /// </summary>
    public bool IsDelete =>
        string.Equals(Category, "Delete", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Action, "move/delete", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets a value indicating whether the action participates in a move pair.
    /// </summary>
    public bool IsMove => string.Equals(Category, "Move", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Request returned by the reconcile dialog after the user confirms selection.
/// </summary>
public sealed class ReconcileRequest
{
    /// <summary>
    /// Gets or sets the workspace-local paths to reconcile.
    /// </summary>
    public IReadOnlyList<string> LocalPaths { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether edit detection is enabled.
    /// </summary>
    public bool IncludeEdits { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether add detection is enabled.
    /// </summary>
    public bool IncludeAdds { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether delete detection is enabled.
    /// </summary>
    public bool IncludeDeletes { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether P4IGNORE rules should be honored.
    /// </summary>
    public bool UseIgnoreRules { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether move pairing should be enabled.
    /// </summary>
    public bool DetectMoves { get; set; }

    /// <summary>
    /// Gets or sets the target pending changelist, or null for default.
    /// </summary>
    public string? ChangeId { get; set; }

    /// <summary>
    /// Gets or sets the number of selected preview rows.
    /// </summary>
    public int SelectedCount { get; set; }
}

/// <summary>
/// Result returned by the reconcile dialog.
/// </summary>
public sealed class ReconcileDialogResult
{
    /// <summary>
    /// Gets or sets a value indicating whether reconcile was confirmed and applied.
    /// </summary>
    public bool Confirmed { get; set; }

    /// <summary>
    /// Gets or sets the reconcile request chosen by the user.
    /// </summary>
    public ReconcileRequest? Request { get; set; }
}
