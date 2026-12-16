using System.Collections.Generic;
using Avalonia.Controls;

namespace B4U.Services.Base;

/// <summary>
/// Builds stream context menus for stream list rows and stream graph nodes.
/// </summary>
public interface IStreamContextMenuService
{
    /// <summary>
    /// Creates a context menu for the supplied stream tool context and selected items.
    /// </summary>
    MenuFlyout BuildFor(object? contextDataContext, IReadOnlyList<object> selectedItems);
}
