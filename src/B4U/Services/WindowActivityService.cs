using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using B4U.Services.Base;

namespace B4U.Services;

/// <summary>
/// Reports main-window visibility and activation state.
/// </summary>
public sealed class WindowActivityService : IWindowActivityService
{
    /// <inheritdoc />
    public bool IsMainWindowVisible => Desktop?.MainWindow?.IsVisible == true;

    /// <inheritdoc />
    public bool IsMainWindowActive => Desktop?.MainWindow?.IsActive == true;

    /// <inheritdoc />
    public bool IsAppInactive
    {
        get
        {
            Window? window = Desktop?.MainWindow;
            return window == null ||
                   !window.IsVisible ||
                   window.WindowState == WindowState.Minimized ||
                   !window.IsActive;
        }
    }

    private static IClassicDesktopStyleApplicationLifetime? Desktop =>
        Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
}
