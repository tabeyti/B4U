using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Dock.Model.ReactiveUI.Controls;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using B4U.Common;
using B4U.Models;
using B4U.Models.MergeCopy;
using B4U.Perforce;
using B4U.Perforce.Parsing;
using B4U.Services.Base;

namespace B4U.ViewModels.Tools.MergeCopy;

/// <summary>
/// Document view model for the branch diff tree — shows all files mapped by a branch spec
/// with their diff status (content, identical, left-only, right-only, types).
/// Double-clicking a differing file opens it in the Diff tool.
/// </summary>
public partial class BranchDiffDocumentViewModel : Document
{
    private readonly ILogger _logger;
    private readonly IBranchService _branchService;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly IDiffCoordinatorService _diffCoordinator;

    [Reactive] private bool _isLoading;
    [Reactive] private string _branchSpecName = string.Empty;
    [Reactive] private bool _isReversed;
    [Reactive] private bool _showIdentical;
    [Reactive] private int _totalFiles;
    [Reactive] private int _contentFiles;
    [Reactive] private int _identicalFiles;
    [Reactive] private int _leftOnlyFiles;
    [Reactive] private int _rightOnlyFiles;
    [Reactive] private string _statusSummary = string.Empty;
    [Reactive] private BranchDiffFileItemViewModel? _selectedFile;

    private List<BranchDiffFileItemViewModel> _allFiles = [];

    /// <summary>
    /// Gets the paged and filterable branch diff file grid.
    /// </summary>
    public FlatFileGridAdapter<BranchDiffFileItemViewModel> FilesGrid { get; }

    /// <summary>
    /// Gets the current displayed branch diff file page.
    /// </summary>
    public ObservableCollection<BranchDiffFileItemViewModel> Files => FilesGrid.DisplayableItems;

    public BranchDiffDocumentViewModel(
        ILogger logger,
        IBranchService branchService,
        PerforceService perforceService,
        INotificationService notificationService,
        IDiffCoordinatorService diffCoordinator)
    {
        _logger = logger;
        _branchService = branchService;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _diffCoordinator = diffCoordinator;

        CanClose = true;
        CanFloat = false;
        CanPin = false;

        FilesGrid = new FlatFileGridAdapter<BranchDiffFileItemViewModel>(
            "Branch Diff Files",
            ConfigureFilesGridSource,
            static file => !string.IsNullOrWhiteSpace(file.LeftFile) ? file.LeftFile : file.RightFile,
            static file => file.StatusLabel,
            getSearchText: static file =>
            [
                file.StatusLabel,
                file.LeftFile,
                file.RightFile,
                file.DisplayName
            ])
        {
            TextFilterWatermark = "Filter by status, source file, or target file",
            ActionFilterGroupName = "BranchDiffActionFilters",
            ShowActionFilter = false,
            ShowTypeFilter = false,
            ShowNameOnlyToggle = false,
            EnableFileContextMenu = false,
            EnableDiffOnDoubleTap = false,
            PageSizeOptions = "25, 50, 100, 250, 1000"
        };

        FilesGrid.Source.RowSelection!.SingleSelect = true;
        FilesGrid.Source.RowSelection.SelectionChanged += (_, _) => SelectedFile = FilesGrid.Source.RowSelection?.SelectedItem;
        FilesGrid.RowDoubleTapCommand = ReactiveCommand.CreateFromTask(OpenSelectedFileDiffAsync);

        this.WhenAnyValue(vm => vm.ShowIdentical)
            .Subscribe(_ => ApplyFilter());
    }

