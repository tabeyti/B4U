using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using Avalonia.Controls;
using DynamicData;
using B4U.Configuration;
using B4U.Perforce.Records;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels;

/// <summary>
/// Provides shared filtering and pagination behavior for flat file-oriented TreeDataGrid tools.
/// </summary>
/// <typeparam name="TRow">The row view model or record type shown by the grid.</typeparam>
public abstract partial class FlatFileGridViewModelBase<TRow> : ToolViewModelBase, IFlatFileGridViewModel
{
    private const string AllTypesOption = "All";

    /// <summary>
    /// Initializes a new instance of the <see cref="FlatFileGridViewModelBase{TRow}"/> class.
    /// </summary>
    /// <param name="userSettings">The user settings used to seed paging defaults.</param>
    protected FlatFileGridViewModelBase(UserSettings userSettings)
    {
        _pageSize = userSettings.DefaultPageSize;
        TypeOptions.Add(AllTypesOption);

        this.WhenAnyValue(vm => vm.TextFilter, vm => vm.ActionFilter, vm => vm.TypeFilter, vm => vm.PageSize)
            .Subscribe(_ =>
            {
                CurrentPage = 1;
                Refresh();
            });

        this.WhenAnyValue(vm => vm.DisplayableItems.Count, vm => vm.TotalCount,
                (displayable, total) => $"{displayable} / {total}")
            .BindTo(this, vm => vm.ResultTotals);
    }

    /// <summary>
    /// Gets the unfiltered backing collection for the grid.
    /// </summary>
    public ObservableCollection<TRow> AllItems { get; } = [];

    /// <summary>
    /// Gets the current paged collection displayed in the grid.
    /// </summary>
    public ObservableCollection<TRow> DisplayableItems { get; } = [];

    /// <summary>
    /// Gets the available file-type filter options.
    /// </summary>
    public ObservableCollection<string> TypeOptions { get; } = [];

    /// <summary>
    /// Gets or sets the free-text path filter.
    /// </summary>
    [Reactive] private string _textFilter = string.Empty;

    /// <summary>
    /// Gets or sets the action filter.
    /// </summary>
    [Reactive] private string _actionFilter = ActionType.All.ToString();

    /// <summary>
    /// Gets or sets the selected file-type filter.
    /// </summary>
    [Reactive] private string _typeFilter = AllTypesOption;

    /// <summary>
    /// Gets or sets a value indicating whether only filenames should be shown.
    /// </summary>
    [Reactive] private bool _showFileNameOnly;

    /// <summary>
    /// Gets or sets the current page number.
    /// </summary>
    [Reactive] private int _currentPage = 1;

    /// <summary>
    /// Gets or sets the current page size.
    /// </summary>
    [Reactive] private int _pageSize = UserSettings.DefaultPageSizeValue;

    /// <summary>
    /// Gets or sets the current filtered item count.
    /// </summary>
    [Reactive] private int _totalCount;

    /// <summary>
    /// Gets or sets the current result totals label.
    /// </summary>
    [Reactive] private string _resultTotals = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the filter and grid body is visible.
    /// </summary>
    [Reactive] private bool _isContentVisible = true;

    [Reactive] private int _selectedCount = 0;

    /// <summary>
    /// Gets the command used to load a specific page.
    /// </summary>
    ICommand? IFlatFileGridViewModel.ToggleContentVisibilityCommand => ToggleContentVisibilityCommand;

    /// <summary>
    /// Gets the bound TreeDataGrid source exposed to the shared control.
    /// </summary>
    public abstract ITreeDataGridSource? GridSource { get; }

    /// <summary>
    /// Gets the type options exposed through the shared control contract.
    /// </summary>
    public IReadOnlyList<string> AvailableTypeOptions => TypeOptions;

    /// <summary>
    /// Gets the action filter command exposed through the shared control contract.
    /// </summary>
    public ICommand ActionFilterCommand => OnlyFilterCommand;

    /// <summary>
    /// Gets the type filter command exposed through the shared control contract.
    /// </summary>
    public ICommand TypeFilterCommand => ApplyTypeFilterCommand;

    /// <summary>
    /// Gets an optional command that selects every item matching the active filters.
    /// </summary>
    public virtual ICommand? SelectAllFilteredItemsCommand => null;

    /// <summary>
    /// Gets an optional command that clears the current selection.
    /// </summary>
    public virtual ICommand? ClearSelectionCommand => null;

