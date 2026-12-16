namespace B4U.Configuration;

/// <summary>
/// User-configurable settings for Dock.Avalonia shell behavior.
/// </summary>
public sealed class DockingSettings
{
    /// <summary>
    /// Gets or sets a value indicating whether top-level dockable tools can float into separate windows.
    /// </summary>
    public bool AllowFloatingWindows { get; set; } = true;

    /// <summary>
    /// Creates a copy of the current settings.
    /// </summary>
    public DockingSettings Clone()
    {
        return new DockingSettings
        {
            AllowFloatingWindows = AllowFloatingWindows
        };
    }
}
