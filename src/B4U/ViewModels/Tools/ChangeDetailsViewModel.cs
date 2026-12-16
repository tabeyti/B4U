using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using DynamicData;
using B4U.Common;
using B4U.Configuration;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Tools;

public partial class ChangeDetailsViewModel : FlatFileGridViewModelBase<DescribeFile>
{
    private ILogger Logger { get; }
    private INotificationService NotificationService { get; }
    private IBookmarkWorkflowService BookmarkWorkflowService { get; }
    private PerforceService PerforceService { get; }
    private ISwarmService SwarmService { get; }
    private AppState AppState { get; }
    private IToolNavigationService ToolNavigationService { get; }

    // Metadata properties
    [Reactive] private string _changeNumber = string.Empty;
    [Reactive] private string _submittedBy = string.Empty;
    [Reactive] private string _workspace = string.Empty;
    [Reactive] private DateTime _submittedDate = DateTime.MinValue;
    [Reactive] private string _status = string.Empty;
    [Reactive] private string _description = string.Empty;
    [Reactive] private int _fileCount;
    [Reactive] private bool _isChangelistBookmarked;

    // The underlying record
    [Reactive] private DescribeRecord? _record;

    /// <summary>
    /// Gets the full file collection.
    /// </summary>
    public ObservableCollection<DescribeFile> AllFiles => AllItems;

    /// <summary>
    /// Gets the current paged file collection.
    /// </summary>
    public ObservableCollection<DescribeFile> DisplayableFiles => DisplayableItems;

    /// <summary>
    /// Gets the currently selected files.
    /// </summary>
    public ObservableCollection<DescribeFile> SelectedFiles { get; } = [];

    // TreeDataGrid source
    public FlatTreeDataGridSource<DescribeFile> FilesSource { get; }

    /// <summary>
    /// Gets the grid source exposed to the shared file-grid control.
    /// </summary>
    public override ITreeDataGridSource? GridSource => FilesSource;

    // Selected file for diff viewing
    [Reactive] private DescribeFile? _selectedFile;

    [Reactive] private bool _isDetailsSectionVisible = true;
    [Reactive] private string _filesSectionRowHeight = "*";
    [Reactive] private double _filesSectionMinHeight = 150;
    [Reactive] private bool _showDetailsFilesSplitter = true;
    [Reactive] private bool _isLivePreview;
    private const double CollapsedFilesHeaderMinHeight = 32;

    /// <summary>
    /// Gets a value indicating whether this document has a loaded changelist.
    /// </summary>
    public bool HasLoadedChange => Record != null;

    /// <summary>
    /// Gets a value indicating whether the loaded changelist details body should be shown.
    /// </summary>
    public bool IsDetailsPanelVisible => HasLoadedChange && IsDetailsSectionVisible;

    /// <summary>
    /// Gets the icon resource key used for the changelist bookmark toggle button.
    /// </summary>
    public string BookmarkToggleIconKey => IsChangelistBookmarked
        ? AppIconKeys.EntityBookmark
        : AppIconKeys.EntityBookmarkOutline;

    /// <summary>
    /// Gets the tooltip text used for the changelist bookmark toggle button.
    /// </summary>
    public string BookmarkToggleTooltip => IsChangelistBookmarked
        ? "Remove Bookmark"
        : "Add Bookmark";

    /// <summary>
    /// Gets the header text shown by the shared file-grid control.
    /// </summary>
    public override string HeaderText => "Files";

    /// <summary>
    /// Gets the loading message shown by the shared file-grid control.
    /// </summary>
    public override string LoadingMessage => "Loading change details...";

    /// <summary>
    /// Gets a value indicating whether column sorting should be enabled.
    /// </summary>
    public override bool CanUserSortColumns => true;

    /// <summary>
    /// Gets a value indicating whether the filename-only toggle should be shown.
    /// </summary>
    public override bool ShowNameOnlyToggle => false;

    /// <summary>
    /// Gets a value indicating whether the submitted files section can be collapsed.
    /// </summary>
    public override bool CanCollapseContent => true;

