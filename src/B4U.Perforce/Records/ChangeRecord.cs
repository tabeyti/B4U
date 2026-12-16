using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

public class ChangeRecord
{
    public string Change { get; set; } = string.Empty;
    public string OldChange { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public long Time { get; set; }
    public string Client { get; set; } = string.Empty;

    [JsonIgnore]
    public DateTime DateTime => DateTimeOffset.FromUnixTimeSeconds(Time).UtcDateTime;
    public string Desc { get; set; } = string.Empty;
    
    /// <summary>
    /// Present (empty string) when the changelist has shelved files.
    /// </summary>
    public string? Shelved { get; set; }
    
    /// <summary>
    /// "1" when the changelist has promoted shelved files.
    /// </summary>
    public string? IsPromoted { get; set; }
    
    /// <summary>
    /// True if the changelist has shelved files (based on Shelved or IsPromoted fields).
    /// </summary>
    [JsonIgnore]
    public bool HasShelvedFiles => Shelved != null || IsPromoted == "1";
}