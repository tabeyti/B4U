using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using B4U.Common;
using B4U.Configuration;
using B4U.Models.Search;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Provides intent-focused depot file and submitted changelist search workflows.
/// </summary>
public partial class SearchToolViewModel : ToolViewModelBase
{
    private readonly ISearchQueryParser _queryParser;
    private readonly ISearchQueryPlanner _queryPlanner;
    private readonly ISearchService _searchService;
    private readonly INotificationService _notificationService;
    private readonly IClipboardService _clipboardService;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly HistoryToolViewModel _historyToolViewModel;
    private readonly Func<DockFactory> _dockFactoryFactory;
    private readonly AppState _appState;
    private CancellationTokenSource? _searchCancellation;
    private int _searchVersion;
    private SearchQueryPlan _activeChangePlan = new();
    private FileSearchPlan _activeFilePlan = new();

    [Reactive] private SearchMode _mode = SearchMode.Files;
    [Reactive] private SelectionListOption? _selectedModeOption;
    [Reactive] private SearchScope _scope = SearchScope.EntireDepot;
    [Reactive] private SelectionListOption? _selectedScopeOption;
    [Reactive] private FileNameMatchMode _fileMatchMode = FileNameMatchMode.Contains;
    [Reactive] private SelectionListOption? _selectedFileMatchOption;
    [Reactive] private string _queryText = string.Empty;
    [Reactive] private string _explicitPath = string.Empty;
    [Reactive] private string _startCL = string.Empty;
    [Reactive] private string _endCL = string.Empty;
    [Reactive] private DateTimeOffset? _startDate;
    [Reactive] private DateTimeOffset? _endDate;
    [Reactive] private string _userFilter = string.Empty;
    [Reactive] private string _clientFilter = string.Empty;
    [Reactive] private string _changedFileFilter = string.Empty;
    [Reactive] private int _maxResults = SearchToolSettings.DefaultMaxResults;
    [Reactive] private bool _includeIntegratedChanges;
    [Reactive] private bool _includeDeletedFiles;
    [Reactive] private bool _ignoreFileNameCase = true;
    [Reactive] private bool _showAdvancedFilters;
    [Reactive] private string _planSummary = string.Empty;
    [Reactive] private string _planDetails = string.Empty;
    [Reactive] private string _plannedCommand = string.Empty;
    [Reactive] private string _resultTotals = "No results yet";
    [Reactive] private string _statusMessage = "Search for a file name, or switch to changelists.";
    [Reactive] private SearchResultRowViewModel? _selectedChange;
    [Reactive] private FileSearchResultRowViewModel? _selectedFile;

    /// <summary>
    /// Gets the choices displayed by the primary search mode switcher.
    /// </summary>
    public IReadOnlyList<SelectionListOption> ModeOptions { get; } =
    [
        new SelectionListOption("Files", SearchMode.Files, AppIconKeys.EntityFile),
        new SelectionListOption("Changelists", SearchMode.Changelists, AppIconKeys.EntityCommit)
    ];

    /// <summary>
    /// Gets the choices used to constrain a search to depot context.
    /// </summary>
    public IReadOnlyList<SelectionListOption> ScopeOptions { get; } =
    [
        new SelectionListOption("Everywhere", SearchScope.EntireDepot, AppIconKeys.EntityServer),
        new SelectionListOption("Current path", SearchScope.CurrentSelection, AppIconKeys.EntityFolderOutline),
        new SelectionListOption("Choose path", SearchScope.ExplicitDepotPath, AppIconKeys.ToolNav)
    ];

    /// <summary>
    /// Gets the supported file-name matching choices.
    /// </summary>
    public IReadOnlyList<SelectionListOption> FileMatchOptions { get; } =
    [
        new SelectionListOption("Contains", FileNameMatchMode.Contains),
        new SelectionListOption("Exact name", FileNameMatchMode.Exact),
        new SelectionListOption("Starts with", FileNameMatchMode.StartsWith),
        new SelectionListOption("Ends with", FileNameMatchMode.EndsWith)
    ];

