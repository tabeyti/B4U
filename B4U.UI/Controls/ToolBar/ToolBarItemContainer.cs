using Avalonia.Controls;
using Avalonia.Layout;

namespace B4U.UI.Controls;

/// <summary>
/// Groups related toolbar controls so the group can be styled as a single item.
/// </summary>
public sealed class ToolBarItemContainer : StackPanel
{
    static ToolBarItemContainer()
    {
        OrientationProperty.OverrideDefaultValue<ToolBarItemContainer>(Orientation.Horizontal);
    }
}
