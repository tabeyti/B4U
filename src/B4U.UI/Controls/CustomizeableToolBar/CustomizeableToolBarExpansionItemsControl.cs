using Avalonia.Controls;

namespace B4U.UI.Controls;

/// <summary>
/// Presents the visible toolbar entries in the shared expanded detail surface.
/// </summary>
public sealed class CustomizeableToolBarExpansionItemsControl : ItemsControl
{
    /// <inheritdoc/>
    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey)
    {
        return NeedsContainer<CustomizeableToolBarExpansionItemContainer>(item, out recycleKey);
    }

    /// <inheritdoc/>
    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey)
    {
        return new CustomizeableToolBarExpansionItemContainer();
    }

    /// <inheritdoc/>
    protected override void PrepareContainerForItemOverride(Control element, object? item, int index)
    {
        base.PrepareContainerForItemOverride(element, item, index);
        element.IsVisible = item is not ICustomizeableToolBarItem toolbarItem || toolbarItem.IsToolbarVisible;
    }
}