    /// <summary>
    /// Gets file search result rows.
    /// </summary>
    public ObservableCollection<FileSearchResultRowViewModel> FileResults { get; } = [];

    /// <summary>
    /// Gets changelist search result rows.
    /// </summary>
    public ObservableCollection<SearchResultRowViewModel> ChangeResults { get; } = [];

    /// <summary>
    /// Gets the file result grid source.
    /// </summary>
    public FlatTreeDataGridSource<FileSearchResultRowViewModel> FileResultsSource { get; }

    /// <summary>
    /// Gets the changelist result grid source.
    /// </summary>
    public FlatTreeDataGridSource<SearchResultRowViewModel> ChangeResultsSource { get; }

    /// <summary>
    /// Gets whether file search is active.
    /// </summary>
    public bool IsFileMode => Mode == SearchMode.Files;

    /// <summary>
    /// Gets whether changelist search is active.
    /// </summary>
    public bool IsChangelistMode => Mode == SearchMode.Changelists;

    /// <summary>
    /// Gets whether the user must supply an explicit depot path.
    /// </summary>
    public bool IsExplicitPathScope => Scope == SearchScope.ExplicitDepotPath;

    /// <summary>
    /// Gets whether a file result is selected.
    /// </summary>
    public bool HasSelectedFile => SelectedFile != null;

    /// <summary>
    /// Gets whether a changelist result is selected.
    /// </summary>
    public bool HasSelectedChange => SelectedChange != null;

    /// <summary>
    /// Gets the primary query placeholder for the active mode.
    /// </summary>
    public string SearchPlaceholder => IsFileMode
        ? "File name or partial path, such as Hero.uasset or Characters/Hero"
        : "Description text or changelist number";

    /// <summary>
    /// Gets concise help for the active search mode.
    /// </summary>
    public string SearchHint => IsFileMode
        ? "Find files even when you only know part of the name or path."
        : "Numbers open exact changelists; all other text searches submitted descriptions.";

    /// <summary>
    /// Gets a human-readable summary of the effective depot scope.
    /// </summary>
    public string ScopeSummary => Scope switch
    {
        SearchScope.CurrentSelection => $"Scope: {ResolveCurrentPath() ?? "entire depot (no active path)"}",
        SearchScope.ExplicitDepotPath => $"Scope: {(string.IsNullOrWhiteSpace(ExplicitPath) ? "choose a depot path" : ExplicitPath)}",
        _ => "Scope: entire depot"
    };

