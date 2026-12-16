using Avalonia.Controls;
using System.Collections.Generic;
using System.Windows.Input;
namespace B4U.ViewModels;

/// <summary>
/// Describes the common state and commands required by the reusable flat file-grid control.
/// </summary>
public interface IFlatFileGridViewModel
{
    /// <summary>
    /// Gets the header text shown above the grid.
    /// </summary>
    string HeaderText { get; }

    /// <summary>Fallback for lists without a tool-specific hint.</summary>
    const string DefaultEmptyMessage = "No files to display. Check the selection and filters.";

    /// <summary>Guidance shown when the current file list has no visible rows.</summary>
    string EmptyMessage => DefaultEmptyMessage;

    /// <summary>
    /// Gets the loading message shown in the grid container.
    /// </summary>
    string LoadingMessage { get; }

    /// <summary>
    /// Gets the text box watermark for path filtering.
    /// </summary>
    string TextFilterWatermark { get; }

    /// <summary>
    /// Gets the radio-button group name used by the action filter bar.
    /// </summary>
    string ActionFilterGroupName { get; }

    /// <summary>
    /// Gets a value indicating whether the type filter should be shown.
    /// </summary>
    bool ShowTypeFilter { get; }

    /// <summary>
    /// Gets a value indicating whether the action filter bar should be shown.
    /// </summary>
    bool ShowActionFilter { get; }

    /// <summary>
    /// Gets a value indicating whether the filename-only toggle should be shown.
    /// </summary>
    bool ShowNameOnlyToggle { get; }

    /// <summary>
    /// Gets a value indicating whether the read-file filter should be shown.
    /// </summary>
    bool ShowReadFilter => false;

    /// <summary>
    /// Gets a value indicating whether bulk selection actions should be shown.
    /// </summary>
    bool ShowSelectionActions => false;

    /// <summary>
    /// Gets a value indicating whether the selected item count should be shown in the footer.
    /// </summary>
    bool ShowSelectedCount => false;

    /// <summary>
    /// Gets a value indicating whether result totals should be shown under the filters.
    /// </summary>
    bool ShowResultTotals { get; }

    /// <summary>
    /// Gets a value indicating whether the filter and grid body can be collapsed.
    /// </summary>
    bool CanCollapseContent => false;

    /// <summary>
    /// Gets or sets a value indicating whether the filter and grid body is visible.
    /// </summary>
    bool IsContentVisible
    {
        get => true;
        set { }
    }

    /// <summary>
    /// Gets a value indicating whether users can sort columns.
    /// </summary>
    bool CanUserSortColumns { get; }

    /// <summary>
    /// Gets a value indicating whether smooth scrolling should be attached.
    /// </summary>
    bool EnableSmoothScroll { get; }

    /// <summary>
    /// Gets a value indicating whether file context-menu behavior should be attached.
    /// </summary>
    bool EnableFileContextMenu { get; }

    /// <summary>
    /// Gets a value indicating whether diff-on-double-tap behavior should be attached.
    /// </summary>
    bool EnableDiffOnDoubleTap { get; }

    /// <summary>
    /// Gets a value indicating whether drag behavior should be attached.
    /// </summary>
    bool EnableDragDrop { get; }

    /// <summary>
    /// Gets a value indicating whether drop-target behavior should be attached.
    /// </summary>
    bool EnableDropTarget { get; }

    /// <summary>
    /// Gets the drag/drop control identifier when drag behavior is enabled.
    /// </summary>
    string DragDropControlId { get; }

    /// <summary>
    /// Gets the accepted type list for the drop target behavior.
    /// </summary>
    string DropTargetAcceptedTypes { get; }

    /// <summary>
    /// Gets the paging widget page-size options.
    /// </summary>
    string PageSizeOptions { get; }

    /// <summary>
    /// Gets the loading state for the shared container.
    /// </summary>
    bool IsLoading { get; }

    /// <summary>
    /// Gets the bound TreeDataGrid source.
    /// </summary>
    ITreeDataGridSource? GridSource { get; }

    /// <summary>
    /// Gets or sets the text filter.
    /// </summary>
    string TextFilter { get; set; }

    /// <summary>
    /// Gets the available type options.
    /// </summary>
    IReadOnlyList<string> AvailableTypeOptions { get; }

    /// <summary>
    /// Gets or sets the current type filter.
    /// </summary>
    string TypeFilter { get; set; }

    /// <summary>
    /// Gets or sets the current file action filter.
    /// </summary>
    string ActionFilter { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether path cells should show only the filename.
    /// </summary>
    bool ShowFileNameOnly { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether read rows should be hidden.
    /// </summary>
    bool HideReadFiles
    {
        get => false;
        set { }
    }

    /// <summary>
    /// Gets or sets the current page.
    /// </summary>
    int CurrentPage { get; set; }

    /// <summary>
    /// Gets or sets the page size.
    /// </summary>
    int PageSize { get; set; }

    /// <summary>
    /// Gets the total item count after filtering.
    /// </summary>
    int TotalCount { get; }

    /// <summary>
    /// Gets the current selected item count.
    /// </summary>
    int SelectedCount => 0;

    /// <summary>
    /// Gets the current result totals label.
    /// </summary>
    string ResultTotals { get; }

    /// <summary>
    /// Gets the command used by the pagination control.
    /// </summary>
    ICommand LoadPageCommand { get; }

    /// <summary>
    /// Gets the command used by the action filter bar.
    /// </summary>
    ICommand ActionFilterCommand { get; }

    /// <summary>
    /// Gets the command used by the file type filter list.
    /// </summary>
    ICommand TypeFilterCommand { get; }

    /// <summary>
    /// Gets an optional command that selects every item matching the active filters.
    /// </summary>
    ICommand? SelectAllFilteredItemsCommand => null;

    /// <summary>
    /// Gets an optional command that clears the current selection.
    /// </summary>
    ICommand? ClearSelectionCommand => null;

    /// <summary>
    /// Gets an optional command executed when Delete is pressed inside the grid.
    /// </summary>
    ICommand? DeleteSelectedItemsCommand => null;

    /// <summary>
    /// Gets the command used to collapse or expand the filter and grid body.
    /// </summary>
    ICommand? ToggleContentVisibilityCommand => null;

    /// <summary>
    /// Gets an optional command executed when a grid row is double-clicked.
    /// </summary>
    ICommand? RowDoubleTapCommand { get; }

    /// <summary>
    /// Gets an optional command executed when a grid row is clicked while Alt is pressed.
    /// </summary>
    ICommand? RowAltClickCommand => null;
}

/// <summary>
/// Optional row-state contract used by <see cref="B4U.Controls.FlatFileGridControl"/>.
/// </summary>
public interface IFlatFileGridReadState
{
    /// <summary>
    /// Gets a value indicating whether the row should be styled as read.
    /// </summary>
    bool IsRead { get; }
}

/// <summary>
/// Optional contract for flat file grids that maintain selection outside the visible grid page.
/// </summary>
public interface IFlatFileGridDragSelectionProvider
{
    /// <summary>
    /// Gets the items that should be included in a drag operation started from the supplied row item.
    /// </summary>
    /// <param name="draggedItem">The row item where the drag started.</param>
    /// <returns>The items to include in the drag payload.</returns>
    IReadOnlyList<object> GetDragItems(object? draggedItem);
}
