using System.Collections.Generic;
using Avalonia.Controls;

namespace B4U.Services.Base;

/// <summary>
/// Builds a context-aware actions menu for views that display changelist rows.
/// </summary>
public interface IChangelistContextMenuService
{
    /// <summary>
    /// Build a context menu flyout for the given context view-model and selected changelist items.
    /// The returned flyout is ready to show via ShowAt.
    /// </summary>
    /// <param name="contextDataContext">The DataContext of the invoking view/control.</param>
    /// <param name="selectedItems">The currently selected items (for example, history rows or pending changelist rows).</param>
    /// <returns>A MenuFlyout populated with context actions.</returns>
    MenuFlyout BuildFor(object? contextDataContext, IReadOnlyList<object> selectedItems);
}
