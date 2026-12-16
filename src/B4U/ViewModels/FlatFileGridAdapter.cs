using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using DynamicData;
using B4U.Perforce.Records;
using ReactiveUI;

namespace B4U.ViewModels;

/// <summary>
/// Composable flat file-grid view model for dialogs and other view models that cannot inherit
/// <see cref="FlatFileGridViewModelBase{TRow}"/>.
/// </summary>
/// <typeparam name="TRow">The row type shown by the grid.</typeparam>
public sealed class FlatFileGridAdapter<TRow> : ReactiveObject, IFlatFileGridViewModel
    where TRow : class
{
    private const string AllTypesOption = "All";
    private readonly Func<TRow, string> _getPath;
    private readonly Func<TRow, string> _getAction;
    private readonly Func<TRow, string> _getType;
    private readonly Func<TRow, IEnumerable<string>> _getSearchText;

    private string _textFilter = string.Empty;
    private string _actionFilter = ActionType.All.ToString();
    private string _typeFilter = AllTypesOption;
    private bool _showFileNameOnly = true;
    private int _currentPage = 1;
    private int _pageSize = 50;
    private int _totalCount;
    private string _resultTotals = string.Empty;
    private bool _isContentVisible = true;
    private bool _isLoading;

    /// <summary>
    /// Initializes a new instance of the <see cref="FlatFileGridAdapter{TRow}"/> class.
    /// </summary>
    public FlatFileGridAdapter(
        string headerText,
        Action<FlatTreeDataGridSource<TRow>> configureSource,
        Func<TRow, string> getPath,
        Func<TRow, string>? getAction = null,
        Func<TRow, string>? getType = null,
        Func<TRow, IEnumerable<string>>? getSearchText = null)
    {
        HeaderText = headerText;
        _getPath = getPath;
        _getAction = getAction ?? (_ => string.Empty);
        _getType = getType ?? (_ => string.Empty);
        _getSearchText = getSearchText ?? DefaultSearchText;
        TypeOptions.Add(AllTypesOption);

        Source = new FlatTreeDataGridSource<TRow>(DisplayableItems);
        configureSource(Source);

        LoadPageCommand = ReactiveCommand.Create<int>(LoadPage);
        ActionFilterCommand = ReactiveCommand.Create<string>(ApplyActionFilter);
        TypeFilterCommand = ReactiveCommand.Create<string>(ApplyTypeFilter);
        ToggleContentVisibilityCommand = ReactiveCommand.Create(ToggleContentVisibility);
    }

    /// <summary>
    /// Gets every loaded item before filtering and paging.
    /// </summary>
    public ObservableCollection<TRow> AllItems { get; } = [];

    /// <summary>
    /// Gets the current filtered page shown by the grid.
    /// </summary>
    public ObservableCollection<TRow> DisplayableItems { get; } = [];

    /// <summary>
    /// Gets the available file type filter options.
    /// </summary>
    public ObservableCollection<string> TypeOptions { get; } = [];

    /// <summary>
    /// Gets the concrete grid source.
    /// </summary>
    public FlatTreeDataGridSource<TRow> Source { get; }

    /// <inheritdoc/>
    public string HeaderText { get; set; }

    /// <inheritdoc/>
    public string LoadingMessage { get; set; } = "Loading files...";

    /// <inheritdoc/>
    public string TextFilterWatermark { get; set; } = "Filter by path";

    /// <inheritdoc/>
    public string ActionFilterGroupName { get; set; } = $"{typeof(TRow).Name}ActionFilters";

    /// <inheritdoc/>
    public bool ShowTypeFilter { get; set; } = true;

    /// <inheritdoc/>
    public bool ShowActionFilter { get; set; } = true;

    /// <inheritdoc/>
    public bool ShowNameOnlyToggle { get; set; }

    /// <inheritdoc/>
    public bool ShowReadFilter { get; set; }

    /// <inheritdoc/>
    public bool ShowSelectionActions { get; set; }

    /// <inheritdoc/>
    public bool ShowSelectedCount { get; set; }

    /// <inheritdoc/>
    public bool ShowResultTotals { get; set; } = true;

    /// <inheritdoc/>
    public bool CanCollapseContent { get; set; }

    /// <inheritdoc/>
    public bool CanUserSortColumns { get; set; } = true;

    /// <inheritdoc/>
    public bool EnableSmoothScroll { get; set; } = true;

    /// <inheritdoc/>
    public bool EnableFileContextMenu { get; set; }

    /// <inheritdoc/>
    public bool EnableDiffOnDoubleTap { get; set; }

    /// <inheritdoc/>
    public bool EnableDragDrop { get; set; }

    /// <inheritdoc/>
    public bool EnableDropTarget { get; set; }

    /// <inheritdoc/>
    public string DragDropControlId { get; set; } = string.Empty;

    /// <inheritdoc/>
    public string DropTargetAcceptedTypes { get; set; } = string.Empty;

    /// <inheritdoc/>
    public string PageSizeOptions { get; set; } = "25, 50, 100, 250, 1000";

    /// <inheritdoc/>
    public bool IsLoading
    {
        get => _isLoading;
        set => this.RaiseAndSetIfChanged(ref _isLoading, value);
    }

    /// <inheritdoc/>
    public ITreeDataGridSource? GridSource => Source;

    /// <inheritdoc/>
    public string TextFilter
    {
        get => _textFilter;
        set
        {
            this.RaiseAndSetIfChanged(ref _textFilter, value);
            CurrentPage = 1;
            Refresh();
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> AvailableTypeOptions => TypeOptions;

    /// <inheritdoc/>
    public string TypeFilter
    {
        get => _typeFilter;
        set
        {
            this.RaiseAndSetIfChanged(ref _typeFilter, value);
            CurrentPage = 1;
            Refresh();
        }
    }

    /// <inheritdoc/>
    public string ActionFilter
    {
        get => _actionFilter;
        set
        {
            this.RaiseAndSetIfChanged(ref _actionFilter, value);
            CurrentPage = 1;
            Refresh();
        }
    }

    /// <inheritdoc/>
    public bool ShowFileNameOnly
    {
        get => _showFileNameOnly;
        set => this.RaiseAndSetIfChanged(ref _showFileNameOnly, value);
    }

    /// <inheritdoc/>
    public bool HideReadFiles { get; set; }

    /// <inheritdoc/>
    public int CurrentPage
    {
        get => _currentPage;
        set => this.RaiseAndSetIfChanged(ref _currentPage, Math.Max(1, value));
    }

    /// <inheritdoc/>
    public int PageSize
    {
        get => _pageSize;
        set
        {
            this.RaiseAndSetIfChanged(ref _pageSize, Math.Max(1, value));
            CurrentPage = 1;
            Refresh();
        }
    }

    /// <inheritdoc/>
    public int TotalCount
    {
        get => _totalCount;
        private set => this.RaiseAndSetIfChanged(ref _totalCount, value);
    }

    /// <inheritdoc/>
    public int SelectedCount { get; set; }

    /// <inheritdoc/>
    public string ResultTotals
    {
        get => _resultTotals;
        private set => this.RaiseAndSetIfChanged(ref _resultTotals, value);
    }

    /// <inheritdoc/>
    public ICommand LoadPageCommand { get; }

    /// <inheritdoc/>
    public ICommand ActionFilterCommand { get; }

    /// <inheritdoc/>
    public ICommand TypeFilterCommand { get; }

    /// <inheritdoc/>
    public ICommand? SelectAllFilteredItemsCommand { get; set; }

    /// <inheritdoc/>
    public ICommand? ClearSelectionCommand { get; set; }

    /// <inheritdoc/>
    public ICommand? ToggleContentVisibilityCommand { get; }

    /// <inheritdoc/>
    public ICommand? RowDoubleTapCommand { get; set; }

    /// <inheritdoc/>
    public ICommand? RowAltClickCommand { get; set; }

    /// <inheritdoc/>
    public bool IsContentVisible
    {
        get => _isContentVisible;
        set => this.RaiseAndSetIfChanged(ref _isContentVisible, value);
    }

    /// <summary>
    /// Replaces the loaded rows and refreshes filters, paging, and totals.
    /// </summary>
    /// <param name="items">The rows to show in the grid.</param>
    public void ReplaceItems(IEnumerable<TRow> items)
    {
        AllItems.Clear();
        AllItems.AddRange(items);
        RefreshTypeOptions();
        CurrentPage = 1;
        Refresh();
    }

    /// <summary>
    /// Clears all rows and resets filter state.
    /// </summary>
    public void Clear()
    {
        AllItems.Clear();
        DisplayableItems.Clear();
        CurrentPage = 1;
        TotalCount = 0;
        ResultTotals = string.Empty;
        ResetTypeOptions();
    }

    /// <summary>
    /// Refreshes the filtered, paged rows from the current backing collection.
    /// </summary>
    public void Refresh()
    {
        List<TRow> filteredItems = [];
        foreach (TRow item in AllItems)
        {
            if (MatchesFilter(item))
            {
                filteredItems.Add(item);
            }
        }

        TotalCount = filteredItems.Count;

        int totalPages = Math.Max(1, (int)Math.Ceiling((double)Math.Max(TotalCount, 1) / PageSize));
        if (CurrentPage > totalPages)
        {
            CurrentPage = totalPages;
        }

        IReadOnlyList<TRow> pagedItems = filteredItems
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        DisplayableItems.Clear();
        DisplayableItems.AddRange(pagedItems);
        ResultTotals = $"{DisplayableItems.Count} / {TotalCount}";
    }

    private void LoadPage(int pageNumber)
    {
        CurrentPage = pageNumber;
        Refresh();
    }

    private void ApplyActionFilter(string action)
    {
        ActionFilter = action;
    }

    private void ApplyTypeFilter(string type)
    {
        TypeFilter = type;
    }

    private void ToggleContentVisibility()
    {
        IsContentVisible = !IsContentVisible;
    }

    private bool MatchesFilter(TRow item)
    {
        if (!string.IsNullOrWhiteSpace(TextFilter))
        {
            string filter = TextFilter.Trim();
            bool matches = false;
            foreach (string text in _getSearchText(item))
            {
                if (!string.IsNullOrWhiteSpace(text)
                    && text.Contains(filter, StringComparison.OrdinalIgnoreCase))
                {
                    matches = true;
                    break;
                }
            }

            if (!matches)
            {
                return false;
            }
        }

        string action = _getAction(item);
        if (!string.IsNullOrWhiteSpace(ActionFilter)
            && !ActionFilter.Equals(ActionType.All.ToString(), StringComparison.OrdinalIgnoreCase)
            && !action.Contains(ActionFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string type = _getType(item);
        if (!string.IsNullOrWhiteSpace(TypeFilter)
            && !TypeFilter.Equals(AllTypesOption, StringComparison.OrdinalIgnoreCase)
            && !type.Equals(TypeFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private IEnumerable<string> DefaultSearchText(TRow item)
    {
        yield return _getPath(item);
        yield return _getAction(item);
        yield return _getType(item);
    }

    private void RefreshTypeOptions()
    {
        List<string> types = AllItems
            .Select(_getType)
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
}
