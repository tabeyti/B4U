using Avalonia.Controls;

namespace B4U.Services.Base;

/// <summary>
/// Applies tray-aware window lifetime behavior.
/// </summary>
public interface ITrayWindowService
{
    /// <summary>
    /// Handles close interception when tray is enabled.
    /// </summary>
    bool TryHandleClosing(Window window, WindowClosingEventArgs args);

    /// <summary>
    /// Handles minimize behavior transitions.
    /// </summary>
    void HandleWindowStateChanged(Window window);

    /// <summary>
    /// Marks close as intentional app exit.
    /// </summary>
    void RequestExit();
}