    /// <summary>
    /// Loads the branch diff summary for the given branch spec.
    /// </summary>
    public async Task LoadAsync(string branchSpec, bool reverse = false)
    {
        BranchSpecName = branchSpec;
        IsReversed = reverse;
        Title = $"Branch Diff: {branchSpec}";
        Id = $"BranchDiff-{branchSpec}-{(reverse ? "R" : "F")}";

        IsLoading = true;
        try
        {
            IReadOnlyList<BranchDiffEntry> entries = await _branchService.GetBranchDiffSummaryAsync(
                branchSpec, reverse);

            _allFiles = entries.Select(e => new BranchDiffFileItemViewModel(e)).ToList();

            ContentFiles = _allFiles.Count(f => f.Status == BranchDiffEntryStatus.Content);
            IdenticalFiles = _allFiles.Count(f => f.Status == BranchDiffEntryStatus.Identical);
            LeftOnlyFiles = _allFiles.Count(f => f.Status == BranchDiffEntryStatus.LeftOnly);
            RightOnlyFiles = _allFiles.Count(f => f.Status == BranchDiffEntryStatus.RightOnly);
            TotalFiles = _allFiles.Count;

            int typesCount = _allFiles.Count(f => f.Status == BranchDiffEntryStatus.Types);
            StatusSummary = $"{ContentFiles} differ, {IdenticalFiles} identical, {LeftOnlyFiles} left-only, {RightOnlyFiles} right-only" +
                (typesCount > 0 ? $", {typesCount} type diff" : "");

            ApplyFilter();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load branch diff for '{BranchSpec}'", branchSpec);
            await _notificationService.NotifyError(ex, $"Failed to load branch diff for '{branchSpec}'");
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Opens the diff for the selected file in the Diff tool.
    /// Called from double-click or Enter key on the TreeDataGrid.
    /// </summary>
    public async Task OpenSelectedFileDiffAsync()
    {
        BranchDiffFileItemViewModel? file = SelectedFile ?? FilesGrid.Source.RowSelection?.SelectedItem;
        if (file == null) return;

        if (file.Status == BranchDiffEntryStatus.Identical)
        {
            await _notificationService.NotifyInfo("Files are identical — no diff to show.", "Branch Diff");
            return;
        }

        if (file.Status == BranchDiffEntryStatus.LeftOnly)
        {
            await _notificationService.NotifyInfo(
                $"File only exists on the left side: {file.LeftFile}", "Branch Diff");
            return;
        }

        if (file.Status == BranchDiffEntryStatus.RightOnly)
        {
            await _notificationService.NotifyInfo(
                $"File only exists on the right side: {file.RightFile}", "Branch Diff");
            return;
        }

        // Content or Types diff — build an explicit diff request
        string leftSpec = file.LeftSpec;
        string rightSpec = file.RightSpec;

        if (string.IsNullOrWhiteSpace(leftSpec) || string.IsNullOrWhiteSpace(rightSpec))
        {
            _logger.Warning("Cannot diff file with empty specs: left={Left}, right={Right}", leftSpec, rightSpec);
            return;
        }

        try
        {
            DiffRequest request = DiffRequest.ForExplicitDiff(leftSpec, rightSpec);
            await _diffCoordinator.ShowDiffRequestAsync(request, usePreviewTab: false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open diff for {Left} vs {Right}", leftSpec, rightSpec);
            await _notificationService.NotifyError(ex, "Failed to open file diff");
        }
    }

    [ReactiveCommand]
    private async Task Refresh()
    {
        if (!string.IsNullOrWhiteSpace(BranchSpecName))
        {
            await LoadAsync(BranchSpecName, IsReversed);
        }
    }

    private void ApplyFilter()
    {
        List<BranchDiffFileItemViewModel> files = [];
        foreach (BranchDiffFileItemViewModel file in _allFiles)
        {
            if (!ShowIdentical && file.Status == BranchDiffEntryStatus.Identical)
            {
                continue;
            }

            files.Add(file);
        }

        FilesGrid.ReplaceItems(files);
    }

    private static void ConfigureFilesGridSource(FlatTreeDataGridSource<BranchDiffFileItemViewModel> source)
    {
        source.Columns.Add(new TextColumn<BranchDiffFileItemViewModel, string>(
            "Status",
            static x => x.StatusLabel,
            width: new GridLength(90)));
        source.Columns.Add(new TextColumn<BranchDiffFileItemViewModel, string>(
            "Left (Source)",
            static x => x.LeftFile,
            width: new GridLength(1, GridUnitType.Star)));
        source.Columns.Add(new TextColumn<BranchDiffFileItemViewModel, string>(
            "Right (Target)",
            static x => x.RightFile,
            width: new GridLength(1, GridUnitType.Star)));
    }
}

/// <summary>
/// Row view model for a single file in the branch diff tree.
/// </summary>
public sealed class BranchDiffFileItemViewModel
{
    public string LeftFile { get; }
    public string LeftSpec { get; }
    public string RightFile { get; }
    public string RightSpec { get; }
    public BranchDiffEntryStatus Status { get; }

    public string StatusLabel => Status switch
    {
        BranchDiffEntryStatus.Content => "Modified",
        BranchDiffEntryStatus.Identical => "Identical",
        BranchDiffEntryStatus.LeftOnly => "Left Only",
        BranchDiffEntryStatus.RightOnly => "Right Only",
        BranchDiffEntryStatus.Types => "Type Diff",
        _ => "Unknown"
    };

    public string DisplayName
    {
        get
        {
            string path = !string.IsNullOrEmpty(LeftFile) ? LeftFile : RightFile;
            if (string.IsNullOrEmpty(path)) return string.Empty;
            string normalized = path.Replace('\\', '/');
            int lastSlash = normalized.LastIndexOf('/');
            return lastSlash >= 0 && lastSlash < normalized.Length - 1
                ? normalized[(lastSlash + 1)..]
                : normalized;
        }
    }

    public BranchDiffFileItemViewModel(BranchDiffEntry entry)
    {
        LeftFile = entry.LeftFile;
        LeftSpec = entry.LeftSpec;
        RightFile = entry.RightFile;
        RightSpec = entry.RightSpec;
        Status = entry.Status;
    }
}
