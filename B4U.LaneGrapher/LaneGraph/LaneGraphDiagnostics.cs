using Serilog;

namespace B4U.LaneGrapher.LaneGraph;

/// <summary>
/// Provides opt-in lane graph timing diagnostics.
/// </summary>
public static class LaneGraphDiagnostics
{
    private const string EnvironmentVariableName = "B4U_LANE_GRAPH_DIAGNOSTICS";
    private static readonly ILogger Logger = Log.ForContext("SourceContext", "B4U.LaneGrapher");

    static LaneGraphDiagnostics()
    {
        string? value = Environment.GetEnvironmentVariable(EnvironmentVariableName);
        if (!string.IsNullOrWhiteSpace(value))
        {
            IsEnabled = IsEnabledValue(value);
        }
    }

    /// <summary>
    /// Gets whether lane graph diagnostic logging is enabled.
    /// </summary>
    public static bool IsEnabled { get; private set; }

    /// <summary>
    /// Enables or disables lane graph diagnostic logging for the current process.
    /// </summary>
    /// <param name="enabled">Whether diagnostic logging should be enabled.</param>
    public static void Configure(bool enabled)
    {
        IsEnabled = enabled;
        Logger.Information("LaneGraphDiagnostics configured. Enabled={Enabled}", enabled);
    }

    /// <summary>
    /// Writes an information-level diagnostic event when diagnostics are enabled.
    /// </summary>
    /// <param name="messageTemplate">The Serilog message template.</param>
    /// <param name="propertyValues">The message template property values.</param>
    public static void Information(string messageTemplate, params object?[] propertyValues)
    {
        if (!IsEnabled)
        {
            return;
        }

        Logger.Information(messageTemplate, propertyValues);
    }

    private static bool IsEnabledValue(string value) =>
        value.Equals("1", StringComparison.OrdinalIgnoreCase)
        || value.Equals("true", StringComparison.OrdinalIgnoreCase)
        || value.Equals("yes", StringComparison.OrdinalIgnoreCase)
        || value.Equals("on", StringComparison.OrdinalIgnoreCase);
}
