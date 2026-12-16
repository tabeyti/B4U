using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

/// <summary>
/// Represents a pending integration changelist from "p4 interchanges".
/// </summary>
public sealed class InterchangeRecord
{
    public string Change { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public long Time { get; set; }
    public string Client { get; set; } = string.Empty;
    public string Desc { get; set; } = string.Empty;

    [JsonIgnore]
    public DateTime DateTime => DateTimeOffset.FromUnixTimeSeconds(Time).UtcDateTime;
}
