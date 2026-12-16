// Taken and modified from SukiUI: https://github.com/kikipoulet/SukiUI/blob/d0327ddeaa54adb3ad63241161abde903e025431/SukiUI/Controls/ContentExpandControl.axaml.cs
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace B4U.Controls;

public class ContentExpandControl : ContentControl
{
    public static readonly StyledProperty<double> MultiplierProperty =
        AvaloniaProperty.Register<ContentExpandControl, double>(nameof(Multiplier));

    public double Multiplier
    {
        get => GetValue(MultiplierProperty);
        set => SetValue(MultiplierProperty, value);
    }
    
    public static readonly StyledProperty<Orientation> OrientationProperty =
        AvaloniaProperty.Register<ContentExpandControl, Orientation>(nameof(Orientation));
    
    public Orientation Orientation
    {
        get => GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }
    
    static ContentExpandControl()
    {
        AffectsArrange<ContentExpandControl>(MultiplierProperty, OrientationProperty);

        AffectsMeasure<ContentExpandControl>(MultiplierProperty, OrientationProperty);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var result = base.MeasureOverride(availableSize);

        var w = result.Width;
        var h = result.Height;

        switch (Orientation)
        {
            case Orientation.Horizontal:
                w *= Multiplier;
                break;

            case Orientation.Vertical:
                h *= Multiplier;
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }

        return new Size(w, h);
    }
}