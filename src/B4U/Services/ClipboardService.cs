using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Centralized clipboard implementation for B4U.
/// </summary>
public class ClipboardService : IClipboardService
{
    private readonly ILogger _logger;

    public ClipboardService(ILogger logger)
    {
        _logger = logger;
    }

    public async Task<bool> SetTextAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            _logger.Debug("Clipboard copy skipped because text was empty");
            return false;
        }

        var clipboard = ResolveClipboard();
        if (clipboard == null)
        {
            _logger.Warning("Clipboard copy failed because clipboard is not available");
            return false;
        }

        try
        {
            await clipboard.SetTextAsync(text);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to write text to clipboard");
            return false;
        }
    }

    private static Avalonia.Input.Platform.IClipboard? ResolveClipboard()
    {
        var app = Application.Current;
        if (app?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            return null;
        }

        return desktop.MainWindow?.Clipboard;
    }
}