    public ChangeDetailsViewModel(
        ILogger logger,
        INotificationService notificationService,
        IBookmarkWorkflowService bookmarkWorkflowService,
        PerforceService perforceService,
        ISwarmService swarmService,
        AppState appState,
        UserSettings userSettings,
        IToolNavigationService toolNavigationService)
        : base(userSettings)
    {
        Logger = logger;
        NotificationService = notificationService;
        BookmarkWorkflowService = bookmarkWorkflowService;
        PerforceService = perforceService;
        SwarmService = swarmService;
        AppState = appState;
        ToolNavigationService = toolNavigationService;

        // Build TreeDataGrid source with columns
        FilesSource = new FlatTreeDataGridSource<DescribeFile>(DisplayableItems)
        {
            Columns =
            {
                new TemplateColumn<DescribeFile>(
                    "Action",
                    "ActionCell",
                    width: new GridLength(40),
                    options: new TemplateColumnOptions<DescribeFile>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Action, y?.Action),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Action, x?.Action),
                    }),
                new TemplateColumn<DescribeFile>(
                    "Type",
                    "TypeCell",
                    width: new GridLength(70),
                    options: new TemplateColumnOptions<DescribeFile>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.FileType, y?.FileType),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.FileType, x?.FileType),
                    }),
                new TextColumn<DescribeFile, string>("Rev", x => x.Rev, width: new GridLength(50)),
                new TemplateColumn<DescribeFile>(
                    "Depot Path",
                    "PathCell",
                    width: new GridLength(1, GridUnitType.Star),
                    options: new TemplateColumnOptions<DescribeFile>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.DepotFile, y?.DepotFile),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.DepotFile, x?.DepotFile),
                    }),
                new TemplateColumn<DescribeFile>(
                    "Size",
                    "SizeCell",
                    width: new GridLength(80),
                    options: new TemplateColumnOptions<DescribeFile>
                    {
                        CompareAscending = (x, y) => (x?.FileSize ?? 0).CompareTo(y?.FileSize ?? 0),
                        CompareDescending = (x, y) => (y?.FileSize ?? 0).CompareTo(x?.FileSize ?? 0),
                    }),
            }
        };
        FilesSource.RowSelection!.SingleSelect = false;
        FilesSource.RowSelection!.SelectionChanged += OnFileSelectionChanged;

        // When a file is selected, update AppState for context (but NOT diff - that's now explicit)
        // NOTE: Removed automatic diff preview on file selection.
        // Diffs are now triggered explicitly via double-click or context menu.
        this.WhenAnyValue(x => x.SelectedFile)
            .Subscribe(file =>
            {
                if (file != null && Record != null)
                {
                    // Set legacy properties for backward compatibility with other consumers
                    var changeRecord = new ChangeRecord
                    {
                        Change = Record.Change,
                        User = Record.User,
                        Time = Record.Time,
                        Desc = Record.Desc
                    };
                    AppState.ActiveChangeRecord = changeRecord;
                    AppState.ActiveDescribeFile = file;
                }
            });

        this.WhenAnyValue(x => x.Record)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(HasLoadedChange));
                this.RaisePropertyChanged(nameof(IsDetailsPanelVisible));
                UpdateSectionLayout();
            });

        this.WhenAnyValue(x => x.IsDetailsSectionVisible)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(IsDetailsPanelVisible));
                UpdateSectionLayout();
            });

        this.WhenAnyValue(x => x.IsContentVisible)
            .Subscribe(_ => UpdateSectionLayout());

        this.WhenAnyValue(x => x.IsChangelistBookmarked)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(BookmarkToggleIconKey));
                this.RaisePropertyChanged(nameof(BookmarkToggleTooltip));
            });
    }

    [ReactiveCommand]
    private async Task ShowSubmittedByInUsers()
    {
        if (string.IsNullOrWhiteSpace(SubmittedBy))
        {
            await NotificationService.NotifyWarning("No submitter specified.", "Show In: Users");
            return;
        }

        await ToolNavigationService.ShowUserInUsersAsync(SubmittedBy);
    }

    [ReactiveCommand]
    private async Task ShowWorkspaceDetails()
    {
        if (string.IsNullOrWhiteSpace(Workspace))
        {
            await NotificationService.NotifyWarning("No workspace specified.", "Workspace");
            return;
        }

        await ToolNavigationService.ShowWorkspaceDetailsAsync(Workspace);
    }

    [ReactiveCommand]
    private async Task ShowSwarmChange()
    {
        if (string.IsNullOrWhiteSpace(ChangeNumber))
        {
            await NotificationService.NotifyWarning("No changelist is loaded.", "Show In Swarm");
            return;
        }

        if (!SwarmService.IsConfigured)
        {
            await NotificationService.NotifyWarning("Swarm is not configured.", "Show In Swarm");
            return;
        }

        SwarmService.OpenChangeInBrowser(ChangeNumber);
    }

    [ReactiveCommand]
    private async Task ToggleChangelistBookmark()
    {
        if (string.IsNullOrWhiteSpace(ChangeNumber))
        {
            await NotificationService.NotifyWarning("No changelist is loaded.", "Bookmark");
            return;
        }

        await BookmarkWorkflowService.ToggleChangelistBookmarkAsync(ChangeNumber);
        RefreshBookmarkState();
    }

    private void UpdateSectionLayout()
    {
        bool detailsBodyVisible = IsDetailsPanelVisible;
        bool filesBodyVisible = IsContentVisible;

        FilesSectionRowHeight = filesBodyVisible ? "*" : "Auto";
        FilesSectionMinHeight = filesBodyVisible ? 150 : CollapsedFilesHeaderMinHeight;
        ShowDetailsFilesSplitter = detailsBodyVisible && filesBodyVisible;
    }

    private void OnFileSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<DescribeFile> e)
    {
        if (sender is not TreeDataGridRowSelectionModel<DescribeFile> source)
        {
            return;
        }

        IReadOnlyList<DescribeFile> selectedItems = source.SelectedItems?
            .Where(item => item != null)
            .Cast<DescribeFile>()
            .ToList() ?? [];

        SelectedFiles.Clear();
        foreach (DescribeFile selectedItem in selectedItems)
        {
            SelectedFiles.Add(selectedItem);
        }

        SelectedFile = source.SelectedItem ?? selectedItems.FirstOrDefault();
    }

    /// <summary>
    /// Load the submitted change details for the given change number.
    /// </summary>
    public async Task LoadChangeAsync(string changeNumber)
    {
        if (string.IsNullOrWhiteSpace(changeNumber))
        {
            Logger.Warning("LoadChangeAsync called with empty change number");
            return;
        }

        try
        {
            IsLoading = true;
            Logger.Debug("Loading submitted change {ChangeNumber}", changeNumber);

            var records = await PerforceService.DescribeAsync([changeNumber], int.MaxValue);
            var record = records.FirstOrDefault();

            if (record == null)
            {
                Logger.Warning("No describe record found for change {ChangeNumber}", changeNumber);
                await NotificationService.NotifyWarning($"Change {changeNumber} not found");
                return;
            }

            // Update properties
            Record = record;
            ChangeNumber = record.Change;
            SubmittedBy = record.User;
            Workspace = record.Client;
            SubmittedDate = record.DateTime;
            Status = record.Status;
            Description = record.Desc;
            FileCount = record.Files.Count;

            // Update title to show change number
            Title = IsLivePreview ? $"Preview: Change {record.Change}" : $"Change {record.Change}";

            // Update files collection
            AllItems.Clear();
            AllItems.AddRange(record.Files);
            RefreshTypeOptions(AllItems);
            CurrentPage = 1;
            Refresh();
            FilesSource.RowSelection?.Clear();
            SelectedFile = null;
            SelectedFiles.Clear();
            AppState.ActiveDescribeFile = null;
            RefreshBookmarkState();
            Logger.Debug("Loaded change {ChangeNumber} with {FileCount} files", changeNumber, FileCount);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to load change {ChangeNumber}", changeNumber);
            await NotificationService.NotifyError(ex, $"Failed to load change {changeNumber}");
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Load from an existing ChangeRecord (e.g., from History grid selection).
    /// </summary>
    public Task LoadChangeAsync(ChangeRecord changeRecord)
    {
        return LoadChangeAsync(changeRecord.Change);
    }

    public void ResetForConnectionChange()
    {
        Record = null;
        ChangeNumber = string.Empty;
        SubmittedBy = string.Empty;
        Workspace = string.Empty;
        SubmittedDate = DateTime.MinValue;
        Status = string.Empty;
        Description = string.Empty;
        FileCount = 0;
        IsChangelistBookmarked = false;
        IsDetailsSectionVisible = true;
        IsContentVisible = true;
        SelectedFile = null;
        SelectedFiles.Clear();
        CurrentPage = 1;
        TotalCount = 0;
        TextFilter = string.Empty;
        ActionFilter = ActionType.All.ToString();
        ResetTypeOptions();
        AllItems.Clear();
        DisplayableItems.Clear();
        Title = IsLivePreview ? "Preview" : "Submitted Change";
    }

    protected override string GetItemPath(DescribeFile item) => item.DepotFile;

    protected override string GetItemAction(DescribeFile item) => item.Action;

    protected override string GetItemType(DescribeFile item) => item.FileType;

    public void RefreshBookmarkState()
    {
        IsChangelistBookmarked = BookmarkWorkflowService.ChangelistBookmarkExists(ChangeNumber);
    }
}
