using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using B4U.Configuration;
using B4U.Models;
using B4U.Models.CodeReview;
using B4U.Services.Base;
using B4U.ViewModels;

namespace B4U.ViewModels.Tools.CodeReview;

/// <summary>
/// Sub-viewmodel for the Files Changed tab. Manages the version-pair selector,
/// file list, diff request construction, binary detection, and large-review warning state.
/// Owned by <see cref="CodeReviewDocumentViewModel"/>.
/// </summary>
public partial class CodeReviewFilesViewModel : ReactiveObject, IFlatFileGridViewModel
{
    private readonly ILogger _logger;
    private readonly ICodeReviewService _codeReviewService;

    [Reactive] private int _reviewId;
    [Reactive] private bool _isLoading;
    [Reactive] private string? _errorMessage;
    [Reactive] private bool _isLimited;
    [Reactive] private CodeReviewFileChange? _selectedFile;
    [Reactive] private CodeReviewVersionPair? _activeVersionPair;
    [Reactive] private int _selectedFromVersion;
    [Reactive] private int _selectedToVersion;
    [Reactive] private VersionOption? _selectedFromOption;
    [Reactive] private VersionOption? _selectedToOption;

    [Reactive] private DiffRequest? _activeDiffRequest;
    [Reactive] private string _selectedFileLabel = string.Empty;
    [Reactive] private bool _isBinarySelected;
    [Reactive] private string _textFilter = string.Empty;
    [Reactive] private string _typeFilter = "All";
    [Reactive] private bool _showFileNameOnly;
    [Reactive] private int _currentPage = 1;
    [Reactive] private int _pageSize = UserSettings.DefaultPageSizeValue;
    [Reactive] private int _totalCount;
    [Reactive] private string _resultTotals = string.Empty;
    [Reactive] private bool _isContentVisible = true;
    [Reactive] private string _actionFilter = "all";
    [Reactive] private bool _hideReadFiles;

    public ObservableCollection<CodeReviewFileChange> Files { get; } = new();
    public ObservableCollection<CodeReviewFileChange> DisplayableFiles { get; } = new();
    public ObservableCollection<VersionOption> FromVersionOptions { get; } = new();
    public ObservableCollection<VersionOption> ToVersionOptions { get; } = new();
    public ObservableCollection<string> TypeOptions { get; } = ["All"];
    public FlatTreeDataGridSource<CodeReviewFileChange> FilesSource { get; }

    /// <summary>
    /// Snapshot of versions from the loaded review detail. Set by the parent document VM.
    /// </summary>
    public IReadOnlyList<CodeReviewVersion> Versions { get; private set; } = [];
    public IReadOnlyList<CodeReviewThread> Threads { get; private set; } = [];

    public CodeReviewFilesViewModel(ILogger logger, ICodeReviewService codeReviewService)
    {
        _logger = logger;
        _codeReviewService = codeReviewService;
        FilesSource = BuildFilesSource();
        FilesSource.RowSelection!.SingleSelect = true;
        FilesSource.RowSelection.SelectionChanged += OnFileSelectionChanged;

        this.WhenAnyValue(vm => vm.SelectedFile)
            .Subscribe(OnSelectedFileChanged);

        this.WhenAnyValue(vm => vm.TextFilter, vm => vm.ActionFilter, vm => vm.TypeFilter, vm => vm.PageSize, vm => vm.HideReadFiles)
            .Subscribe(_ =>
            {
                CurrentPage = 1;
                RefreshGrid();
            });

        this.WhenAnyValue(vm => vm.DisplayableFiles.Count, vm => vm.TotalCount, (displayable, total) => $"{displayable} / {total}")
            .BindTo(this, vm => vm.ResultTotals);
    }

    /// <summary>
    /// Initializes the file list for a loaded review. Called by the parent document VM
    /// after review detail is loaded.
    /// </summary>
    public void Initialize(int reviewId, IReadOnlyList<CodeReviewVersion> versions)
    {
        ReviewId = reviewId;
        Versions = versions;
        RebuildVersionOptions(versions);

        // Default: Base → latest. A new review may not have explicit version metadata yet.
        SelectedFromVersion = 0;
        SelectedToVersion = versions.Count > 0 ? versions[^1].VersionNumber : 0;
        SelectedFromOption = FromVersionOptions.FirstOrDefault();
        SelectedToOption = ToVersionOptions.LastOrDefault();
    }

    public void SetThreads(IReadOnlyList<CodeReviewThread> threads)
    {
        Threads = threads;
    }

    public bool SelectFileByDepotPath(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            return false;
        }

        CodeReviewFileChange? file = Files.FirstOrDefault(candidate =>
            string.Equals(candidate.DepotPath, depotPath, StringComparison.OrdinalIgnoreCase));
        if (file == null)
        {
            return false;
        }