    /// <summary>
    /// Gets an optional command executed when Delete is pressed inside the grid.
    /// </summary>
    public virtual ICommand? DeleteSelectedItemsCommand => null;

    /// <summary>
    /// Gets the header text displayed by the shared control.
    /// </summary>
    public virtual string HeaderText => Title;

    /// <inheritdoc />
    public virtual string EmptyMessage => IFlatFileGridViewModel.DefaultEmptyMessage;

    /// <summary>
    /// Gets the loading message displayed by the shared control.
    /// </summary>
    public virtual string LoadingMessage => $"Loading {HeaderText}";

    /// <summary>
    /// Gets the text box watermark used for path filtering.
    /// </summary>
    public virtual string TextFilterWatermark => "Filter by path";

    /// <summary>
    /// Gets the radio button group name used by the action filter bar.
    /// </summary>
    public virtual string ActionFilterGroupName => $"{GetType().Name}ActionFilters";

    /// <summary>
    /// Gets a value indicating whether the type filter should be shown.
    /// </summary>
    public virtual bool ShowTypeFilter => true;

    /// <summary>
    /// Gets a value indicating whether the action filter should be shown.
    /// </summary>
    public virtual bool ShowActionFilter => true;

    /// <summary>
    /// Gets a value indicating whether the filename-only toggle should be shown.
    /// </summary>
    public virtual bool ShowNameOnlyToggle => false;

    /// <summary>
    /// Gets a value indicating whether bulk selection actions should be shown.
    /// </summary>
    public virtual bool ShowSelectionActions => false;

    /// <summary>
    /// Gets a value indicating whether bulk selection actions should be shown.
    /// </summary>
    public virtual bool ShowSelectedCount => false;

    /// <summary>
    /// Gets a value indicating whether result totals should be shown.
    /// </summary>
    public virtual bool ShowResultTotals => true;

    /// <summary>
    /// Gets a value indicating whether the filter and grid body can be collapsed.
    /// </summary>
    public virtual bool CanCollapseContent => false;

    /// <summary>
    /// Gets a value indicating whether column sorting should be enabled.
    /// </summary>
    public virtual bool CanUserSortColumns => false;

    /// <summary>
    /// Gets a value indicating whether smooth scrolling should be attached.
    /// </summary>
    public virtual bool EnableSmoothScroll => true;

    /// <summary>
    /// Gets a value indicating whether file context-menu behavior should be attached.
    /// </summary>
    public virtual bool EnableFileContextMenu => true;

    /// <summary>
    /// Gets a value indicating whether diff-on-double-tap behavior should be attached.
    /// </summary>
    public virtual bool EnableDiffOnDoubleTap => true;

    /// <summary>
    /// Gets a value indicating whether drag behavior should be attached.
    /// </summary>
    public virtual bool EnableDragDrop => false;

    /// <summary>
    /// Gets a value indicating whether drop-target behavior should be attached.
    /// </summary>
    public virtual bool EnableDropTarget => false;

    /// <summary>
    /// Gets the drag/drop control identifier.
    /// </summary>
    public virtual string DragDropControlId => string.Empty;

    /// <summary>
    /// Gets the accepted type list for drop-target behavior.
    /// </summary>
    public virtual string DropTargetAcceptedTypes => string.Empty;

    /// <summary>
    /// Gets the page-size options used by the pagination control.
    /// </summary>
    public virtual string PageSizeOptions => "10, 20, 100, 1000";

    /// <summary>
    /// Gets an optional row double-tap command.
    /// </summary>
    public virtual ICommand? RowDoubleTapCommand => null;

    ICommand IFlatFileGridViewModel.LoadPageCommand => LoadPageCommand;

    /// <summary>
    /// Applies an action-only filter and refreshes the grid.
    /// </summary>
    /// <param name="action">The action filter to apply.</param>
    [ReactiveCommand]
    public void OnlyFilter(string action)
    {
        ActionFilter = action;
        Refresh();
    }

    /// <summary>
    /// Applies a file type filter and refreshes the grid.
    /// </summary>
    /// <param name="type">The type filter to apply.</param>
    [ReactiveCommand]
    public void ApplyTypeFilter(string type)
    {
        TypeFilter = type;
        Refresh();
    }

    /// <summary>
    /// Loads a specific page.
    /// </summary>
    /// <param name="pageNumber">The page number to load.</param>
    [ReactiveCommand]
    public void LoadPage(int pageNumber)
    {
        CurrentPage = pageNumber;
        Refresh();
    }

