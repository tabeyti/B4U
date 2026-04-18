using Avalonia.Controls;
using Avalonia;
using System.Text.Json;

namespace B4U.Configuration;

internal sealed class LayoutSettings
{
    public LayoutSettings(string settingsPath)
    {
        SettingsPath = settingsPath;
    }

    public string SettingsPath { get; }

    public WindowLayoutSettings WindowLayout { get; set; } = new();

    public string? DockLayoutJson { get; set; }

    public void Save()
    {
        if (WindowLayout.State == WindowState.Minimized)
        {
            WindowLayout.State = WindowState.Normal;
        }

        File.WriteAllText(
            SettingsPath,
            JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}

internal sealed class WindowLayoutSettings
{
    public double Width { get; set; } = 1440;

    public double Height { get; set; } = 920;

    public WindowState State { get; set; } = WindowState.Normal;

    public WindowPositionSettings? Position { get; set; }
}

internal sealed class WindowPositionSettings
{
    public int X { get; set; }

    public int Y { get; set; }

    public PixelPoint ToPixelPoint()
    {
        return new PixelPoint(X, Y);
    }
}
