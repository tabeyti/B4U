using Avalonia.Media;
using System;

namespace B4U.Extensions;


public static class ColorExtensions
{
    /// <summary>
    /// Creates a new Color object by adjusting the brightness of the original.
    /// </summary>
    /// <param name="color">The original color.</param>
    /// <param name="brightnessFactor">The factor to brighten or darken the color.
    /// A value greater than 1 increases brightness, less than 1 decreases it.</param>
    /// <returns>The adjusted color.</returns>
    public static Color AlterBrightness(this Color color, double brightnessFactor)
    {
        // Convert to HSL
        var hsl = RgbToHsl(color);
        double hue = hsl.H;
        double saturation = hsl.S;
        double lightness = hsl.L;

        // Adjust the lightness value
        lightness = lightness * brightnessFactor;
        lightness = Math.Min(1.0, Math.Max(0.0, lightness)); // Clamp between 0 and 1

        // Convert back to RGB
        return HslToRgb(hue, saturation, lightness, color.A);
    }

    /// <summary>
    /// Converts RGB to HSL.
    /// </summary>
    private static (double H, double S, double L) RgbToHsl(Color color)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        double lightness = (max + min) / 2.0;
        double saturation = 0;
        double hue = 0;

        if (delta != 0)
        {
            saturation = lightness > 0.5 ? delta / (2.0 - max - min) : delta / (max + min);

            if (max == r)
                hue = ((g - b) / delta + (g < b ? 6 : 0)) * 60;
            else if (max == g)
                hue = ((b - r) / delta + 2) * 60;
            else if (max == b)
                hue = ((r - g) / delta + 4) * 60;
        }

        return (hue, saturation, lightness);
    }

    /// <summary>
    /// Converts HSL to a Color object.
    /// </summary>
    private static Color HslToRgb(double hue, double saturation, double lightness, byte alpha = 255)
    {
        if (saturation == 0)
        {
            int gray = (int)(lightness * 255);
            return Color.FromArgb(alpha, (byte)gray, (byte)gray, (byte)gray);
        }

        double h_prime = hue / 60.0f;
        double c = (1 - Math.Abs(2 * lightness - 1)) * saturation;
        double x = c * (1 - Math.Abs(h_prime % 2 - 1));
        double m = lightness - c / 2;

        double r, g, b;
        if (h_prime >= 0 && h_prime < 1) { r = c; g = x; b = 0; }
        else if (h_prime >= 1 && h_prime < 2) { r = x; g = c; b = 0; }
        else if (h_prime >= 2 && h_prime < 3) { r = 0; g = c; b = x; }
        else if (h_prime >= 3 && h_prime < 4) { r = 0; g = x; b = c; }
        else if (h_prime >= 4 && h_prime < 5) { r = x; g = 0; b = c; }
        else { r = c; g = 0; b = x; }

        int red = (int)((r + m) * 255);
        int green = (int)((g + m) * 255);
        int blue = (int)((b + m) * 255);

        return Color.FromArgb(alpha, (byte)red, (byte)green, (byte)blue);
    }
}