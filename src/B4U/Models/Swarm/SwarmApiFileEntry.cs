using System.Text.Json.Serialization;

namespace B4U.Models.Swarm;

/// <summary>
/// Raw Swarm API file entry DTO for deserialization.
/// </summary>
public sealed class SwarmApiFileEntry
{
    [JsonPropertyName("depotFile")]
    public string? DepotFile { get; set; }

    [JsonPropertyName("action")]
    public string? Action { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("rev")]
    public int Rev { get; set; }

    [JsonPropertyName("digest")]
    public string? Digest { get; set; }
}

/// <summary>
/// Response envelope for review files API.
/// </summary>
public sealed class SwarmFilesResponse
{
    [JsonPropertyName("files")]
    public SwarmApiFileEntry[]? Files { get; set; }

    [JsonPropertyName("data")]
    public SwarmFilesDataEnvelope? Data { get; set; }

    [JsonPropertyName("limited")]
    public bool Limited { get; set; }
}

/// <summary>
/// Data envelope within files response.
/// </summary>
public sealed class SwarmFilesDataEnvelope
{
    [JsonPropertyName("files")]
    public SwarmApiFileEntry[]? Files { get; set; }

    [JsonPropertyName("limited")]
    public bool Limited { get; set; }
}
