using System;
using System.Threading.Tasks;
using B4U.Models.Notifications;

namespace B4U.Services.Base;

/// <summary>
/// Sends native operating-system notifications when the current platform supports them.
/// </summary>
public interface INativeNotificationService : IDisposable
{
    /// <summary>
    /// True when native notifications are available on the current platform.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// User-facing platform name.
    /// </summary>
    string PlatformName { get; }

    /// <summary>
    /// User-facing availability status.
    /// </summary>
    string AvailabilityStatus { get; }

    /// <summary>
    /// Initializes native notification infrastructure.
    /// </summary>
    Task InitializeAsync();

    /// <summary>
    /// Shows a native notification.
    /// </summary>
    Task ShowAsync(AppNotificationRequest request);
}
