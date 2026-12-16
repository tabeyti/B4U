using System.Text.Json.Serialization;

namespace B4U.Models.Swarm;

/// <summary>
/// Raw Swarm API activity DTO for deserialization.
/// </summary>
public sealed class SwarmApiActivity
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("user")]
    public string? User { get; set; }

    [JsonPropertyName("action")]
    public string? Action { get; set; }

    [JsonPropertyName("target")]
    public string? Target { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("time")]
    public long Time { get; set; }
}

/// <summary>
/// Response envelope for Swarm activity API.
/// </summary>
public sealed class SwarmActivityResponse
{
    [JsonPropertyName("activity")]
    public SwarmApiActivity[]? Activity { get; set; }

    [JsonPropertyName("data")]
    public SwarmActivityDataEnvelope? Data { get; set; }
}

/// <summary>
/// Data envelope within activity response.
/// </summary>
public sealed class SwarmActivityDataEnvelope
{
    [JsonPropertyName("activity")]
    public SwarmApiActivity[]? Activity { get; set; }
}
