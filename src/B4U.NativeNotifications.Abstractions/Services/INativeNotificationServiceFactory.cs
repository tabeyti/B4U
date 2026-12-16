using Serilog;

namespace B4U.Services.Base;

/// <summary>
/// Creates a platform-specific native notification service.
/// </summary>
public interface INativeNotificationServiceFactory
{
    /// <summary>
    /// User-facing platform name.
    /// </summary>
    string PlatformName { get; }

    /// <summary>
    /// Creates a native notification service.
    /// </summary>
    INativeNotificationService Create(ILogger logger);
}
