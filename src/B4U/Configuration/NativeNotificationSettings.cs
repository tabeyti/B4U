namespace B4U.Configuration;

/// <summary>
/// User settings for native operating-system notifications.
/// </summary>
public sealed class NativeNotificationSettings
{
    /// <summary>
    /// Whether native operating-system notifications are enabled.
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Controls when native notifications may be shown.
    /// </summary>
    public NativeNotificationDeliveryMode DeliveryMode { get; set; } =
        NativeNotificationDeliveryMode.WhenAppInactive;

    /// <summary>
    /// Minimum operation duration required before completion notifications are shown.
    /// </summary>
    public int MinimumOperationDurationSeconds { get; set; } = 10;

    /// <summary>
    /// Number of seconds to suppress repeated failure notifications.
    /// </summary>
    public int RepeatedFailureThrottleSeconds { get; set; } = 60;

    /// <summary>
    /// Whether action buttons should be included when the current platform supports them.
    /// </summary>
    public bool ShowActionButtons { get; set; } = true;

    /// <summary>
    /// Category-level notification preferences.
    /// </summary>
    public NativeNotificationCategorySettings Categories { get; set; } = new();

    /// <summary>
    /// Clone helper for settings copy operations.
    /// </summary>
    public NativeNotificationSettings Clone() =>
        new()
        {
            IsEnabled = IsEnabled,
            DeliveryMode = DeliveryMode,
            MinimumOperationDurationSeconds = MinimumOperationDurationSeconds,
            RepeatedFailureThrottleSeconds = RepeatedFailureThrottleSeconds,
            ShowActionButtons = ShowActionButtons,
            Categories = Categories?.Clone() ?? new NativeNotificationCategorySettings()
        };
}

/// <summary>
/// Determines when native notifications are delivered.
/// </summary>
public enum NativeNotificationDeliveryMode
{
    /// <summary>
    /// Show native notifications only while B4U is hidden or inactive.
    /// </summary>
    WhenAppInactive,

    /// <summary>
    /// Show native notifications whenever category settings allow them.
    /// </summary>
    Always,

    /// <summary>
    /// Show warnings and errors normally, and suppress success/info while B4U is active.
    /// </summary>
    WarningsAndErrorsOnly
}

/// <summary>
/// Category-level native notification preferences.
/// </summary>
public sealed class NativeNotificationCategorySettings
{
    /// <summary>
    /// Whether completed sync workflows may show native notifications.
    /// </summary>
    public bool SyncCompleted { get; set; } = true;

    /// <summary>
    /// Whether completed long-running workflows may show native notifications.
    /// </summary>
    public bool LongRunningOperationCompleted { get; set; } = true;

    /// <summary>
    /// Whether failed operations may show native notifications.
    /// </summary>
    public bool OperationFailed { get; set; } = true;

    /// <summary>
    /// Whether authentication-required events may show native notifications.
    /// </summary>
    public bool AuthenticationRequired { get; set; } = true;

    /// <summary>
    /// Whether connection status changes may show native notifications.
    /// </summary>
    public bool ConnectionStatus { get; set; }

    /// <summary>
    /// Whether review update events may show native notifications.
    /// </summary>
    public bool ReviewUpdates { get; set; }

    /// <summary>
    /// Clone helper for settings copy operations.
    /// </summary>
    public NativeNotificationCategorySettings Clone() =>
        new()
        {
            SyncCompleted = SyncCompleted,
            LongRunningOperationCompleted = LongRunningOperationCompleted,
            OperationFailed = OperationFailed,
            AuthenticationRequired = AuthenticationRequired,
            ConnectionStatus = ConnectionStatus,
            ReviewUpdates = ReviewUpdates
        };
}
