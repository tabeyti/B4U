using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.LogicalTree;

namespace B4U.UI.Controls;

/// <summary>
/// Visual separator that follows the orientation of its parent toolbar.
/// </summary>
[PseudoClasses(VerticalPseudoClass)]
public class ToolBarSeparator : TemplatedControl
{
    public const string VerticalPseudoClass = ":vertical";

    public static readonly StyledProperty<Orientation> OrientationProperty =
        ToolBar.OrientationProperty.AddOwner<ToolBarSeparator>();

    public Orientation Orientation
    {
        get => GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    static ToolBarSeparator()
    {
        OrientationProperty.OverrideDefaultValue<ToolBarSeparator>(Orientation.Horizontal);
        OrientationProperty.Changed.AddClassHandler<ToolBarSeparator, Orientation>((separator, args) =>
        {
            separator.PseudoClasses.Set(VerticalPseudoClass, args.NewValue.Value == Orientation.Vertical);
        });
    }

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);

        ToolBar? ancestor = this.GetLogicalAncestors().OfType<ToolBar>().FirstOrDefault();
        if (ancestor is null)
        {
            return;
        }

        this[!OrientationProperty] = ancestor[!ToolBar.OrientationProperty];
    }
}
