using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using B4U.Configuration;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Service for automatic periodic refresh of Perforce data.
/// Refreshes pending changes, opened files, and shelved files on a configurable interval.
/// </summary>
public class AutoRefreshService : IAutoRefreshService
{
    private readonly ILogger _logger;
    private readonly UserSettings _userSettings;
    private readonly IRefreshCoordinator _refreshCoordinator;
    
    private Timer? _timer;
    private bool _isRefreshing;
    private bool _disposed;

    public bool IsEnabled => _userSettings.AutoRefresh.IsEnabled;
    public int IntervalMinutes => _userSettings.AutoRefresh.IntervalMinutes;
    public bool IsRefreshing => _isRefreshing;

    public event EventHandler? SettingsChanged;

    public AutoRefreshService(
        ILogger logger,
        UserSettings userSettings,
        IRefreshCoordinator refreshCoordinator)
    {
        _logger = logger;
        _userSettings = userSettings;
        _refreshCoordinator = refreshCoordinator;
    }

    public void Start()
    {
        if (_disposed) return;
        
        Stop(); // Ensure any existing timer is stopped
        
        if (!IsEnabled)
        {
            _logger.Debug("Auto-refresh is disabled, not starting timer");
            return;
        }

        var interval = TimeSpan.FromMinutes(IntervalMinutes);
        _logger.Information("Starting auto-refresh timer with interval of {Interval} minutes", IntervalMinutes);
        
        _timer = new Timer(
            callback: OnTimerElapsed,
            state: null,
            dueTime: interval, // First tick after interval
            period: interval);
    }

    public void Stop()
    {
        if (_timer != null)
        {
            _logger.Debug("Stopping auto-refresh timer");
            _timer.Dispose();
            _timer = null;
        }
    }

    public void UpdateSettings(bool enabled, int intervalMinutes)
    {
        // Clamp interval to valid range
        intervalMinutes = Math.Clamp(
            intervalMinutes,
            AutoRefreshSettings.MinIntervalMinutes,
            AutoRefreshSettings.MaxIntervalMinutes);

        bool settingsChanged = _userSettings.AutoRefresh.IsEnabled != enabled ||
                               _userSettings.AutoRefresh.IntervalMinutes != intervalMinutes;

        _userSettings.AutoRefresh.IsEnabled = enabled;
        _userSettings.AutoRefresh.IntervalMinutes = intervalMinutes;
        _userSettings.Save();

        _logger.Information(
            "Auto-refresh settings updated: Enabled={Enabled}, Interval={Interval} minutes",
            enabled, intervalMinutes);

        if (settingsChanged)
        {
            SettingsChanged?.Invoke(this, EventArgs.Empty);
            
            // Restart timer with new settings
            if (enabled)
            {
                Start();
            }
            else
            {
                Stop();
            }
        }
    }

    public void RefreshNow()
    {
        if (_isRefreshing)
        {
            _logger.Debug("Refresh already in progress, skipping manual refresh request");
            return;
        }

        _ = ExecuteRefreshAsync();
    }

    private void OnTimerElapsed(object? state)
    {
        if (_isRefreshing)
        {
            _logger.Debug("Refresh already in progress, skipping timer tick");
            return;
        }

        // Execute refresh on the UI thread
        Dispatcher.UIThread.Post(() => _ = ExecuteRefreshAsync());
    }

    private async Task ExecuteRefreshAsync()
    {
        if (_isRefreshing) return;

        _isRefreshing = true;
        _logger.Debug("Auto-refresh starting");

        try
        {
            await _refreshCoordinator.RefreshVisibleToolsAsync();
            
            _logger.Debug("Auto-refresh completed successfully");
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Auto-refresh failed");
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        
        Stop();
        GC.SuppressFinalize(this);
    }
}
