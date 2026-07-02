using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media.Imaging;
using Avalonia.Media;
using Avalonia.Threading;
using B4U.Common;
using B4U.Models;
using System.IO;
using Avalonia.Svg.Skia;
using Icon = Optris.Icons.Avalonia.Icon;

namespace B4U.Services.ContextMenus;

internal static class ContextMenuVisualFactory
{
    public static MenuItem CreateMenuItem(
        string header,
        object? icon,
        bool isEnabled,
        string? foregroundResourceKey = null)
    {
        MenuItem item = new()
        {
            Header = header,
            Icon = icon,
            IsEnabled = isEnabled
        };

        ApplyForegroundResource(item, foregroundResourceKey);
        return item;
    }

    public static Control ToMenuIcon(string key, string? foregroundResourceKey = null)
    {
        try
        {
            string resolvedKey = ResolveIconKey(key);
            Icon icon = new() { FontSize = ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeH5, 16) };
            icon.Value = resolvedKey;
            ApplyForegroundResource(icon, foregroundResourceKey);
            return icon;
        }
        catch
        {
            TextBlock fallback = new();
            ApplyForegroundResource(fallback, foregroundResourceKey);
            return fallback;
        }
    }

    public static Control? CreateExternalToolIcon(ExternalToolDefinition tool)
    {
        if (!string.IsNullOrEmpty(tool.IconPath) && File.Exists(tool.IconPath))
        {
            try
            {
                string ext = Path.GetExtension(tool.IconPath).ToLowerInvariant();
                if (ext == ".svg")
                {
                    SvgSource svgSource = SvgSource.Load(tool.IconPath, baseUri: null);
                    return new Image
                    {
                        Source = new SvgImage { Source = svgSource },
                        Width = 16,
                        Height = 16
                    };
                }

                return new Image
                {
                    Source = new Bitmap(tool.IconPath),
                    Width = 16,
                    Height = 16
                };
            }
            catch
            {
                // Fall through to icon-key rendering.
            }
        }

        return !string.IsNullOrEmpty(tool.IconKey)
            ? ToMenuIcon(tool.IconKey)
            : null;
    }

    private static string ResolveIconKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return key;
        }

        if (Avalonia.Application.Current?.TryGetResource(
                key,
                Dispatcher.UIThread.CheckAccess()
                    ? Avalonia.Application.Current.ActualThemeVariant
                    : Avalonia.Application.Current.RequestedThemeVariant,
                out object? resource) == true
            && resource is string resolvedIconKey
            && !string.IsNullOrWhiteSpace(resolvedIconKey))
        {
            return resolvedIconKey;
        }

        return key;
    }

    public static void ApplyForegroundResource(Control control, string? foregroundResourceKey)
    {
        if (string.IsNullOrWhiteSpace(foregroundResourceKey))
        {
            return;
        }

        IBrush brush = ThemeResourceResolver.ResolveBrushWithOpacity(
            foregroundResourceKey,
            1,
            Brushes.Transparent);

        control.SetValue(TextElement.ForegroundProperty, brush);
    }
}
