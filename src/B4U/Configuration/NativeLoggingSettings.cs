namespace B4U.Configuration;

/// <summary>
/// User-configurable diagnostics for the native Perforce bridge.
/// </summary>
public sealed class NativeLoggingSettings
{
    /// <summary>
    /// Enables detailed logging around native command execution and callbacks.
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Includes raw native JSON payloads in the log output when enabled.
    /// </summary>
    public bool IncludeRawPayloads { get; set; }

    public NativeLoggingSettings Clone() =>
        new()
        {
            IsEnabled = IsEnabled,
            IncludeRawPayloads = IncludeRawPayloads
        };
}
