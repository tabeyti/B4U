namespace B4U.Services.Base;

/// <summary>
/// Reports whether B4U's main window is currently visible and active.
/// </summary>
public interface IWindowActivityService
{
    /// <summary>
    /// True when the main window is visible.
    /// </summary>
    bool IsMainWindowVisible { get; }

    /// <summary>
    /// True when the main window is active.
    /// </summary>
    bool IsMainWindowActive { get; }

    /// <summary>
    /// True when native notifications should treat the app as inactive.
    /// </summary>
    bool IsAppInactive { get; }
}
