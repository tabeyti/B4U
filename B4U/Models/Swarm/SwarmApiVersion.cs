using System.Text.Json.Serialization;

namespace B4U.Models.Swarm;

/// <summary>
/// Raw Swarm API version DTO for deserialization (from review detail payload).
/// </summary>
public sealed class SwarmApiVersion
{
    [JsonPropertyName("difference")]
    public int Difference { get; set; }

    [JsonPropertyName("change")]
    public int Change { get; set; }

    [JsonPropertyName("archiveChange")]
    public int? ArchiveChange { get; set; }

    [JsonPropertyName("streamSpecDifference")]
    public int StreamSpecDifference { get; set; }

    [JsonPropertyName("stream")]
    public string? Stream { get; set; }

    [JsonPropertyName("addChangeMode")]
    public string? AddChangeMode { get; set; }

    [JsonPropertyName("pending")]
    public bool Pending { get; set; }

    [JsonPropertyName("user")]
    public string? User { get; set; }

    [JsonPropertyName("time")]
    public long? Time { get; set; }
}
