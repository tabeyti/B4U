using B4U.Services.Base;
using Serilog;

namespace B4U.Platform.Windows;

/// <summary>
/// Creates the Windows native notification service.
/// </summary>
public sealed class WindowsNativeNotificationServiceFactory : INativeNotificationServiceFactory
{
    /// <inheritdoc />
    public string PlatformName => "Windows";

    /// <inheritdoc />
    public INativeNotificationService Create(ILogger logger) =>
        new WindowsNativeNotificationService(logger);
}
