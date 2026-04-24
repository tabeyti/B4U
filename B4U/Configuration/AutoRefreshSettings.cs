namespace B4U.Configuration;

/// <summary>
/// Settings for automatic server update checking.
/// Similar to P4V's "Check server for updates every X minutes" feature.
/// </summary>
public class AutoRefreshSettings
{
    public const int DefaultIntervalMinutes = 1;
    public const int MinIntervalMinutes = 1;
    public const int MaxIntervalMinutes = 60;

    /// <summary>
    /// Whether auto-refresh is enabled.
    /// </summary>
    public bool IsEnabled { get; set; } = false;

    /// <summary>
    /// Interval in minutes between automatic server checks.
    /// Default is 1 minute (matching P4V's default).
    /// </summary>
    public int IntervalMinutes { get; set; } = DefaultIntervalMinutes;
}
