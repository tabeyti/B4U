namespace B4U.Diagnostics.ViewModels;

/// <summary>
/// Represents one UDP telemetry row displayed by the diagnostics viewer.
/// </summary>
public sealed record TelemetryRowViewModel(
    DateTimeOffset Timestamp,
    string Kind,
    string Name,
    string Value,
    string Tags,
    Guid SessionId)
{
    public string TimeText => Timestamp.LocalDateTime.ToString("HH:mm:ss.fff");
}
