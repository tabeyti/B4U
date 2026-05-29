using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Reactive;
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
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

/// <summary>
/// ViewModel for the Search tool.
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
    private readonly UserSettings _userSettings;
    private CancellationTokenSource? _searchCancellation;
    private int _searchVersion;
    private SearchQueryPlan _activePlan = new();

    [Reactive] private string _queryText = string.Empty;
    [Reactive] private string _startCL = string.Empty;
    [Reactive] private string _endCL = string.Empty;
    [Reactive] private string _filePathQuery = string.Empty;
    [Reactive] private string _userFilter = string.Empty;
    [Reactive] private string _clientFilter = string.Empty;
    [Reactive] private string _descriptionFilter = string.Empty;
    [Reactive] private int _maxResults = SearchToolSettings.DefaultMaxResults;
    [Reactive] private SearchScope _scope = SearchScope.CurrentSelection;
    [Reactive] private ChangeSearchStatus _status = ChangeSearchStatus.Submitted;
    [Reactive] private SearchDescriptionMode _descriptionMode = SearchDescriptionMode.Preview;
    [Reactive] private bool _includeIntegratedChanges;
    [Reactive] private bool _allowExpensiveSearch;
    [Reactive] private string _planSummary = string.Empty;
    [Reactive] private string _planDetails = string.Empty;
    [Reactive] private string _plannedCommand = string.Empty;
    [Reactive] private SearchCost _planCost = SearchCost.Blocked;
    [Reactive] private string _resultTotals = "0 results";
    [Reactive] private string _statusMessage = string.Empty;
    [Reactive] private SearchResultRowViewModel? _selectedResult;
    [Reactive] private object? _selectedItem;

    /// <summary>
    /// Gets available search scopes for the UI.
    /// </summary>
    public IReadOnlyList<SearchScope> AvailableScopes { get; } =
    [
        SearchScope.CurrentSelection,
        SearchScope.ExplicitDepotPath,
        SearchScope.EntireDepot
    ];

    /// <summary>
    /// Gets available changelist status filters for the UI.
    /// </summary>
    public IReadOnlyList<ChangeSearchStatus> AvailableStatuses { get; } =
    [
        ChangeSearchStatus.Submitted,
        ChangeSearchStatus.Pending,
        ChangeSearchStatus.Shelved,
        ChangeSearchStatus.Any
    ];

    /// <summary>
    /// Gets available description modes for the UI.
    /// </summary>
    public IReadOnlyList<SearchDescriptionMode> AvailableDescriptionModes { get; } =
    [
        SearchDescriptionMode.Short,
        SearchDescriptionMode.Preview,
        SearchDescriptionMode.Full
    ];

    /// <summary>
    /// Gets all current result rows.
    /// </summary>
    public ObservableCollection<SearchResultRowViewModel> Results { get; } = [];

    /// <summary>
    /// Gets the TreeDataGrid source for results.
    /// </summary>
    public FlatTreeDataGridSource<SearchResultRowViewModel> ResultsSource { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="SearchToolViewModel"/> class.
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
        _userSettings = userSettings;

        SearchToolSettings settings = _userSettings.SearchTool ?? new SearchToolSettings();
        _userSettings.SearchTool = settings;
        MaxResults = Math.Clamp(settings.DefaultResultLimit, SearchToolSettings.MinMaxResults, SearchToolSettings.MaxMaxResults);
        Status = settings.DefaultStatus;

        IconKey = AppIconKeys.ToolSearch;
        Id = Title = "Search";

        ResultsSource = new FlatTreeDataGridSource<SearchResultRowViewModel>(Results)
        {
            Columns =
            {
                new TextColumn<SearchResultRowViewModel, string>(
                    "Change",
                    row => row.Change,
                    width: new GridLength(100),
                    options: new TextColumnOptions<SearchResultRowViewModel>
                    {
                        CompareAscending = (x, y) => CompareChangeIds(x?.Change, y?.Change),
                        CompareDescending = (x, y) => CompareChangeIds(y?.Change, x?.Change)
                    }),
                new TextColumn<SearchResultRowViewModel, string>(
                    "Date",
                    row => row.DateText,
                    width: new GridLength(145)),
                new TextColumn<SearchResultRowViewModel, string>(
                    "User",
                    row => row.User,
                    width: new GridLength(1, GridUnitType.Star)),
                new TextColumn<SearchResultRowViewModel, string>(
                    "Client",
                    row => row.Client,
                    width: new GridLength(1, GridUnitType.Star)),
                new TextColumn<SearchResultRowViewModel, string>(
                    "Match",
                    row => row.MatchSummary,
                    width: new GridLength(1.2, GridUnitType.Star)),
                new TemplateColumn<SearchResultRowViewModel>(
                    "Description",
                    "DescriptionCell",
                    width: new GridLength(4, GridUnitType.Star),
                    options: new TemplateColumnOptions<SearchResultRowViewModel>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Description, y?.Description),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Description, x?.Description)
                    })
            }
        };
        ResultsSource.RowSelection!.SingleSelect = true;
        ResultsSource.RowSelection.SelectionChanged += OnResultSelectionChanged;

        Observable.Merge(
                this.WhenAnyValue(vm => vm.QueryText).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.StartCL).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.EndCL).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.FilePathQuery).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.UserFilter).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.ClientFilter).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.DescriptionFilter).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.MaxResults).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.Scope).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.Status).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.DescriptionMode).Select(_ => Unit.Default),
                this.WhenAnyValue(vm => vm.IncludeIntegratedChanges).Select(_ => Unit.Default))
            .Throttle(TimeSpan.FromMilliseconds(150), global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => UpdatePlanPreview());

        UpdatePlanPreview();
    }

    /// <summary>
    /// Clears connection-scoped state.
    /// </summary>
    public void ResetForConnectionChange()
    {
        CancelActiveSearch();
        Results.Clear();
        SelectedResult = null;
        SelectedItem = null;
        ResultTotals = "0 results";
        StatusMessage = string.Empty;
        UpdatePlanPreview();
    }

    [ReactiveCommand]
    private async Task Search()
    {
        UpdatePlanPreview();

        if (_activePlan.IsBlocked)
        {
            await _notificationService.NotifyWarning(_activePlan.Reasons.FirstOrDefault() ?? "Search is blocked.", "Search");
            return;
        }

        if (_activePlan.Cost == SearchCost.Expensive
            && _userSettings.SearchTool.RequireConfirmationForExpensiveSearch
            && !AllowExpensiveSearch)
        {
            StatusMessage = "Enable expensive search override to run this query.";
            await _notificationService.NotifyWarning(StatusMessage, "Search");
            return;
        }

        CancelActiveSearch();
        _searchCancellation = new CancellationTokenSource();
        int version = Interlocked.Increment(ref _searchVersion);

        try
        {
            IsLoading = true;
            StatusMessage = "Searching...";
            IReadOnlyList<ChangeSearchResult> results = await _searchService.SearchChangesAsync(
                _activePlan,
                AllowExpensiveSearch,
                _searchCancellation.Token);

            if (version != _searchVersion)
            {
                return;
            }

            Results.Clear();
            foreach (ChangeSearchResult result in results)
            {
                Results.Add(new SearchResultRowViewModel(result));
            }

            ResultTotals = $"{Results.Count} result{(Results.Count == 1 ? string.Empty : "s")}";
            StatusMessage = Results.Count == _activePlan.Query.MaxResults
                ? $"Result limit reached at {_activePlan.Query.MaxResults}; narrow the query for more precision."
                : "Search complete.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Search canceled.";
        }
        catch (Exception ex)
        {
            StatusMessage = "Search failed.";
            await _notificationService.NotifyError(ex, "Search failed");
        }
        finally
        {
            if (version == _searchVersion)
            {
                IsLoading = false;
            }
        }
    }

    [ReactiveCommand]
    private void Cancel()
    {
        CancelActiveSearch();
        StatusMessage = "Search canceled.";
    }

    [ReactiveCommand]
    private async Task ShowInHistory()
    {
        if (Results.Count == 0)
        {
            return;
        }

        IReadOnlyList<ChangeRecord> changes = Results.Select(row => row.ChangeRecord).ToList();
        SearchQueryPlan plan = _activePlan;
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
    private async Task OpenSelectedChange()
    {
        if (SelectedResult == null)
        {
            return;
        }

        await _toolNavigationService.OpenSubmittedChangeAsync(SelectedResult.ChangeRecord);
    }

    [ReactiveCommand]
    private async Task CopySelectedChange()
    {
        if (SelectedResult == null)
        {
            return;
        }

        await _clipboardService.SetTextAsync(SelectedResult.Change);
    }

    [ReactiveCommand]
    private async Task CopyPlannedCommand()
    {
        if (string.IsNullOrWhiteSpace(PlannedCommand))
        {
            return;
        }

        await _clipboardService.SetTextAsync(PlannedCommand);
    }

    private void UpdatePlanPreview()
    {
        SearchQuery baseQuery = BuildBaseQuery();
        SearchQuery parsed = _queryParser.Parse(baseQuery, QueryText);
        _activePlan = _queryPlanner.Plan(parsed);
        PlanCost = _activePlan.Cost;
        PlanSummary = _activePlan.Summary;
        PlanDetails = string.Join(Environment.NewLine, _activePlan.Reasons.Concat(_activePlan.Suggestions));
        PlannedCommand = _activePlan.Commands.FirstOrDefault()?.DisplayText ?? string.Empty;
    }

    private SearchQuery BuildBaseQuery()
    {
        string? explicitPath = Scope switch
        {
            SearchScope.CurrentSelection => ResolveCurrentPath(),
            SearchScope.ExplicitDepotPath => FilePathQuery,
            SearchScope.EntireDepot => "//...",
            _ => FilePathQuery
        };

        return new SearchQuery
        {
            Scope = Scope,
            ExplicitPath = explicitPath,
            StartChange = StartCL,
            EndChange = EndCL,
            User = UserFilter,
            Client = ClientFilter,
            Status = Status,
            DescriptionContains = DescriptionFilter,
            IncludeIntegratedChanges = IncludeIntegratedChanges,
            DescriptionMode = DescriptionMode,
            MaxResults = Math.Clamp(MaxResults, SearchToolSettings.MinMaxResults, SearchToolSettings.MaxMaxResults)
        };
    }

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

        return FilePathQuery;
    }

    private void OnResultSelectionChanged(object? sender, EventArgs e)
    {
        if (sender is not TreeDataGridRowSelectionModel<SearchResultRowViewModel> source)
        {
            return;
        }

        SelectedResult = source.SelectedItem;
        SelectedItem = source.SelectedItem;
        if (SelectedResult != null)
        {
            _appState.ActiveChangeRecord = SelectedResult.ChangeRecord;
        }
    }

    private void CancelActiveSearch()
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = null;
        Interlocked.Increment(ref _searchVersion);
    }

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
/// Row ViewModel for changelist search results.
/// </summary>
public sealed class SearchResultRowViewModel
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SearchResultRowViewModel"/> class.
    /// </summary>
    /// <param name="result">The search result.</param>
    public SearchResultRowViewModel(ChangeSearchResult result)
    {
        ChangeRecord = result.ChangeRecord;
        MatchSummary = result.MatchSummary;
    }

    /// <summary>
    /// Gets the underlying changelist record.
    /// </summary>
    public ChangeRecord ChangeRecord { get; }

    /// <summary>
    /// Gets the changelist ID.
    /// </summary>
    public string Change => ChangeRecord.Change;

    /// <summary>
    /// Gets the result date display text.
    /// </summary>
    public string DateText => ChangeRecord.DateTime.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    /// <summary>
    /// Gets the changelist user.
    /// </summary>
    public string User => ChangeRecord.User;

    /// <summary>
    /// Gets the changelist client.
    /// </summary>
    public string Client => ChangeRecord.Client;

    /// <summary>
    /// Gets the result matching reason.
    /// </summary>
    public string MatchSummary { get; }

    /// <summary>
    /// Gets the changelist description.
    /// </summary>
    public string Description => ChangeRecord.Desc;
}
