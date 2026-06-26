using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using DynamicData;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using B4U.ViewModels.Tools;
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
/// Identifies the source type for an undo operation.
/// </summary>
public enum ChangeUndoSourceKind
{
    /// <summary>
    /// Undo all changes from one submitted changelist.
    /// </summary>
    SubmittedChange,

    /// <summary>
    /// Undo revisions from one depot file.
    /// </summary>
    DepotFile
}

/// <summary>
/// File revision scope used when undoing a single depot file.
/// </summary>
public enum FileUndoMode
{
    /// <summary>
    /// Undo only the selected revision while keeping subsequent revisions.
    /// </summary>
    SingleRevision,

    /// <summary>
    /// Undo a user-selected inclusive revision range.
    /// </summary>
    RevisionRange,

    /// <summary>
    /// Undo from the selected revision through the current head revision.
    /// </summary>
    SelectedToHead
}

/// <summary>
/// Dialog view model for previewing and saving an undo operation.
/// </summary>
public partial class ChangeUndoDialogViewModel : DialogViewModelBase, IFlatFileGridViewModel
{
    private const int LargeChangePreviewThreshold = 1000;
    private const string AllTypesOption = "All";
    private readonly PerforceService _perforceService;
    private readonly List<ChangeUndoPreviewItem> _allItems = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeUndoDialogViewModel"/> class.
    /// </summary>
    public ChangeUndoDialogViewModel(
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
            PickerTitle = "Save Undo To Changelist",
            ConfirmText = "Use Changelist"
        };

        TypeOptions.Add(AllTypesOption);

