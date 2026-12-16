namespace B4U.Diagnostics.Core.Models;

/// <summary>
/// Represents the Serilog level parsed from a B4U log line.
/// </summary>
public enum DiagnosticLogLevel
{
    /// <summary>
    /// The log level could not be parsed.
    /// </summary>
    Unknown,

    /// <summary>
    /// Verbose diagnostic output.
    /// </summary>
    Verbose,

    /// <summary>
    /// Debug diagnostic output.
    /// </summary>
    Debug,

    /// <summary>
    /// Informational output.
    /// </summary>
    Information,

    /// <summary>
    /// Warning output.
    /// </summary>
    Warning,

    /// <summary>
    /// Error output.
    /// </summary>
    Error,

    /// <summary>
    /// Fatal error output.
    /// </summary>
    Fatal
}