    /// <summary>
    /// Initializes a new Search tool ViewModel.
    /// </summary>
    public SearchToolViewModel(
        ISearchQueryParser queryParser,
        ISearchQueryPlanner queryPlanner,
        ISearchService searchService,
        INotificationService notificationService,
        IClipboardService clipboardService,
        IToolNavigationService toolNavigationService,
        HistoryToolViewModel historyToolViewModel,
        Func<DockFactory> dockFactoryFactory,
        AppState appState,
        UserSettings userSettings)
    {
        _queryParser = queryParser;
        _queryPlanner = queryPlanner;
        _searchService = searchService;
        _notificationService = notificationService;
        _clipboardService = clipboardService;
        _toolNavigationService = toolNavigationService;
        _historyToolViewModel = historyToolViewModel;
        _dockFactoryFactory = dockFactoryFactory;
        _appState = appState;

        SearchToolSettings settings = userSettings.SearchTool ?? new SearchToolSettings();
        userSettings.SearchTool = settings;
        MaxResults = Math.Clamp(
            settings.DefaultResultLimit,
            SearchToolSettings.MinMaxResults,
            SearchToolSettings.MaxMaxResults);

        IconKey = AppIconKeys.ToolSearch;
        Id = Title = "Search";

        SelectedModeOption = ModeOptions[0];
        SelectedScopeOption = ScopeOptions[0];
        SelectedFileMatchOption = FileMatchOptions[0];

        FileResultsSource = CreateFileResultsSource();
        ChangeResultsSource = CreateChangeResultsSource();
        FileResultsSource.RowSelection!.SingleSelect = true;
        ChangeResultsSource.RowSelection!.SingleSelect = true;
        FileResultsSource.RowSelection.SelectionChanged += OnFileSelectionChanged;
        ChangeResultsSource.RowSelection.SelectionChanged += OnChangeSelectionChanged;

        this.WhenAnyValue(vm => vm.SelectedModeOption)
            .Where(option => option != null)
            .Subscribe(option => SetMode((SearchMode)option!.Value));
        this.WhenAnyValue(vm => vm.SelectedScopeOption)
            .Where(option => option != null)
            .Subscribe(option => SetScope((SearchScope)option!.Value));
        this.WhenAnyValue(vm => vm.SelectedFileMatchOption)
            .Where(option => option != null)
            .Subscribe(option => FileMatchMode = (FileNameMatchMode)option!.Value);
        this.WhenAnyValue(vm => vm.SelectedFile)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(HasSelectedFile)));
        this.WhenAnyValue(vm => vm.SelectedChange)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(HasSelectedChange)));

        Observable.Merge(
                this.WhenAnyValue(vm => vm.QueryText).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.ExplicitPath).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.StartCL).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.EndCL).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.StartDate).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.EndDate).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.UserFilter).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.ClientFilter).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.ChangedFileFilter).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.MaxResults).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.FileMatchMode).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.IncludeIntegratedChanges).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.IncludeDeletedFiles).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.IgnoreFileNameCase).Select(_ => Unit.Default))
            .ThrottleOnScheduler(TimeSpan.FromMilliseconds(150), global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => UpdatePlanPreview());

        _appState.WhenAnyValue(state => state.ActiveFileRecord, state => state.CurrentDepotPath)
            .ThrottleOnScheduler(TimeSpan.FromMilliseconds(100), global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(ScopeSummary));
                if (Scope == SearchScope.CurrentSelection)
                {
                    UpdatePlanPreview();
                }
            });

        UpdatePlanPreview();
    }

    /// <summary>
    /// Clears results that belong to the previous connection.
    /// </summary>
    public void ResetForConnectionChange()
    {
        CancelActiveSearch();
        FileResults.Clear();
        ChangeResults.Clear();
        SelectedFile = null;
        SelectedChange = null;
        ResultTotals = "No results yet";
        StatusMessage = "Search for a file name, or switch to changelists.";
        UpdatePlanPreview();
    }

    [ReactiveCommand]
    private async Task Search()
    {
        UpdatePlanPreview();
        if (IsFileMode)
        {
            await SearchFilesAsync();
            return;
        }

        await SearchChangesAsync();
    }

    [ReactiveCommand]
    private void Cancel()
    {
        CancelActiveSearch();
        StatusMessage = "Search canceled. The server command may finish in the background.";
    }

    [ReactiveCommand]
    private async Task ShowSelectedFileInNavigator()
    {
        if (SelectedFile != null)
        {
            await _toolNavigationService.ShowInNavigatorAsync(SelectedFile.DepotPath);
        }
    }

    [ReactiveCommand]
    private async Task ShowSelectedFileInHistory()
    {
        if (SelectedFile != null)
        {
            await _toolNavigationService.ShowInHistoryAsync(SelectedFile.DepotPath);
        }
    }

    [ReactiveCommand]
    private async Task ShowSelectedFileInRevisionGraph()
    {
        if (SelectedFile != null)
        {
            await _toolNavigationService.ShowInRevisionGraphAsync(SelectedFile.DepotPath);
        }
    }

    [ReactiveCommand]
    private async Task CopySelectedFilePath()
    {
        if (SelectedFile != null)
        {
            await _clipboardService.SetTextAsync(SelectedFile.DepotPath);
        }
    }

    [ReactiveCommand]
    private async Task OpenSelectedChange()
    {
        if (SelectedChange != null)
        {
            await _toolNavigationService.OpenSubmittedChangeAsync(SelectedChange.ChangeRecord);
        }
    }

    [ReactiveCommand]
    private async Task ShowUserInUsers(string user)
    {
        await _toolNavigationService.ShowUserInUsersAsync(user);
    }

    [ReactiveCommand]
    private async Task ShowChangeResultsInHistory()
    {
        if (ChangeResults.Count == 0)
        {
            return;
        }

        IReadOnlyList<ChangeRecord> changes = ChangeResults.Select(row => row.ChangeRecord).ToList();
        SearchQueryPlan plan = _activeChangePlan;
        await _historyToolViewModel.ShowChangelistResultsAsync(
            changes,
            async () =>
            {
                IReadOnlyList<ChangeSearchResult> refreshed = await _searchService.SearchChangesAsync(plan, true);
                return refreshed.Select(result => result.ChangeRecord).ToList();
            });
        _dockFactoryFactory().ShowTool(_historyToolViewModel);
    }

    [ReactiveCommand]
    private async Task CopySelectedChange()
    {
        if (SelectedChange != null)
        {
            await _clipboardService.SetTextAsync(SelectedChange.Change);
        }
    }

    [ReactiveCommand]
    private async Task CopyPlannedCommand()
    {
        if (!string.IsNullOrWhiteSpace(PlannedCommand))
        {
            await _clipboardService.SetTextAsync(PlannedCommand);
        }
    }

    private async Task SearchFilesAsync()
    {
        if (_activeFilePlan.IsBlocked)
        {
            StatusMessage = _activeFilePlan.Guidance.FirstOrDefault() ?? "Enter a file name to search.";
            return;
        }

        CancelActiveSearch();
        _searchCancellation = new CancellationTokenSource();
        int version = Interlocked.Increment(ref _searchVersion);
        try
        {
            IsLoading = true;
            StatusMessage = "Searching depot files...";
            IReadOnlyList<FilesFileRecord> results = await _searchService.SearchFilesAsync(
                _activeFilePlan,
                _searchCancellation.Token);
            if (version != _searchVersion)
            {
                return;
            }

            FileResults.Clear();
            foreach (FilesFileRecord result in results)
            {
                FileResults.Add(new FileSearchResultRowViewModel(result));
            }

            SelectedFile = null;
            ResultTotals = FormatResultCount(FileResults.Count, "file", "files");
            StatusMessage = FileResults.Count == _activeFilePlan.Query.MaxResults
                ? $"Showing the first {_activeFilePlan.Query.MaxResults} files. Narrow the name or scope for more precise results."
                : FileResults.Count == 0
                    ? "No files matched this name and scope."
                    : "File search complete.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Search canceled.";
        }
        catch (Exception ex)
        {
            StatusMessage = "File search failed.";
            await _notificationService.NotifyError(ex, "File search failed");
        }
        finally
        {
            if (version == _searchVersion)
            {
                IsLoading = false;
            }
        }
    }

    private async Task SearchChangesAsync()
    {
        if (_activeChangePlan.IsBlocked)
        {
            StatusMessage = _activeChangePlan.Reasons.Concat(_activeChangePlan.Suggestions).FirstOrDefault()
                ?? "Narrow the changelist search.";
            return;
        }

        CancelActiveSearch();
        _searchCancellation = new CancellationTokenSource();
        int version = Interlocked.Increment(ref _searchVersion);
        try
        {
            IsLoading = true;
            StatusMessage = "Searching submitted changelists...";
            IReadOnlyList<ChangeSearchResult> results = await _searchService.SearchChangesAsync(
                _activeChangePlan,
                allowExpensive: true,
                _searchCancellation.Token);
            if (version != _searchVersion)
            {
                return;
            }

            ChangeResults.Clear();
            foreach (ChangeSearchResult result in results)
            {
                ChangeResults.Add(new SearchResultRowViewModel(result));
            }

            SelectedChange = null;
            ResultTotals = FormatResultCount(ChangeResults.Count, "changelist", "changelists");
            if (_activeChangePlan.Query.ChangeIds.Count > 0)
            {
                StatusMessage = ChangeResults.Count == 0 ? "Changelist not found or not visible." : "Changelist found.";
            }
            else if (!string.IsNullOrWhiteSpace(_activeChangePlan.Query.DescriptionContains))
            {
                StatusMessage = !string.IsNullOrWhiteSpace(_activeChangePlan.Query.ChangedFileContains)
                    ? $"Checked descriptions and file lists in up to {_activeChangePlan.Query.MaxResults} candidate changelists; found {ChangeResults.Count}."
                    : $"Checked descriptions in the newest {_activeChangePlan.Query.MaxResults} matching changelists; found {ChangeResults.Count}.";
            }
            else if (!string.IsNullOrWhiteSpace(_activeChangePlan.Query.ChangedFileContains))
            {
                StatusMessage = $"Checked file lists in up to {_activeChangePlan.Query.MaxResults} candidate changelists; found {ChangeResults.Count}.";
            }
            else
            {
                StatusMessage = ChangeResults.Count == _activeChangePlan.Query.MaxResults
                    ? $"Showing the newest {_activeChangePlan.Query.MaxResults} changelists. Add filters to narrow the result."
                    : "Changelist search complete.";
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Search canceled.";
        }
        catch (Exception ex)
        {
            StatusMessage = "Changelist search failed.";
            await _notificationService.NotifyError(ex, "Changelist search failed");
        }
        finally
        {
            if (version == _searchVersion)
            {
                IsLoading = false;
            }
        }
    }

    private void UpdatePlanPreview()
    {
        if (IsFileMode)
        {
            _activeFilePlan = _queryPlanner.PlanFiles(BuildFileQuery());
            PlanSummary = _activeFilePlan.Summary;
            PlanDetails = string.Join(Environment.NewLine, _activeFilePlan.Guidance);
            PlannedCommand = _activeFilePlan.Command?.DisplayText ?? string.Empty;
            return;
        }

        SearchQuery parsed = _queryParser.Parse(BuildChangeQuery(), QueryText);
        _activeChangePlan = _queryPlanner.Plan(parsed);
        PlanSummary = _activeChangePlan.Summary;
        PlanDetails = string.Join(
            Environment.NewLine,
            _activeChangePlan.Reasons.Concat(_activeChangePlan.Suggestions));
        PlannedCommand = string.Join(Environment.NewLine, _activeChangePlan.Commands.Select(command => command.DisplayText));
    }

    private FileSearchQuery BuildFileQuery() => new()
    {
        SearchText = QueryText,
        Scope = Scope,
        ExplicitPath = ResolveEffectivePath(),
        MatchMode = FileMatchMode,
        StartChange = StartCL,
        EndChange = EndCL,
        StartDate = StartDate,
        EndDate = EndDate,
        IncludeDeleted = IncludeDeletedFiles,
        IgnoreCase = IgnoreFileNameCase,
        MaxResults = MaxResults
    };

    private SearchQuery BuildChangeQuery() => new()
    {
        Mode = SearchMode.Changelists,
        Scope = Scope,
        ExplicitPath = ResolveEffectivePath(),
        StartChange = StartCL,
        EndChange = EndCL,
        StartDate = StartDate,
        EndDate = EndDate,
        User = UserFilter,
        Client = ClientFilter,
        ChangedFileContains = ChangedFileFilter,
        Status = ChangeSearchStatus.Submitted,
        IncludeIntegratedChanges = IncludeIntegratedChanges,
        DescriptionMode = SearchDescriptionMode.Preview,
        MaxResults = MaxResults
    };

    private string? ResolveEffectivePath() => Scope switch
    {
        SearchScope.CurrentSelection => ResolveCurrentPath(),
        SearchScope.ExplicitDepotPath => ExplicitPath,
        _ => "//..."
    };

    private string? ResolveCurrentPath()
    {
        if (_appState.ActiveFileRecord is { } activeFile)
        {
            return activeFile.IsDirectory ? $"{activeFile.Dir}/..." : activeFile.DepotFile;
        }

        if (!string.IsNullOrWhiteSpace(_appState.CurrentDepotPath) && _appState.CurrentDepotPath != "/")
        {
            return _appState.CurrentDepotPath;
        }

        return null;
    }

    private void SetMode(SearchMode mode)
    {
        if (Mode != mode)
        {
            Mode = mode;
        }

        CancelActiveSearch();
        SelectedFile = null;
        SelectedChange = null;
        ResultTotals = mode == SearchMode.Files
            ? FormatResultCount(FileResults.Count, "file", "files")
            : FormatResultCount(ChangeResults.Count, "changelist", "changelists");
        StatusMessage = mode == SearchMode.Files
            ? "Search for a file name or partial path."
            : "Search description text or enter an exact changelist number.";
        this.RaisePropertyChanged(nameof(IsFileMode));
        this.RaisePropertyChanged(nameof(IsChangelistMode));
        this.RaisePropertyChanged(nameof(SearchPlaceholder));
        this.RaisePropertyChanged(nameof(SearchHint));
        UpdatePlanPreview();
    }

    private void SetScope(SearchScope scope)
    {
        if (Scope != scope)
        {
            Scope = scope;
        }

        this.RaisePropertyChanged(nameof(IsExplicitPathScope));
        this.RaisePropertyChanged(nameof(ScopeSummary));
        UpdatePlanPreview();
    }

    private void OnFileSelectionChanged(object? sender, EventArgs e)
    {
        if (sender is TreeDataGridRowSelectionModel<FileSearchResultRowViewModel> selection)
        {
            SelectedFile = selection.SelectedItem;
        }
    }

    private void OnChangeSelectionChanged(object? sender, EventArgs e)
    {
        if (sender is not TreeDataGridRowSelectionModel<SearchResultRowViewModel> selection)
        {
            return;
        }

        SelectedChange = selection.SelectedItem;
        if (SelectedChange != null)
        {
            _appState.ActiveChangeRecord = SelectedChange.ChangeRecord;
        }
    }

    private void CancelActiveSearch()
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = null;
        Interlocked.Increment(ref _searchVersion);
        IsLoading = false;
    }

    private FlatTreeDataGridSource<FileSearchResultRowViewModel> CreateFileResultsSource()
    {
        return new FlatTreeDataGridSource<FileSearchResultRowViewModel>(FileResults)
        {
            Columns =
            {
                new TextColumn<FileSearchResultRowViewModel, string>("Name", row => row.Name, new GridLength(2, GridUnitType.Star)),
                new TextColumn<FileSearchResultRowViewModel, string>("Depot path", row => row.DepotPath, new GridLength(5, GridUnitType.Star)),
                new TextColumn<FileSearchResultRowViewModel, string>("Head CL", row => row.HeadChange, new GridLength(1, GridUnitType.Star)),
                new TextColumn<FileSearchResultRowViewModel, string>("Revision", row => row.Revision, new GridLength(1, GridUnitType.Star)),
                new TextColumn<FileSearchResultRowViewModel, string>("Action", row => row.Action, new GridLength(1, GridUnitType.Star)),
                new TextColumn<FileSearchResultRowViewModel, string>("Type", row => row.Type, new GridLength(1, GridUnitType.Star))
            }
        };
    }

    private FlatTreeDataGridSource<SearchResultRowViewModel> CreateChangeResultsSource()
    {
        return new FlatTreeDataGridSource<SearchResultRowViewModel>(ChangeResults)
        {
            Columns =
            {
                new TextColumn<SearchResultRowViewModel, string>("Change", row => row.Change, new GridLength(1, GridUnitType.Star),
                    new TextColumnOptions<SearchResultRowViewModel>
                    {
                        CompareAscending = (left, right) => CompareChangeIds(left?.Change, right?.Change),
                        CompareDescending = (left, right) => CompareChangeIds(right?.Change, left?.Change)
                    }),
                new TextColumn<SearchResultRowViewModel, string>("Date", row => row.DateText, new GridLength(1.4, GridUnitType.Star)),
                new TemplateColumn<SearchResultRowViewModel>(
                    "User",
                    "SearchUserCell",
                    width: new GridLength(1.2, GridUnitType.Star),
                    options: new TemplateColumnOptions<SearchResultRowViewModel>
                    {
                        CompareAscending = (left, right) => StringComparer.OrdinalIgnoreCase.Compare(left?.User, right?.User),
                        CompareDescending = (left, right) => StringComparer.OrdinalIgnoreCase.Compare(right?.User, left?.User)
                    }),
                new TextColumn<SearchResultRowViewModel, string>("Workspace", row => row.Client, new GridLength(1.5, GridUnitType.Star)),
                new TextColumn<SearchResultRowViewModel, string>("Matching files", row => row.MatchingFiles, new GridLength(3, GridUnitType.Star)),
                new TextColumn<SearchResultRowViewModel, string>("Description", row => row.Description, new GridLength(5, GridUnitType.Star))
            }
        };
    }

    private static string FormatResultCount(int count, string singular, string plural) =>
        count == 0 ? "0 results" : $"{count} {(count == 1 ? singular : plural)}";

    private static int CompareChangeIds(string? left, string? right)
    {
        if (long.TryParse(left, out long leftValue) && long.TryParse(right, out long rightValue))
        {
            return leftValue.CompareTo(rightValue);
        }

        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }
}

