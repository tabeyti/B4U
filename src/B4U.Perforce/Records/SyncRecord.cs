using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

/// <summary>
/// Record returned by p4 sync command for each file synced.
/// </summary>
public class SyncRecord
{
    [JsonPropertyName("depotFile")]
    public string DepotFile { get; set; } = string.Empty;

    [JsonPropertyName("clientFile")]
    public string ClientFile { get; set; } = string.Empty;

    [JsonPropertyName("rev")]
    public int Rev { get; set; }

    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("fileSize")]
    public long FileSize { get; set; }

    /// <summary>
    /// Path on local filesystem.
    /// </summary>
    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;
}
