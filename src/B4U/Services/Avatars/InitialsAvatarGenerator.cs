using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Skia;
using SkiaSharp;

namespace B4U.Services.Avatars;

/// <summary>
/// Generates fallback avatar images with user initials when no provider returns an avatar.
/// </summary>
public static class InitialsAvatarGenerator
{
    private static readonly string[] BackgroundColors =
    [
        "#4472C4", // Blue
        "#ED7D31", // Orange
        "#A5A5A5", // Gray
        "#FFC000", // Yellow
        "#5B9BD5", // Light Blue
        "#70AD47", // Green
        "#9E480E", // Brown
        "#7030A0", // Purple
        "#00B0F0", // Cyan
        "#C00000", // Red
    ];

    /// <summary>
    /// Generates an avatar bitmap with the user's initials.
    /// </summary>
    /// <param name="username">The username to extract initials from.</param>
    /// <param name="fullName">Optional full name for better initials (e.g., "John Doe").</param>
    /// <param name="size">The size of the avatar in pixels.</param>
    /// <returns>A bitmap with the user's initials on a colored background.</returns>
    public static Bitmap Generate(string? username, string? fullName, int size = 64)
    {
        string initials = ExtractInitials(username, fullName);
        string backgroundColor = GetConsistentColor(username ?? fullName ?? "?");

        return RenderInitialsAvatar(initials, backgroundColor, size);
    }

    private static string ExtractInitials(string? username, string? fullName)
    {
        // Try full name first (e.g., "John Doe" -> "JD")
        if (!string.IsNullOrWhiteSpace(fullName))
        {
            string[] parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
            }

            if (parts.Length == 1 && parts[0].Length > 0)
            {
                return char.ToUpperInvariant(parts[0][0]).ToString();
            }
        }

        // Fall back to username
        if (!string.IsNullOrWhiteSpace(username))
        {
            // Check if username has dots or underscores (e.g., "john.doe" or "john_doe")
            string[] parts = username.Split(['.', '_', '-'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
            }

            // Just use first character
            return char.ToUpperInvariant(username[0]).ToString();
        }

        return "?";
    }

    private static string GetConsistentColor(string identifier)
    {
        // Use hash to get consistent color for same user
        int hash = Math.Abs(identifier.GetHashCode(StringComparison.OrdinalIgnoreCase));
        return BackgroundColors[hash % BackgroundColors.Length];
    }

    private static Bitmap RenderInitialsAvatar(string initials, string backgroundColor, int size)
    {
        using var surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
        SKCanvas canvas = surface.Canvas;

        // Parse background color
        SKColor bgColor = SKColor.Parse(backgroundColor);

        // Draw circular background
        using var bgPaint = new SKPaint
        {
            Color = bgColor,
            IsAntialias = true,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawCircle(size / 2f, size / 2f, size / 2f, bgPaint);

        // Draw initials
        using var textPaint = new SKPaint
        {
            Color = SKColors.White,
            IsAntialias = true
        };
        using var textTypeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold);
        using var textFont = new SKFont(textTypeface, size * 0.4f);

        // Center text vertically
        SKRect textBounds = new();
        textFont.MeasureText(initials, out textBounds, textPaint);
        float y = (size / 2f) - textBounds.MidY;

        canvas.DrawText(initials, size / 2f, y, SKTextAlign.Center, textFont, textPaint);

        // Convert to Avalonia Bitmap
        using SKImage image = surface.Snapshot();
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);

        using var stream = new System.IO.MemoryStream(data.ToArray());
        return new Bitmap(stream);
    }
}