/// <summary>
/// Presents one depot file search result.
/// </summary>
public sealed class FileSearchResultRowViewModel
{
    /// <summary>
    /// Initializes a file result row from Perforce metadata.
    /// </summary>
    public FileSearchResultRowViewModel(FilesFileRecord record)
    {
        Record = record;
    }

    /// <summary>
    /// Gets the underlying Perforce file record.
    /// </summary>
    public FilesFileRecord Record { get; }

    /// <summary>
    /// Gets the file's base name.
    /// </summary>
    public string Name
    {
        get
        {
            int separator = Record.DepotFile.LastIndexOf('/');
            return separator >= 0 ? Record.DepotFile[(separator + 1)..] : Record.DepotFile;
        }
    }

    /// <summary>
    /// Gets the full depot path.
    /// </summary>
    public string DepotPath => Record.DepotFile;

    /// <summary>
    /// Gets the head changelist identifier.
    /// </summary>
    public string HeadChange => Record.Change;

    /// <summary>
    /// Gets the head revision display text.
    /// </summary>
    public string Revision => string.IsNullOrWhiteSpace(Record.Rev) ? string.Empty : $"#{Record.Rev}";

    /// <summary>
    /// Gets the head revision action.
    /// </summary>
    public string Action => Record.Action;

    /// <summary>
    /// Gets the Perforce file type.
    /// </summary>
    public string Type => Record.Type;
}

