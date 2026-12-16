using System;

namespace B4U.Models.Notifications;

/// <summary>
/// Represents a notification request that can be routed to in-app and native OS notification surfaces.
/// </summary>
public sealed record AppNotificationRequest
{
    /// <summary>
    /// Notification title.
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Notification body text.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// Notification severity.
    /// </summary>
    public AppNotificationSeverity Severity { get; init; }

    /// <summary>
    /// Notification category used for native routing preferences.
    /// </summary>
    public AppNotificationCategory Category { get; init; } = AppNotificationCategory.General;

    /// <summary>
    /// Whether this request is eligible for native OS notification routing.
    /// </summary>
    public bool AllowNativeNotification { get; init; }

    /// <summary>
    /// Whether the native backend should show explicit action buttons when supported.
    /// </summary>
    public bool ShowNativeActionButton { get; init; } = true;

    /// <summary>
    /// Optional operation duration used for completion-notification thresholds.
    /// </summary>
    public TimeSpan? OperationDuration { get; init; }

    /// <summary>
    /// Optional action to execute when the native notification is activated.
    /// </summary>
    public AppNotificationAction? Action { get; init; }
}

/// <summary>
/// App notification severity.
/// </summary>
public enum AppNotificationSeverity
{
    /// <summary>
    /// Informational notification.
    /// </summary>
    Info,

    /// <summary>
    /// Successful operation notification.
    /// </summary>
    Success,

    /// <summary>
    /// Warning notification.
    /// </summary>
    Warning,

    /// <summary>
    /// Error notification.
    /// </summary>
    Error
}

/// <summary>
/// App notification category.
/// </summary>
public enum AppNotificationCategory
{
    /// <summary>
    /// General app notification without a dedicated native category.
    /// </summary>
    General,

    /// <summary>
    /// Sync workflow completed.
    /// </summary>
    SyncCompleted,

    /// <summary>
    /// Long-running workflow completed.
    /// </summary>
    LongRunningOperationCompleted,

    /// <summary>
    /// Operation failed.
    /// </summary>
    OperationFailed,

    /// <summary>
    /// User authentication is required.
    /// </summary>
    AuthenticationRequired,

    /// <summary>
    /// Perforce connection status changed.
    /// </summary>
    ConnectionStatus,

    /// <summary>
    /// Code review status changed.
    /// </summary>
    ReviewUpdate
}

/// <summary>
/// Action metadata for native notification activation.
/// </summary>
public sealed record AppNotificationAction
{
    /// <summary>
    /// Action kind.
    /// </summary>
    public required AppNotificationActionKind Kind { get; init; }

    /// <summary>
    /// Optional action argument.
    /// </summary>
    public string? Argument { get; init; }
}

/// <summary>
/// Supported notification activation actions.
/// </summary>
public enum AppNotificationActionKind
{
    /// <summary>
    /// Open and activate B4U.
    /// </summary>
    OpenB4U,

    /// <summary>
    /// Open the Pending tool.
    /// </summary>
    OpenPending,

    /// <summary>
    /// Open progress details.
    /// </summary>
    OpenProgressDetails,

    /// <summary>
    /// Open the Command Log tool.
    /// </summary>
    OpenCommandLog,

    /// <summary>
    /// Open the connection manager.
    /// </summary>
    OpenConnectionManager,

    /// <summary>
    /// Open the Code Review tool.
    /// </summary>
    OpenCodeReview
}
