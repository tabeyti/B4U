using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

public class FilesFileRecord
{
    public string Action { get; set; } = string.Empty;
    public string Change { get; set; } = string.Empty;
    public string DepotFile { get; set; } = string.Empty;
    public string Rev { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public long Time { get; set; }

    [JsonIgnore]
    public DateTime DateTime => DateTimeOffset.FromUnixTimeSeconds(Time).UtcDateTime;
}