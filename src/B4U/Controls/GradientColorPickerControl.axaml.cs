using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace B4U.Controls;

/// <summary>
/// Compact start/end color picker with a gradient preview between the swatches.
/// </summary>
public partial class GradientColorPickerControl : UserControl
{
    public static readonly StyledProperty<HsvColor> StartColorProperty =
        AvaloniaProperty.Register<GradientColorPickerControl, HsvColor>(
            nameof(StartColor),
            Color.Parse("#2D8C78").ToHsv());

    public static readonly StyledProperty<HsvColor> EndColorProperty =
        AvaloniaProperty.Register<GradientColorPickerControl, HsvColor>(
            nameof(EndColor),
            Color.Parse("#4DBA63").ToHsv());

    public static readonly StyledProperty<double> SwatchHeightProperty =
        AvaloniaProperty.Register<GradientColorPickerControl, double>(nameof(SwatchHeight), 28);

    public static readonly StyledProperty<double> PreviewWidthProperty =
        AvaloniaProperty.Register<GradientColorPickerControl, double>(nameof(PreviewWidth), 54);

    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<GradientColorPickerControl, double>(nameof(Spacing), 6);

    public static readonly StyledProperty<string> StartToolTipProperty =
        AvaloniaProperty.Register<GradientColorPickerControl, string>(
            nameof(StartToolTip),
            "Gradient start color");

    public static readonly StyledProperty<string> EndToolTipProperty =
        AvaloniaProperty.Register<GradientColorPickerControl, string>(
            nameof(EndToolTip),
            "Gradient end color");

    public static readonly DirectProperty<GradientColorPickerControl, Color> StartRgbColorProperty =
        AvaloniaProperty.RegisterDirect<GradientColorPickerControl, Color>(
            nameof(StartRgbColor),
            control => control.StartRgbColor);

    public static readonly DirectProperty<GradientColorPickerControl, Color> EndRgbColorProperty =
        AvaloniaProperty.RegisterDirect<GradientColorPickerControl, Color>(
            nameof(EndRgbColor),
            control => control.EndRgbColor);

    public HsvColor StartColor
    {
        get => GetValue(StartColorProperty);
        set => SetValue(StartColorProperty, value);
    }

    public HsvColor EndColor
    {
        get => GetValue(EndColorProperty);
        set => SetValue(EndColorProperty, value);
    }

    public double SwatchHeight
    {
        get => GetValue(SwatchHeightProperty);
        set => SetValue(SwatchHeightProperty, value);
    }

    public double PreviewWidth
    {
        get => GetValue(PreviewWidthProperty);
        set => SetValue(PreviewWidthProperty, value);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public string StartToolTip
    {
        get => GetValue(StartToolTipProperty);
        set => SetValue(StartToolTipProperty, value);
    }

    public string EndToolTip
    {
        get => GetValue(EndToolTipProperty);
        set => SetValue(EndToolTipProperty, value);
    }

    public Color StartRgbColor => StartColor.ToRgb();

    public Color EndRgbColor => EndColor.ToRgb();

    public GradientColorPickerControl()
    {
        InitializeComponent();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == StartColorProperty)
        {
            RaisePropertyChanged(StartRgbColorProperty, default, StartRgbColor);
        }
        else if (change.Property == EndColorProperty)
        {
            RaisePropertyChanged(EndRgbColorProperty, default, EndRgbColor);
        }
    }
}