/// <summary>
/// Presents one submitted changelist search result.
/// </summary>
public sealed class SearchResultRowViewModel
{
    /// <summary>
    /// Initializes a changelist result row.
    /// </summary>
    public SearchResultRowViewModel(ChangeSearchResult result)
    {
        ChangeRecord = result.ChangeRecord;
        MatchSummary = result.MatchSummary;
        MatchingFiles = string.Join(Environment.NewLine, result.MatchingFiles);
    }

    /// <summary>
    /// Gets the underlying changelist record.
    /// </summary>
    public ChangeRecord ChangeRecord { get; }

    /// <summary>
    /// Gets the changelist identifier.
    /// </summary>
    public string Change => ChangeRecord.Change;

    /// <summary>
    /// Gets the local date display text.
    /// </summary>
    public string DateText => ChangeRecord.DateTime.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    /// <summary>
    /// Gets the changelist user.
    /// </summary>
    public string User => ChangeRecord.User;

    /// <summary>
    /// Gets the changelist workspace.
    /// </summary>
    public string Client => ChangeRecord.Client;

    /// <summary>
    /// Gets why the result matched.
    /// </summary>
    public string MatchSummary { get; }

    /// <summary>
    /// Gets matching depot paths as display text.
    /// </summary>
    public string MatchingFiles { get; }

    /// <summary>
    /// Gets the changelist description.
    /// </summary>
    public string Description => ChangeRecord.Desc;
}
