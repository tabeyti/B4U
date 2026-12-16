using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Handles application startup orchestration after DI is configured.
/// </summary>
public interface IApplicationStartupService
{
    /// <summary>
    /// Performs startup initialization that the application previously triggered from the relay manager.
    /// </summary>
    Task StartAsync();
}
