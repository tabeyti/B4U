using Avalonia;
using Avalonia.Controls;

namespace B4U.UI.Controls;

/// <summary>
/// Gives an expanded toolbar entry the same border and padding geometry as a compact toolbar item.
/// </summary>
public sealed class CustomizeableToolBarExpansionItemContainer : ContentControl
{
    static CustomizeableToolBarExpansionItemContainer()
    {
        IsPointerOverProperty.Changed.AddClassHandler<CustomizeableToolBarExpansionItemContainer, bool>(
            static (container, args) =>
                container.Owner?.SetItemPointerOver(container, args.NewValue.Value));
    }

    internal CustomizeableToolBarExpansionItemsControl? Owner { get; set; }
}
