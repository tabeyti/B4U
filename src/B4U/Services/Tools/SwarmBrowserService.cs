using System;
using System.Diagnostics;
using System.Linq;
using B4U.Services.Base;

namespace B4U.Services.Tools;

/// <summary>
/// Opens Helix Swarm resources in the user's browser.
/// </summary>
internal sealed class SwarmBrowserService : ISwarmBrowserService
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly ISwarmConnectionState _connection;

    public SwarmBrowserService(
        Serilog.ILogger logger,
        INotificationService notificationService,
        ISwarmConnectionState connection)
    {
        _logger = logger;
        _notificationService = notificationService;
        _connection = connection;
    }

    public bool IsConfigured => _connection.IsConfigured;

    public void OpenReviewInBrowser(int reviewId)
    {
        if (!IsConfigured) return;

        string url = $"{_connection.ServerUrl!.TrimEnd('/')}/reviews/{reviewId}";
        OpenUrl(url);
    }

    public void OpenChangeInBrowser(string changeId)
    {
        if (!IsConfigured) return;

        string url = $"{_connection.ServerUrl!.TrimEnd('/')}/changes/{changeId}";
        OpenUrl(url);
    }

    public void OpenFileInBrowser(string depotPath)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(depotPath))
        {
            return;
        }

        string normalizedDepotPath = depotPath.Trim().TrimStart('/');
        if (string.IsNullOrWhiteSpace(normalizedDepotPath))
        {
            return;
        }

        string encodedPath = string.Join(
            "/",
            normalizedDepotPath
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(Uri.EscapeDataString));

        string url = $"{_connection.ServerUrl!.TrimEnd('/')}/files/{encodedPath}";
        OpenUrl(url);
    }

    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to open URL {url}", ex);
            _ = _notificationService.NotifyError($"Failed to open browser: {ex.Message}");
        }
    }
}
