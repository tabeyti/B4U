using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace B4U.Controls;

/// <summary>
/// Compact color picker button that opens an Avalonia ColorView in a flyout.
/// </summary>
public partial class ColorPickerButtonControl : UserControl
{
    public static readonly StyledProperty<HsvColor> HsvColorProperty =
        AvaloniaProperty.Register<ColorPickerButtonControl, HsvColor>(
            nameof(HsvColor),
            Colors.Transparent.ToHsv());

    public static readonly StyledProperty<double> SwatchSizeProperty =
        AvaloniaProperty.Register<ColorPickerButtonControl, double>(nameof(SwatchSize), 28);

    public static readonly StyledProperty<string> ToolTipTextProperty =
        AvaloniaProperty.Register<ColorPickerButtonControl, string>(nameof(ToolTipText), "Pick color");

    public static readonly StyledProperty<PlacementMode> FlyoutPlacementProperty =
        AvaloniaProperty.Register<ColorPickerButtonControl, PlacementMode>(
            nameof(FlyoutPlacement),
            PlacementMode.BottomEdgeAlignedLeft);

    public static readonly StyledProperty<bool> IsAlphaEnabledProperty =
        AvaloniaProperty.Register<ColorPickerButtonControl, bool>(nameof(IsAlphaEnabled), true);

    public static readonly StyledProperty<bool> IsAlphaVisibleProperty =
        AvaloniaProperty.Register<ColorPickerButtonControl, bool>(nameof(IsAlphaVisible), true);

    public static readonly StyledProperty<bool> IsColorModelVisibleProperty =
        AvaloniaProperty.Register<ColorPickerButtonControl, bool>(nameof(IsColorModelVisible));

    public static readonly DirectProperty<ColorPickerButtonControl, Color> RgbColorProperty =
        AvaloniaProperty.RegisterDirect<ColorPickerButtonControl, Color>(
            nameof(RgbColor),
            control => control.RgbColor);

    public HsvColor HsvColor
    {
        get => GetValue(HsvColorProperty);
        set => SetValue(HsvColorProperty, value);
    }

    public double SwatchSize
    {
        get => GetValue(SwatchSizeProperty);
        set => SetValue(SwatchSizeProperty, value);
    }

    public string ToolTipText
    {
        get => GetValue(ToolTipTextProperty);
        set => SetValue(ToolTipTextProperty, value);
    }

    public PlacementMode FlyoutPlacement
    {
        get => GetValue(FlyoutPlacementProperty);
        set => SetValue(FlyoutPlacementProperty, value);
    }

    public bool IsAlphaEnabled
    {
        get => GetValue(IsAlphaEnabledProperty);
        set => SetValue(IsAlphaEnabledProperty, value);
    }

    public bool IsAlphaVisible
    {
        get => GetValue(IsAlphaVisibleProperty);
        set => SetValue(IsAlphaVisibleProperty, value);
    }

    public bool IsColorModelVisible
    {
        get => GetValue(IsColorModelVisibleProperty);
        set => SetValue(IsColorModelVisibleProperty, value);
    }

    public Color RgbColor => HsvColor.ToRgb();

    public ColorPickerButtonControl()
    {
        InitializeComponent();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == HsvColorProperty)
        {
            RaisePropertyChanged(RgbColorProperty, default, RgbColor);
        }
    }
}