        if (!DisplayableFiles.Contains(file))
        {
            TextFilter = string.Empty;
            ActionFilter = "all";
            TypeFilter = "All";
            HideReadFiles = false;
            CurrentPage = Math.Max(1, (Files.IndexOf(file) / Math.Max(PageSize, 1)) + 1);
            RefreshGrid();
        }

        int displayIndex = DisplayableFiles.IndexOf(file);
        if (displayIndex >= 0 && FilesSource.RowSelection != null)
        {
            FilesSource.RowSelection.Clear();
            FilesSource.RowSelection.Select(new IndexPath(displayIndex));
        }

        SelectedFile = file;
        return true;
    }

    /// <summary>
    /// Loads/refreshes the file list for the currently selected version pair.
    /// </summary>
    public async Task LoadFilesAsync()
    {
        if (ReviewId <= 0 || IsLoading) return;

        IsLoading = true;
        ErrorMessage = null;

        try
        {
            int? from = SelectedFromVersion == 0 ? null : SelectedFromVersion;
            int to = SelectedToVersion;

            CodeReviewFilesResult result = await _codeReviewService
                .GetReviewFilesAsync(ReviewId, from, to > 0 ? to : null);

            ActiveVersionPair = _codeReviewService.BuildVersionPair(
                Versions, SelectedFromVersion, SelectedToVersion);

            await RunOnUiThreadAsync(() =>
            {
                Files.Clear();
                foreach (CodeReviewFileChange file in result.Files)
                {
                    Files.Add(file);
                }
                IsLimited = result.Limited;
                RefreshTypeOptions();
                UpdateCommentCounts(Threads);
                SelectedFile = null;
                RefreshGrid();
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error loading files for review {ReviewId}", ReviewId);
            ErrorMessage = $"Failed to load files: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [ReactiveCommand]
    private async Task SwitchVersionPairAsync()
    {
        if (SelectedFromOption != null)
            SelectedFromVersion = SelectedFromOption.VersionNumber;
        if (SelectedToOption != null)
            SelectedToVersion = SelectedToOption.VersionNumber;

        await LoadFilesAsync();
    }

    public void Reset()
    {
        ReviewId = 0;
        Files.Clear();
        DisplayableFiles.Clear();
        TypeOptions.Clear();
        TypeOptions.Add("All");
        FromVersionOptions.Clear();
        ToVersionOptions.Clear();
        Versions = [];
        Threads = [];
        SelectedFromVersion = 0;
        SelectedToVersion = 0;
        ActiveVersionPair = null;
        SelectedFile = null;
        SelectedFromOption = null;
        SelectedToOption = null;
        ActiveDiffRequest = null;
        SelectedFileLabel = string.Empty;
        IsBinarySelected = false;
        IsLimited = false;
        ErrorMessage = null;
        TextFilter = string.Empty;
        ActionFilter = "all";
        HideReadFiles = false;
        TypeFilter = "All";
        ShowFileNameOnly = false;
        CurrentPage = 1;
        TotalCount = 0;
    }

    /// <summary>
    /// Updates the <see cref="CodeReviewFileChange.CommentCount"/> on each file by counting
    /// threads whose <see cref="CodeReviewThread.FilePath"/> matches. Call after files are loaded
    /// and whenever threads are refreshed.
    /// </summary>
    public void UpdateCommentCounts(IReadOnlyList<CodeReviewThread> threads)
    {
        foreach (CodeReviewFileChange file in Files)
        {
            int count = 0;
            foreach (CodeReviewThread t in threads)
            {
                if (string.Equals(t.FilePath, file.DepotPath, StringComparison.OrdinalIgnoreCase))
                {
                    count += 1 + t.Replies.Count;
                }
            }
            file.CommentCount = count;
        }

        // Notify UI — replace items in-place to trigger DataTemplate re-evaluation
        for (int i = 0; i < Files.Count; i++)
        {
            Files[i] = Files[i];
        }
        RefreshGrid();
    }

    public string HeaderText => "Files";
    public string LoadingMessage => "Loading files...";
    public string TextFilterWatermark => "Filter by path";
    public string ActionFilterGroupName => "CodeReviewFilesActionFilters";
    public bool ShowTypeFilter => true;
    public bool ShowActionFilter => true;
    public bool ShowNameOnlyToggle => true;
    public bool ShowReadFilter => true;
    public bool ShowResultTotals => true;
    public bool CanCollapseContent => false;
    public bool CanUserSortColumns => true;
    public bool EnableSmoothScroll => true;
    public bool EnableFileContextMenu => false;
    public bool EnableDiffOnDoubleTap => false;
    public bool EnableDragDrop => false;
    public bool EnableDropTarget => false;
    public string DragDropControlId => string.Empty;
    public string DropTargetAcceptedTypes => string.Empty;
    public string PageSizeOptions => "10, 20, 100, 1000";
    public ITreeDataGridSource? GridSource => FilesSource;
    public IReadOnlyList<string> AvailableTypeOptions => TypeOptions;
    ICommand IFlatFileGridViewModel.LoadPageCommand => LoadPageCommand;
    ICommand IFlatFileGridViewModel.ActionFilterCommand => ApplyActionFilterCommand;
    ICommand IFlatFileGridViewModel.TypeFilterCommand => ApplyTypeFilterCommand;
    ICommand IFlatFileGridViewModel.ToggleContentVisibilityCommand => ToggleContentVisibilityCommand;
    ICommand? IFlatFileGridViewModel.RowAltClickCommand => ToggleFileReadCommand;
    ICommand? IFlatFileGridViewModel.RowDoubleTapCommand => null;

    [ReactiveCommand]
    private void LoadPage(int pageNumber)
    {
        CurrentPage = pageNumber;
        RefreshGrid();
    }

    [ReactiveCommand]
    private void ApplyActionFilter(string action)
    {
        ActionFilter = action;
        RefreshGrid();
    }

    [ReactiveCommand]
    private void ApplyTypeFilter(string type)
    {
        TypeFilter = type;
        RefreshGrid();
    }

    [ReactiveCommand]
    private void ToggleContentVisibility()
    {
        IsContentVisible = !IsContentVisible;
    }

    [ReactiveCommand]
    private async Task ToggleFileReadAsync(CodeReviewFileChange? file)
    {
        if (file == null || ReviewId <= 0 || file.IsReadToggleBusy)
        {
            return;
        }

        int version = ActiveVersionPair?.ToVersion ?? SelectedToVersion;
        if (version <= 0)
        {
            ErrorMessage = "Select a review version before marking files read.";
            return;
        }

        bool originalState = file.IsRead;
        bool targetState = !originalState;
        SetFileReadState(file, targetState, isBusy: true);

        try
        {
            bool success = await _codeReviewService.SetReviewFileReadAsync(ReviewId, file, targetState, version);
            if (!success)
            {
                SetFileReadState(file, originalState, isBusy: false);
                ErrorMessage = targetState
                    ? "Failed to mark file as read."
                    : "Failed to mark file as unread.";
                return;
            }

            SetFileReadState(file, targetState, isBusy: false);
            ErrorMessage = null;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error toggling read state for {DepotPath} in review {ReviewId}", file.DepotPath, ReviewId);
            SetFileReadState(file, originalState, isBusy: false);
            ErrorMessage = $"Failed to update read state: {ex.Message}";
        }
    }

    private void OnSelectedFileChanged(CodeReviewFileChange? file)
    {
        if (file == null)
        {
            ActiveDiffRequest = null;
            SelectedFileLabel = string.Empty;
            IsBinarySelected = false;
            return;
        }

        IsBinarySelected = file.IsBinary;
        SelectedFileLabel = $"{file.Action}  {file.RelativePath}";

        if (file.IsBinary)
        {
            ActiveDiffRequest = null;
            return;
        }

        if (ActiveVersionPair == null)
        {
            _logger.Warning("Cannot build diff request: no active version pair");
            ActiveDiffRequest = null;
            return;
        }

        ActiveDiffRequest = _codeReviewService.BuildDiffRequest(ActiveVersionPair, file);
    }

    private void RebuildVersionOptions(IReadOnlyList<CodeReviewVersion> versions)
    {
        FromVersionOptions.Clear();
        ToVersionOptions.Clear();

        // "From" options: Base (0) + all versions
        FromVersionOptions.Add(new VersionOption(0, "Base"));
        foreach (CodeReviewVersion v in versions)
        {
            string label = v.Pending
                ? $"v{v.VersionNumber} (CL {v.Change}, pending)"
                : $"v{v.VersionNumber} (CL {v.Change})";
            FromVersionOptions.Add(new VersionOption(v.VersionNumber, label));
        }

        // "To" options: all versions (no base)
        foreach (CodeReviewVersion v in versions)
        {
            string label = v.Pending
                ? $"v{v.VersionNumber} (CL {v.Change}, pending)"
                : $"v{v.VersionNumber} (CL {v.Change})";
            ToVersionOptions.Add(new VersionOption(v.VersionNumber, label));
        }
    }

    private FlatTreeDataGridSource<CodeReviewFileChange> BuildFilesSource()
    {
        return new FlatTreeDataGridSource<CodeReviewFileChange>(DisplayableFiles)
        {
            Columns =
            {
                new TemplateColumn<CodeReviewFileChange>(
                    "",
                    "ActionsCell",
                    width: new GridLength(58),
                    options: new TemplateColumnOptions<CodeReviewFileChange>
                    {
                        CanUserResizeColumn = false,
                        CanUserSortColumn = false
                    }),
                new TemplateColumn<CodeReviewFileChange>(
                    "Action",
                    "ActionCell",
                    width: new GridLength(84),
                    options: new TemplateColumnOptions<CodeReviewFileChange>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Action, y?.Action),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Action, x?.Action),
                    }),
                new TemplateColumn<CodeReviewFileChange>(
                    "Path",
                    "PathCell",
                    width: new GridLength(1, GridUnitType.Star),
                    options: new TemplateColumnOptions<CodeReviewFileChange>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.DepotPath, y?.DepotPath),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.DepotPath, x?.DepotPath),
                    }),
                new TemplateColumn<CodeReviewFileChange>(
                    "Comments",
                    "CommentsCell",
                    width: new GridLength(92),
                    options: new TemplateColumnOptions<CodeReviewFileChange>
                    {
                        CompareAscending = (x, y) => (x?.CommentCount ?? 0).CompareTo(y?.CommentCount ?? 0),
                        CompareDescending = (x, y) => (y?.CommentCount ?? 0).CompareTo(x?.CommentCount ?? 0),
                    }),
                new TemplateColumn<CodeReviewFileChange>(
                    "Type",
                    "TypeCell",
                    width: new GridLength(110),
                    options: new TemplateColumnOptions<CodeReviewFileChange>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.FileType, y?.FileType),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.FileType, x?.FileType),
                    })
            }
        };
    }

    private void OnFileSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<CodeReviewFileChange> e)
    {
        if (sender is not TreeDataGridRowSelectionModel<CodeReviewFileChange> source)
        {
            return;
        }

        SelectedFile = source.SelectedItem;
    }

    private void RefreshTypeOptions()
    {
        List<string> types = Files
            .Select(file => file.FileType)
            .Where(type => !string.IsNullOrWhiteSpace(type))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(type => type, StringComparer.OrdinalIgnoreCase)
            .ToList();

        TypeOptions.Clear();
        TypeOptions.Add("All");
        foreach (string type in types)
        {
            TypeOptions.Add(type);
        }

        if (!TypeOptions.Contains(TypeFilter, StringComparer.OrdinalIgnoreCase))
        {
            TypeFilter = "All";
        }
    }

    private void RefreshGrid()
    {
        IEnumerable<CodeReviewFileChange> filtered = Files.Where(FilterFile);
        TotalCount = filtered.Count();

        int totalPages = Math.Max(1, (int)Math.Ceiling((double)Math.Max(TotalCount, 1) / PageSize));
        if (CurrentPage > totalPages)
        {
            CurrentPage = totalPages;
        }

        List<CodeReviewFileChange> pageItems = filtered
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        DisplayableFiles.Clear();
        foreach (CodeReviewFileChange file in pageItems)
        {
            DisplayableFiles.Add(file);
        }
    }

    private bool FilterFile(CodeReviewFileChange file)
    {
        if (!string.IsNullOrWhiteSpace(TextFilter) &&
            !file.DepotPath.Contains(TextFilter, StringComparison.OrdinalIgnoreCase) &&
            !file.RelativePath.Contains(TextFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(ActionFilter) &&
            !string.Equals(ActionFilter, "all", StringComparison.OrdinalIgnoreCase) &&
            !file.Action.Contains(ActionFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(TypeFilter) &&
            !string.Equals(TypeFilter, "All", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(file.FileType, TypeFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (HideReadFiles && file.IsRead)
        {
            return false;
        }

        return true;
    }

    private void SetFileReadState(CodeReviewFileChange file, bool isRead, bool isBusy)
    {
        file.IsRead = isRead;
        file.IsReadToggleBusy = isBusy;
        ReplaceFileInstance(file);
        RefreshGrid();
    }

    private void ReplaceFileInstance(CodeReviewFileChange file)
    {
        int fileIndex = Files.IndexOf(file);
        if (fileIndex >= 0)
        {
            Files[fileIndex] = file;
        }

        int displayIndex = DisplayableFiles.IndexOf(file);
        if (displayIndex >= 0)
        {
            DisplayableFiles[displayIndex] = file;
        }
    }

    private static Task RunOnUiThreadAsync(Action action)
    {
        if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }
        return Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(action).GetTask();
    }
}

/// <summary>
/// Dropdown item for the version selector.
/// </summary>
public sealed class VersionOption
{
    public int VersionNumber { get; }
    public string Label { get; }

    public VersionOption(int versionNumber, string label)
    {
        VersionNumber = versionNumber;
        Label = label;
    }

    public override string ToString() => Label;
}
