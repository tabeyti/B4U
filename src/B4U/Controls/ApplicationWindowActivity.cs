using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace B4U.Controls;

internal static class ApplicationWindowActivity
{
    public static bool HasActiveWindow(Window fallbackWindow)
    {
        if (fallbackWindow.IsActive)
        {
            return true;
        }

        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            return false;
        }

        foreach (Window window in desktop.Windows)
        {
            if (window.IsActive)
            {
                return true;
            }
        }

        return false;
    }
}
