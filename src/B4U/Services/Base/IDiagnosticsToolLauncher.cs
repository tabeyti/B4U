using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Opens the B4U diagnostics companion viewer and ensures live telemetry is enabled.
/// </summary>
public interface IDiagnosticsToolLauncher
{
    /// <summary>
    /// Enables diagnostics telemetry for the current profile and launches the companion viewer.
    /// </summary>
    Task LaunchAsync();
}
