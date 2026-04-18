using System;

namespace B4U.Services.Base;

/// <summary>
/// Service for automatic periodic refresh of Perforce data.
/// Similar to P4V's "Check server for updates every X minutes" feature.
/// </summary>
public interface IAutoRefreshService : IDisposable
{
    /// <summary>
    /// Whether auto-refresh is currently enabled.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// The interval in minutes between automatic refreshes.
    /// </summary>
    int IntervalMinutes { get; }

    /// <summary>
    /// Whether a refresh is currently in progress.
    /// </summary>
    bool IsRefreshing { get; }

    /// <summary>
    /// Event raised when auto-refresh settings change.
    /// </summary>
    event EventHandler? SettingsChanged;

    /// <summary>
    /// Starts the auto-refresh timer with the current settings.
    /// </summary>
    void Start();

    /// <summary>
    /// Stops the auto-refresh timer.
    /// </summary>
    void Stop();

    /// <summary>
    /// Updates the auto-refresh settings and restarts the timer if enabled.
    /// </summary>
    /// <param name="enabled">Whether auto-refresh should be enabled</param>
    /// <param name="intervalMinutes">The interval in minutes between refreshes</param>
    void UpdateSettings(bool enabled, int intervalMinutes);

    /// <summary>
    /// Triggers an immediate refresh, bypassing the timer.
    /// </summary>
    void RefreshNow();
}
