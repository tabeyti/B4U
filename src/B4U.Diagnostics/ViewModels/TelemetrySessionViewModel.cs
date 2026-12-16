namespace B4U.Diagnostics.ViewModels;

/// <summary>
/// Represents one process session announced by ProDiagnostics transport.
/// </summary>
public sealed class TelemetrySessionViewModel
{
    public TelemetrySessionViewModel(Guid sessionId)
    {
        SessionId = sessionId;
    }

    public Guid SessionId { get; }

    public string DisplayName { get; set; } = string.Empty;

    public string ProcessText { get; set; } = string.Empty;

    public DateTimeOffset LastSeen { get; set; }
}
