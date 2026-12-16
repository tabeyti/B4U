using Avalonia.Controls;
using Avalonia.Threading;
using B4U.Configuration;
using B4U.Services.Base;

namespace B4U.Services;

/// <summary>
/// Applies tray-aware close/minimize behavior for the main window.
/// </summary>
public class TrayWindowService : ITrayWindowService
{
    private readonly UserSettings _userSettings;
    private readonly ITrayIconService _trayIconService;
    private bool _allowExit;

    public TrayWindowService(UserSettings userSettings, ITrayIconService trayIconService)
    {
        _userSettings = userSettings;
        _trayIconService = trayIconService;
    }

    /// <inheritdoc />
    public bool TryHandleClosing(Window window, WindowClosingEventArgs args)
    {
        if (_allowExit)
        {
            return false;
        }

        SystemTraySettings settings = _userSettings.SystemTray ?? new SystemTraySettings();
        if (!settings.IsEnabled)
        {
            return false;
        }

        if (settings.CloseBehavior == TrayCloseBehavior.ExitApplication)
        {
            return false;
        }

        if (window.WindowState != WindowState.Minimized)
        {
            if (window.DataContext is ViewModels.MainWindowViewModel viewModel)
            {
                viewModel.LayoutSettings.WindowLayout.Position = new Configurations.Position(window.Position);
                viewModel.LayoutSettings.Save();
            }
        }

        args.Cancel = true;
        _trayIconService.HideMainWindowToTray();
        return true;
    }

    /// <inheritdoc />
    public void HandleWindowStateChanged(Window window)
    {
        SystemTraySettings settings = _userSettings.SystemTray ?? new SystemTraySettings();
        if (!settings.IsEnabled)
        {
            return;
        }

        if (settings.MinimizeBehavior != TrayMinimizeBehavior.MinimizeToTray)
        {
            return;
        }

        if (window.WindowState != WindowState.Minimized)
        {
            return;
        }

        Dispatcher.UIThread.Post(_trayIconService.HideMainWindowToTray);
    }

    /// <inheritdoc />
    public void RequestExit()
    {
        _allowExit = true;
        _trayIconService.Stop();
    }
}
