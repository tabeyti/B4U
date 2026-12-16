using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;

namespace B4U.UI.Controls;

/// <summary>
/// Arranges customizeable toolbar items along the toolbar orientation.
/// </summary>
public sealed class CustomizeableToolBarPanel : StackPanel
{
    static CustomizeableToolBarPanel()
    {
        OrientationProperty.OverrideDefaultValue<CustomizeableToolBarPanel>(Orientation.Horizontal);
    }

    /// <inheritdoc/>
    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);

        if (TemplatedParent is CustomizeableToolBar toolbar)
        {
            this[!OrientationProperty] = toolbar[!CustomizeableToolBar.OrientationProperty];
        }
    }
}
