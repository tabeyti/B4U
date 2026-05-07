using System;
using Avalonia.Controls.ApplicationLifetimes;

namespace B4U.Services.Base;

/// <summary>
/// Owns tray icon lifecycle and menu integration.
/// </summary>
public interface ITrayIconService : IDisposable
{
    /// <summary>
    /// True when the tray icon is running and visible.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Starts tray integration for the desktop application.
    /// </summary>
    void Start(IClassicDesktopStyleApplicationLifetime desktop);

    /// <summary>
    /// Stops tray integration and disposes icon resources.
    /// </summary>
    void Stop();

    /// <summary>
    /// Shows and activates the main window.
    /// </summary>
    void ShowMainWindow();

    /// <summary>
    /// Hides the main window to tray.
    /// </summary>
    void HideMainWindowToTray();

    /// <summary>
    /// Requests app shutdown through tray flow.
    /// </summary>
    void ExitApplication();

    /// <summary>
    /// Rebuilds tooltip/menu state.
    /// </summary>
    void Refresh();
}
