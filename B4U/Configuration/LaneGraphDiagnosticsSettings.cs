namespace B4U.Configuration;

/// <summary>
/// User-configurable diagnostics for lane graph rendering and selection performance.
/// </summary>
public sealed class LaneGraphDiagnosticsSettings
{
    /// <summary>
    /// Enables timing logs for lane graph reload, selection, and focus operations.
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Creates a copy of the lane graph diagnostics settings.
    /// </summary>
    /// <returns>A copied settings instance.</returns>
    public LaneGraphDiagnosticsSettings Clone() =>
        new()
        {
            IsEnabled = IsEnabled
        };
}
