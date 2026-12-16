namespace B4U.Configuration;

/// <summary>
/// User settings for optional live diagnostics export.
/// </summary>
public sealed class DiagnosticsSettings
{
    /// <summary>
    /// Gets or sets a value indicating whether B4U should export live UDP telemetry.
    /// </summary>
    public bool EnableUdpTelemetry { get; set; }

    /// <summary>
    /// Gets or sets the UDP host used by the diagnostics exporter.
    /// </summary>
    public string UdpHost { get; set; } = "127.0.0.1";

    /// <summary>
    /// Gets or sets the UDP port used by the diagnostics exporter.
    /// </summary>
    public int UdpPort { get; set; } = 54831;

    /// <summary>
    /// Creates a copy of this settings object.
    /// </summary>
    public DiagnosticsSettings Clone() =>
        new()
        {
            EnableUdpTelemetry = EnableUdpTelemetry,
            UdpHost = UdpHost,
            UdpPort = UdpPort
        };
}