    /// <summary>
    /// Toggles the visibility of the filter and grid body.
    /// </summary>
    [ReactiveCommand]
    public void ToggleContentVisibility()
    {
        IsContentVisible = !IsContentVisible;
    }

    /// <summary>
    /// Clears the current items and resets the type filter state.
    /// </summary>
    public virtual void Clear()
    {
        AllItems.Clear();
        DisplayableItems.Clear();
        CurrentPage = 1;
        TotalCount = 0;
        ResetTypeOptions();
    }

    /// <summary>
    /// Replaces all items in the backing collection and refreshes the paged results.
    /// </summary>
    /// <param name="items">The items to display.</param>
    protected void ReplaceAllItems(IEnumerable<TRow> items)
    {
        AllItems.Clear();
        AllItems.AddRange(items);
        RefreshTypeOptions(AllItems);
        CurrentPage = 1;
        Refresh();
    }

    /// <summary>
    /// Refreshes the filtered and paged view for the current item set.
    /// </summary>
    public virtual void Refresh()
    {
        List<TRow> filteredItems = [];
        foreach (TRow item in AllItems)
        {
            if (FilterItem(item))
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

        List<TRow> pagedItems = filteredItems
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        ApplyDisplayableItems(pagedItems);
    }

    /// <summary>
    /// Determines whether an item matches the current filter state.
    /// </summary>
    /// <param name="item">The item to evaluate.</param>
    /// <returns><see langword="true"/> when the item should remain visible; otherwise, <see langword="false"/>.</returns>
    protected virtual bool FilterItem(TRow item)
    {
        string path = GetItemPath(item);
        if (!string.IsNullOrEmpty(TextFilter) &&
            !path.Contains(TextFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string action = GetItemAction(item);
        if (!string.IsNullOrEmpty(ActionFilter) &&
            !ActionFilter.Equals(ActionType.All.ToString(), StringComparison.OrdinalIgnoreCase) &&
            !action.Contains(ActionFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string type = GetItemType(item);
        if (!string.IsNullOrWhiteSpace(TypeFilter) &&
            !TypeFilter.Equals(AllTypesOption, StringComparison.OrdinalIgnoreCase) &&
            !type.Equals(TypeFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Gets the path text used by the text filter.
    /// </summary>
    /// <param name="item">The row item.</param>
    /// <returns>The path value used for text matching.</returns>
    protected abstract string GetItemPath(TRow item);

    /// <summary>
    /// Gets the action text used by the action filter.
    /// </summary>
    /// <param name="item">The row item.</param>
    /// <returns>The action value used for filtering.</returns>
    protected abstract string GetItemAction(TRow item);

    /// <summary>
    /// Gets the type text used by the type filter.
    /// </summary>
    /// <param name="item">The row item.</param>
    /// <returns>The type value used for filtering.</returns>
    protected abstract string GetItemType(TRow item);

    /// <summary>
    /// Rebuilds the available type options from the provided item set.
    /// </summary>
    /// <param name="items">The current item set.</param>
    protected void RefreshTypeOptions(IEnumerable<TRow> items)
    {
        List<string> distinctTypes = items
            .Select(GetItemType)
            .Where(type => !string.IsNullOrWhiteSpace(type))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(type => type, StringComparer.OrdinalIgnoreCase)
            .ToList();

        TypeOptions.Clear();
        TypeOptions.Add(AllTypesOption);
        foreach (string type in distinctTypes)
        {
            TypeOptions.Add(type);
        }

        if (!TypeOptions.Contains(TypeFilter, StringComparer.OrdinalIgnoreCase))
        {
            TypeFilter = AllTypesOption;
        }
    }

    /// <summary>
    /// Resets the type filter state to the default "All" option.
    /// </summary>
    protected void ResetTypeOptions()
    {
        TypeOptions.Clear();
        TypeOptions.Add(AllTypesOption);
        TypeFilter = AllTypesOption;
    }

    /// <summary>
    /// Updates the visible page collection.
    /// </summary>
    /// <param name="pagedItems">The currently visible page of items.</param>
    protected virtual void ApplyDisplayableItems(IReadOnlyList<TRow> pagedItems)
    {
        DisplayableItems.Clear();
        DisplayableItems.AddRange(pagedItems);
    }
}
