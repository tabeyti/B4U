using Avalonia.Controls;

namespace B4U.Configuration;

internal sealed class LayoutSettings
{
    public LayoutSettings(string settingsPath)
    {
        SettingsPath = settingsPath;
    }

    public string SettingsPath { get; }

    public WindowLayoutSettings WindowLayout { get; set; } = new();
}

internal sealed class WindowLayoutSettings
{
    public double Width { get; set; } = 1440;

    public double Height { get; set; } = 920;

    public WindowState State { get; set; } = WindowState.Normal;
}
