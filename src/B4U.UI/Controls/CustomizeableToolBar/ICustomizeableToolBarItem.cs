namespace B4U.UI.Controls;

/// <summary>
/// Exposes the customization state required by <see cref="CustomizeableToolBar"/>.
/// </summary>
public interface ICustomizeableToolBarItem
{
    /// <summary>
    /// Gets the stable key used by consumers when persisting toolbar customization.
    /// </summary>
    string CustomizationKey { get; }

    /// <summary>
    /// Gets or sets whether the item is shown when the toolbar is not being edited.
    /// </summary>
    bool IsToolbarVisible { get; set; }

    /// <summary>
    /// Gets whether the user may hide this item.
    /// </summary>
    bool CanHide { get; }

    /// <summary>
    /// Gets whether the user may move this item.
    /// </summary>
    bool CanReorder { get; }
}