        PreviewSource = new FlatTreeDataGridSource<ChangeUndoPreviewItem>(VisibleItems)
        {
            Columns =
            {
                new TemplateColumn<ChangeUndoPreviewItem>(
                    "Action",
                    "ActionCell",
                    width: new GridLength(72),
                    options: new TemplateColumnOptions<ChangeUndoPreviewItem>
                    {
                        CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Action, y?.Action),
                        CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Action, x?.Action)
                    }),
                new TemplateColumn<ChangeUndoPreviewItem>(
                    "Depot File",
                    "PathCell",
                    width: new GridLength(3, GridUnitType.Star),
                    options: new TemplateColumnOptions<ChangeUndoPreviewItem>
                    {
                        CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.DepotFile, y?.DepotFile),
                        CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.DepotFile, x?.DepotFile)
                    }),
                new TextColumn<ChangeUndoPreviewItem, string>(
                    "Rev",
                    static x => x.Revision,
                    width: new GridLength(70)),
                new TemplateColumn<ChangeUndoPreviewItem>(
                    "Type",
                    "TypeCell",
                    width: new GridLength(120),
                    options: new TemplateColumnOptions<ChangeUndoPreviewItem>
                    {
                        CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Type, y?.Type),
                        CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Type, x?.Type)
                    }),
                new TemplateColumn<ChangeUndoPreviewItem>(
                    "Message",
                    "MessageCell",
                    width: new GridLength(2, GridUnitType.Star),
                    options: new TemplateColumnOptions<ChangeUndoPreviewItem>
                    {
                        CompareAscending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Message, y?.Message),
                        CompareDescending = static (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Message, x?.Message)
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

        this.WhenAnyValue(
                vm => vm.SourceKind,
                vm => vm.FileMode,
                vm => vm.RangeStartRevision,
                vm => vm.RangeEndRevision)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(IsFileUndo));
                this.RaisePropertyChanged(nameof(IsRevisionRangeMode));
                this.RaisePropertyChanged(nameof(SourceFileSummary));
                this.RaisePropertyChanged(nameof(FooterText));
            });
    }

    /// <summary>
    /// Gets the pending changelist selector used as the undo target.
    /// </summary>
    public PendingChangelistSelectorViewModel ChangeTargetSelector { get; }

    /// <summary>
    /// Gets the visible preview rows.
    /// </summary>
    public ObservableCollection<ChangeUndoPreviewItem> VisibleItems { get; } = [];

    /// <summary>
    /// Gets the available file type filters.
    /// </summary>
    public ObservableCollection<string> TypeOptions { get; } = [];

    /// <summary>
    /// Gets the TreeDataGrid source.
    /// </summary>
    public FlatTreeDataGridSource<ChangeUndoPreviewItem> PreviewSource { get; }

    /// <summary>
    /// Gets the request prepared by the dialog after confirmation.
    /// </summary>
    public ChangeUndoRequest? ResultRequest { get; private set; }

    [Reactive] private ChangeRecord _sourceChange = new();
    [Reactive] private ChangeUndoSourceKind _sourceKind = ChangeUndoSourceKind.SubmittedChange;
    [Reactive] private FileUndoMode _fileMode = FileUndoMode.SingleRevision;
    [Reactive] private string _sourceDepotFile = string.Empty;
    [Reactive] private long _sourceRevision;
    [Reactive] private long _rangeStartRevision;
    [Reactive] private long _rangeEndRevision;
    [Reactive] private string _dialogTitle = "Undo Submitted Change";
    [Reactive] private string _sourceSummary = "No submitted changelist selected";
    [Reactive] private string _sourceDescription = string.Empty;
    [Reactive] private string _textFilter = string.Empty;
    [Reactive] private string _typeFilter = AllTypesOption;
    [Reactive] private int _currentPage = 1;
    [Reactive] private int _pageSize = 50;
    [Reactive] private int _totalCount;
    [Reactive] private string _resultTotals = string.Empty;
    [Reactive] private bool _showFileNameOnly = true;
    [Reactive] private bool _isLoadingPreview;
    [Reactive] private string _loadingMessage = "Loading undo preview...";
    [Reactive] private string _previewStatus = "Preview has not been loaded.";
    [Reactive] private bool _isLargeChange;
    [Reactive] private int _sourceFileCount;
    [Reactive] private int _previewFileCount;
    [Reactive] private int _issueCount;
    [Reactive] private string _actionFilter = ActionType.All.ToString();

    /// <inheritdoc/>
    public string HeaderText => "Undo Preview";

    /// <inheritdoc/>
    public string TextFilterWatermark => "Filter by file name, depot path, action, type, or message";

    /// <inheritdoc/>
    public string ActionFilterGroupName => "ChangeUndoDialogActionFilter";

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
    /// Gets a summary for the source changelist size.
    /// </summary>
    public string SourceFileSummary =>
        IsFileUndo
            ? BuildFileSourceSummary()
            : SourceFileCount <= 0
                ? "File count unavailable"
                : $"{SourceFileCount} submitted file(s)";

    /// <summary>
    /// Gets a value indicating whether the dialog is undoing a single depot file.
    /// </summary>
    public bool IsFileUndo => SourceKind == ChangeUndoSourceKind.DepotFile;

    /// <summary>
    /// Gets a value indicating whether range revision fields should be visible.
    /// </summary>
    public bool IsRevisionRangeMode => IsFileUndo && FileMode == FileUndoMode.RevisionRange;

    /// <summary>
    /// Gets footer text describing the apply behavior.
    /// </summary>
    public string FooterText => IsFileUndo
        ? "Undo will open reverse file changes in the selected pending changelist."
        : "Undo will open reverse changes in the selected pending changelist.";

    /// <summary>
    /// Initializes the dialog source.
    /// </summary>
    public void Prepare(ChangeRecord sourceChange)
    {
        SourceKind = ChangeUndoSourceKind.SubmittedChange;
        DialogTitle = "Undo Submitted Change";
        SourceChange = sourceChange ?? new ChangeRecord();
        SourceSummary = string.IsNullOrWhiteSpace(SourceChange.Change)
            ? "No submitted changelist selected"
            : $"CL {SourceChange.Change} by {SourceChange.User}@{SourceChange.Client}";
        SourceDescription = BuildDescriptionLine(SourceChange.Desc);
        this.RaisePropertyChanged(nameof(IsFileUndo));
        this.RaisePropertyChanged(nameof(IsRevisionRangeMode));
        this.RaisePropertyChanged(nameof(FooterText));
    }

    /// <summary>
    /// Initializes the dialog for undoing revisions from one depot file.
    /// </summary>
    public void Prepare(FileHistoryRowViewModel sourceFile)
    {
        if (sourceFile == null)
        {
            SourceKind = ChangeUndoSourceKind.DepotFile;
            DialogTitle = "Undo Depot File";
            SourceSummary = "No depot file selected";
            SourceDescription = string.Empty;
            SourceDepotFile = string.Empty;
            SourceRevision = 0;
            return;
        }

        SourceKind = ChangeUndoSourceKind.DepotFile;
        FileMode = FileUndoMode.SingleRevision;
        DialogTitle = "Undo Depot File";
        SourceDepotFile = sourceFile.DepotFile;
        SourceRevision = sourceFile.Revision;
        RangeStartRevision = sourceFile.Revision;
        RangeEndRevision = sourceFile.Revision;
        SourceSummary = $"{sourceFile.DepotFile}#{sourceFile.Revision}";
        SourceDescription = $"CL {sourceFile.Change} by {sourceFile.User} - {BuildDescriptionLine(sourceFile.Description)}";
        SourceFileCount = 1;
        IsLargeChange = false;
        this.RaisePropertyChanged(nameof(IsFileUndo));
        this.RaisePropertyChanged(nameof(IsRevisionRangeMode));
        this.RaisePropertyChanged(nameof(SourceFileSummary));
        this.RaisePropertyChanged(nameof(FooterText));
    }

    /// <summary>
    /// Loads target changelists and, for small submitted changes, the undo preview.
    /// </summary>
    public async Task InitializeAsync(string? preferredChangeId = null)
    {
        await ChangeTargetSelector.InitializeAsync(
            preferredChangeId,
            pickerTitle: "Save Undo To Changelist",
            confirmText: "Use Changelist",
            allowCreate: true,
            includeDefault: true);

        await LoadSourceFileCountAsync();
        if (!IsLargeChange)
        {
            await RefreshPreviewAsync();
        }
        else
        {
            PreviewStatus = $"CL {SourceChange.Change} contains {SourceFileCount} file(s). Preview is available when needed.";
        }
    }

    /// <summary>
    /// Applies an action-only filter and refreshes the visible preview rows.
    /// </summary>
    [ReactiveCommand]
    public void OnlyFilter(string action)
    {
        ActionFilter = action;
        RefreshVisibleItems();
    }

    /// <summary>
    /// Applies a file type filter and refreshes the visible preview rows.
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

    protected override async Task<bool> ValidateAsync()
    {
        if (SourceKind == ChangeUndoSourceKind.SubmittedChange && string.IsNullOrWhiteSpace(SourceChange.Change))
        {
            await _notificationService.NotifyWarning("No submitted changelist was selected.", "Undo Changes");
            return false;
        }

        if (SourceKind == ChangeUndoSourceKind.DepotFile)
        {
            if (string.IsNullOrWhiteSpace(SourceDepotFile) || SourceRevision <= 0)
            {
                await _notificationService.NotifyWarning("No depot file revision was selected.", "Undo Changes");
                return false;
            }

            if (FileMode == FileUndoMode.RevisionRange
                && (RangeStartRevision <= 0 || RangeEndRevision <= 0 || RangeStartRevision > RangeEndRevision))
            {
                await _notificationService.NotifyWarning("Enter a valid inclusive revision range.", "Undo Changes");
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(ChangeTargetSelector.SelectedChangeId))
        {
            await _notificationService.NotifyWarning("Select a pending changelist target.", "Undo Changes");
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

        string? targetChange = ChangeTargetSelector.SelectedChangeId;
        if (string.Equals(targetChange, "default", StringComparison.OrdinalIgnoreCase))
        {
            targetChange = null;
        }

        ResultRequest = new ChangeUndoRequest
        {
            SourceChange = SourceChange,
            SourceKind = SourceKind,
            SourceDepotFile = SourceDepotFile,
            SourceRevision = SourceRevision,
            FileMode = FileMode,
            RangeStartRevision = RangeStartRevision,
            RangeEndRevision = RangeEndRevision,
            SourceSpec = BuildUndoSourceSpec(),
            TargetChangeId = targetChange,
            PreviewCount = PreviewFileCount,
            SourceFileCount = SourceFileCount,
            PreviewRecords = _allItems
                .Where(static item => !string.IsNullOrWhiteSpace(item.DepotFile))
                .Select(static item => item.ToRecord())
                .ToList()
        };

        DialogResult = true;
        Close();
        return true;
    }

    private async Task LoadSourceFileCountAsync()
    {
        if (IsFileUndo)
        {
            SourceFileCount = 1;
            IsLargeChange = false;
            this.RaisePropertyChanged(nameof(SourceFileSummary));
            return;
        }

        if (string.IsNullOrWhiteSpace(SourceChange.Change))
        {
            SourceFileCount = 0;
            IsLargeChange = false;
            return;
        }

        try
        {
            IReadOnlyList<DescribeRecord> records = await _perforceService.DescribeAsync([SourceChange.Change], int.MaxValue);
            SourceFileCount = records.FirstOrDefault()?.Files.Count ?? 0;
            IsLargeChange = SourceFileCount > LargeChangePreviewThreshold;
            this.RaisePropertyChanged(nameof(SourceFileSummary));
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to load source file count for undo CL {ChangeId}", SourceChange.Change);
            SourceFileCount = 0;
            IsLargeChange = false;
            this.RaisePropertyChanged(nameof(SourceFileSummary));
        }
    }

    private async Task RefreshPreviewAsync()
    {
        string sourceSpec = BuildUndoSourceSpec();
        if (string.IsNullOrWhiteSpace(sourceSpec))
        {
            return;
        }

        IsLoadingPreview = true;
        LoadingMessage = IsFileUndo
            ? $"Previewing undo for {sourceSpec}..."
            : $"Previewing undo for CL {SourceChange.Change}...";
        try
        {
            ClearLoadedItems();
            UndoResult result = IsFileUndo
                ? await _perforceService.PreviewUndoFileAsync(sourceSpec)
                : await _perforceService.PreviewUndoChangeAsync(SourceChange.Change);
            foreach (UndoPreviewRecord record in result.Records)
            {
                var item = new ChangeUndoPreviewItem(record);
                item.PropertyChanged += OnPreviewItemPropertyChanged;
                _allItems.Add(item);
            }

            PreviewFileCount = result.AffectedCount;
            IssueCount = result.Issues.Count;
            PreviewStatus = result.HasErrors
                ? "Preview completed with errors."
                : PreviewFileCount == 0
                    ? "Preview completed with no file changes reported."
                    : $"Preview found {PreviewFileCount} file(s) to open for undo.";

            RefreshTypeOptions();
            RefreshVisibleItems();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to preview undo for {UndoSource}", sourceSpec);
            await _notificationService.NotifyError(ex, "Undo preview failed");
            PreviewStatus = "Preview failed.";
        }
        finally
        {
            IsLoadingPreview = false;
        }
    }

    private void ClearLoadedItems()
    {
        foreach (ChangeUndoPreviewItem item in _allItems)
        {
            item.PropertyChanged -= OnPreviewItemPropertyChanged;
        }

        _allItems.Clear();
        VisibleItems.Clear();
        TotalCount = 0;
        PreviewFileCount = 0;
        IssueCount = 0;
        ResultTotals = string.Empty;
        ResetTypeOptions();
    }

    private void RefreshTypeOptions()
    {
        List<string> types = _allItems
            .Select(static item => item.Type)
            .Where(static type => !string.IsNullOrWhiteSpace(type))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static type => type, StringComparer.OrdinalIgnoreCase)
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
        List<ChangeUndoPreviewItem> filteredItems = _allItems
            .Where(MatchesFilter)
            .ToList();

        TotalCount = filteredItems.Count;
        int totalPages = Math.Max(1, (int)Math.Ceiling((double)Math.Max(TotalCount, 1) / PageSize));
        if (CurrentPage > totalPages)
        {
            CurrentPage = totalPages;
        }

        IReadOnlyList<ChangeUndoPreviewItem> pagedItems = filteredItems
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        VisibleItems.Clear();
        VisibleItems.AddRange(pagedItems);
    }

    private bool MatchesFilter(ChangeUndoPreviewItem item)
    {
        if (!string.IsNullOrWhiteSpace(TextFilter)
            && !MatchesTextFilter(item, TextFilter.Trim()))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(ActionFilter)
            && !ActionFilter.Equals(ActionType.All.ToString(), StringComparison.OrdinalIgnoreCase)
            && !item.Action.Equals(ActionFilter, StringComparison.OrdinalIgnoreCase))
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

    internal static bool MatchesTextFilter(ChangeUndoPreviewItem item, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return true;
        }

        return item.DepotFile.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.FileName.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.Action.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.Type.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.Message.Contains(filter, StringComparison.OrdinalIgnoreCase)
               || item.Severity.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private void OnPreviewItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName))
        {
            RefreshVisibleItems();
        }
    }

    private static string BuildDescriptionLine(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return "No description";
        }

        string firstLine = description
            .Replace(Environment.NewLine, "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?
            .Trim() ?? string.Empty;

        return firstLine.Length <= 140
            ? firstLine
            : $"{firstLine[..140]}...";
    }

    private string BuildUndoSourceSpec()
    {
        if (!IsFileUndo)
        {
            return string.IsNullOrWhiteSpace(SourceChange.Change)
                ? string.Empty
                : $"@{SourceChange.Change.Trim()}";
        }

        if (string.IsNullOrWhiteSpace(SourceDepotFile) || SourceRevision <= 0)
        {
            return string.Empty;
        }

        return BuildFileUndoSourceSpec(SourceDepotFile, SourceRevision, FileMode, RangeStartRevision, RangeEndRevision);
    }

    internal static string BuildFileUndoSourceSpec(
        string depotFile,
        long selectedRevision,
        FileUndoMode mode,
        long rangeStartRevision,
        long rangeEndRevision)
    {
        if (string.IsNullOrWhiteSpace(depotFile) || selectedRevision <= 0)
        {
            return string.Empty;
        }

        return mode switch
        {
            FileUndoMode.RevisionRange => $"{depotFile}#{rangeStartRevision},#{rangeEndRevision}",
            FileUndoMode.SelectedToHead => $"{depotFile}#{selectedRevision},#head",
            _ => $"{depotFile}#{selectedRevision},#{selectedRevision}"
        };
    }

    private string BuildFileSourceSummary()
    {
        if (string.IsNullOrWhiteSpace(SourceDepotFile) || SourceRevision <= 0)
        {
            return "No depot file selected";
        }

        return FileMode switch
        {
            FileUndoMode.RevisionRange => $"Undo revisions {RangeStartRevision} through {RangeEndRevision}",
            FileUndoMode.SelectedToHead => $"Undo revisions {SourceRevision} through head",
            _ => $"Undo revision {SourceRevision}"
        };
    }
}

