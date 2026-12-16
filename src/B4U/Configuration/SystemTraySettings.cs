namespace B4U.Configuration;

/// <summary>
/// User settings for desktop system tray integration.
/// </summary>
public class SystemTraySettings
{
    /// <summary>
    /// Whether the tray icon should be created during startup.
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Whether the main window should start hidden when tray is enabled.
    /// </summary>
    public bool StartMinimizedToTray { get; set; }

    /// <summary>
    /// Behavior when the user closes the main window while tray is enabled.
    /// </summary>
    public TrayCloseBehavior CloseBehavior { get; set; } = TrayCloseBehavior.MinimizeToTray;

    /// <summary>
    /// Behavior when the user minimizes the main window while tray is enabled.
    /// </summary>
    public TrayMinimizeBehavior MinimizeBehavior { get; set; } = TrayMinimizeBehavior.MinimizeToTaskbar;

    /// <summary>
    /// Clone helper for settings copy operations.
    /// </summary>
    public SystemTraySettings Clone() =>
        new()
        {
            IsEnabled = IsEnabled,
            StartMinimizedToTray = StartMinimizedToTray,
            CloseBehavior = CloseBehavior,
            MinimizeBehavior = MinimizeBehavior
        };
}

/// <summary>
/// Close behavior when tray is active.
/// </summary>
public enum TrayCloseBehavior
{
    ExitApplication,
    MinimizeToTray
}

/// <summary>
/// Minimize behavior when tray is active.
/// </summary>
public enum TrayMinimizeBehavior
{
    MinimizeToTaskbar,
    MinimizeToTray
}
