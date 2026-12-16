using System;
using System.Threading.Tasks;
using B4U.Models.Notifications;
using B4U.Services.Base;

namespace B4U.Services;

/// <summary>
/// Safe no-op native notification service for unsupported platforms or unfinished backends.
/// </summary>
public sealed class UnsupportedNativeNotificationService : INativeNotificationService
{
    /// <inheritdoc />
    public bool IsAvailable => false;

    /// <inheritdoc />
    public string PlatformName =>
        OperatingSystem.IsWindows()
            ? "Windows"
            : OperatingSystem.IsMacOS()
                ? "macOS"
                : OperatingSystem.IsLinux()
                    ? "Linux"
                    : "Unsupported";

    /// <inheritdoc />
    public string AvailabilityStatus =>
        $"{PlatformName} native notifications are not available in this build.";

    /// <inheritdoc />
    public Task InitializeAsync() => Task.CompletedTask;

    /// <inheritdoc />
    public Task ShowAsync(AppNotificationRequest request) => Task.CompletedTask;

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