/// <summary>
/// Selectable row shown in the undo preview grid.
/// </summary>
public partial class ChangeUndoPreviewItem : ReactiveObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeUndoPreviewItem"/> class.
    /// </summary>
    public ChangeUndoPreviewItem(UndoPreviewRecord record)
    {
        DepotFile = record.DepotFile;
        Revision = record.Revision;
        Action = string.IsNullOrWhiteSpace(record.Action) ? "integrate" : record.Action;
        Type = record.Type;
        Message = record.Message;
        Severity = record.Severity;
        FileName = string.IsNullOrWhiteSpace(record.DepotFile)
            ? string.Empty
            : record.DepotFile.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? record.DepotFile;
    }

    [Reactive] private string _depotFile = string.Empty;
    [Reactive] private string _revision = string.Empty;
    [Reactive] private string _action = string.Empty;
    [Reactive] private string _type = string.Empty;
    [Reactive] private string _message = string.Empty;
    [Reactive] private string _severity = string.Empty;
    [Reactive] private string _fileName = string.Empty;

    /// <summary>
    /// Creates a Perforce record copy from this preview row.
    /// </summary>
    public UndoPreviewRecord ToRecord() => new()
    {
        DepotFile = DepotFile,
        Revision = Revision,
        Action = Action,
        Type = Type,
        Message = Message,
        Severity = Severity
    };
}

