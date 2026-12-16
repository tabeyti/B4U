using Avalonia;
using Avalonia.Controls;
using Optris.Icons.Avalonia;

namespace B4U.UI.Controls;

/// <summary>
/// Button that renders an Optris icon as its content while retaining normal button styling behavior.
/// </summary>
public class IconButton : Button
{
    private const double DefaultIconSize = 16d;

    public static readonly StyledProperty<string?> IconProperty =
        AvaloniaProperty.Register<IconButton, string?>(nameof(Icon));

    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<IconButton, double>(nameof(IconSize), DefaultIconSize);

    private readonly Icon _iconElement;

    public IconButton()
    {
        Classes.Add("Small");

        _iconElement = new Icon();
        _iconElement[!Optris.Icons.Avalonia.Icon.ValueProperty] = this[!IconProperty];
        _iconElement[!Optris.Icons.Avalonia.Icon.FontSizeProperty] = this[!IconSizeProperty];
        _iconElement[!Optris.Icons.Avalonia.Icon.ForegroundProperty] = this[!ForegroundProperty];
        Content = _iconElement;
    }

    public string? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public double IconSize
    {
        get => GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }
}
