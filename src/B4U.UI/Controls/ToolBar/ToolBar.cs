using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;

namespace B4U.UI.Controls;

/// <summary>
/// Toolbar with an overflow flyout for items that do not fit in the available space.
/// </summary>
[PseudoClasses(OverflowPseudoClass)]
[TemplatePart(OverflowPanelPartName, typeof(Panel))]
public class ToolBar : HeaderedItemsControl
{
    public const string OverflowPanelPartName = "PART_OverflowPanel";
    public const string OverflowPseudoClass = ":overflow";

    private static readonly ITemplate<Panel?> DefaultItemsPanel =
        new FuncTemplate<Panel?>(() => new ToolBarPanel { Orientation = Orientation.Horizontal });

    private bool _hasOverflowItems;

    internal Panel? OverflowPanel { get; private set; }

    public static readonly StyledProperty<Orientation> OrientationProperty =
        StackPanel.OrientationProperty.AddOwner<ToolBar>();

    public Orientation Orientation
    {
        get => GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    public static readonly StyledProperty<PlacementMode> PopupPlacementProperty =
        Popup.PlacementProperty.AddOwner<ToolBar>();

    public PlacementMode PopupPlacement
    {
        get => GetValue(PopupPlacementProperty);
        set => SetValue(PopupPlacementProperty, value);
    }

    public static readonly AttachedProperty<OverflowMode> OverflowModeProperty =
        AvaloniaProperty.RegisterAttached<ToolBar, Control, OverflowMode>("OverflowMode");

    internal static readonly AttachedProperty<bool> IsOverflowItemProperty =
        AvaloniaProperty.RegisterAttached<ToolBar, Control, bool>("IsOverflowItem");

    internal bool HasOverflowItems
    {
        get => _hasOverflowItems;
        set
        {
            _hasOverflowItems = value;
            PseudoClasses.Set(OverflowPseudoClass, value);
        }
    }

    static ToolBar()
    {
        IsTabStopProperty.OverrideDefaultValue<ToolBar>(false);
        ItemsPanelProperty.OverrideDefaultValue<ToolBar>(DefaultItemsPanel);
        OrientationProperty.OverrideDefaultValue<ToolBar>(Orientation.Horizontal);
        IsOverflowItemProperty.Changed.AddClassHandler<Control, bool>((control, args) =>
        {
            PseudoClassesExtensions.Set(control.Classes, OverflowPseudoClass, args.NewValue.Value);
        });
    }

    public static void SetOverflowMode(Control control, OverflowMode value) =>
        control.SetValue(OverflowModeProperty, value);

    public static OverflowMode GetOverflowMode(Control control) =>
        control.GetValue(OverflowModeProperty);

    internal static void SetIsOverflowItem(Control control, bool value) =>
        control.SetValue(IsOverflowItemProperty, value);

    internal static bool GetIsOverflowItem(Control control) =>
        control.GetValue(IsOverflowItemProperty);

    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey)
    {
        return NeedsContainer<Control>(item, out recycleKey);
    }

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey)
    {
        if (item is Control control)
        {
            return control;
        }

        if (ItemTemplate is not null && ItemTemplate.Match(item))
        {
            return ItemTemplate.Build(item) ?? new ContentPresenter();
        }

        return new ContentPresenter();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        OverflowPanel = e.NameScope.Find<Panel>(OverflowPanelPartName);
    }
}