/// <summary>
/// Request returned by the submitted changelist undo dialog.
/// </summary>
public sealed class ChangeUndoRequest
{
    /// <summary>
    /// Gets or sets the submitted changelist to undo.
    /// </summary>
    public ChangeRecord SourceChange { get; set; } = new();

    /// <summary>
    /// Gets or sets the source kind selected by the dialog.
    /// </summary>
    public ChangeUndoSourceKind SourceKind { get; set; } = ChangeUndoSourceKind.SubmittedChange;

    /// <summary>
    /// Gets or sets the depot file being undone for file-scoped undo.
    /// </summary>
    public string SourceDepotFile { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the selected source revision for file-scoped undo.
    /// </summary>
    public long SourceRevision { get; set; }

    /// <summary>
    /// Gets or sets the file undo mode.
    /// </summary>
    public FileUndoMode FileMode { get; set; } = FileUndoMode.SingleRevision;

    /// <summary>
    /// Gets or sets the inclusive starting revision for range file undo.
    /// </summary>
    public long RangeStartRevision { get; set; }

    /// <summary>
    /// Gets or sets the inclusive ending revision for range file undo.
    /// </summary>
    public long RangeEndRevision { get; set; }

    /// <summary>
    /// Gets or sets the Perforce undo source spec.
    /// </summary>
    public string SourceSpec { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the target pending changelist, or null for default.
    /// </summary>
    public string? TargetChangeId { get; set; }

    /// <summary>
    /// Gets or sets the number of submitted files in the source changelist when known.
    /// </summary>
    public int SourceFileCount { get; set; }

    /// <summary>
    /// Gets or sets the number of files reported by preview.
    /// </summary>
    public int PreviewCount { get; set; }

    /// <summary>
    /// Gets or sets the preview file records available before apply.
    /// </summary>
    public IReadOnlyList<UndoPreviewRecord> PreviewRecords { get; set; } = [];
}

/// <summary>
/// Result returned by the submitted changelist undo dialog.
/// </summary>
public sealed class ChangeUndoDialogResult
{
    /// <summary>
    /// Gets or sets a value indicating whether the dialog was confirmed.
    /// </summary>
    public bool Confirmed { get; set; }

    /// <summary>
    /// Gets or sets the undo request selected by the user.
    /// </summary>
    public ChangeUndoRequest? Request { get; set; }
}
