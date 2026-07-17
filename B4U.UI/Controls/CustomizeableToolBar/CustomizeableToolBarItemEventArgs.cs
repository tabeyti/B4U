using System;

namespace B4U.UI.Controls;

/// <summary>
/// Provides data for a toolbar item visibility change.
/// </summary>
public sealed class CustomizeableToolBarItemVisibilityChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CustomizeableToolBarItemVisibilityChangedEventArgs"/> class.
    /// </summary>
    public CustomizeableToolBarItemVisibilityChangedEventArgs(object item, bool isVisible)
    {
        Item = item;
        IsVisible = isVisible;
    }

    /// <summary>
    /// Gets the item whose visibility changed.
    /// </summary>
    public object Item { get; }

    /// <summary>
    /// Gets the new toolbar visibility.
    /// </summary>
    public bool IsVisible { get; }
}

/// <summary>
/// Provides data for a toolbar item reorder.
/// </summary>
public sealed class CustomizeableToolBarItemReorderedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CustomizeableToolBarItemReorderedEventArgs"/> class.
    /// </summary>
    public CustomizeableToolBarItemReorderedEventArgs(object item, int oldIndex, int newIndex)
    {
        Item = item;
        OldIndex = oldIndex;
        NewIndex = newIndex;
    }

    /// <summary>
    /// Gets the reordered item.
    /// </summary>
    public object Item { get; }

    /// <summary>
    /// Gets the item's previous index.
    /// </summary>
    public int OldIndex { get; }

    /// <summary>
    /// Gets the item's new index.
    /// </summary>
    public int NewIndex { get; }
}
