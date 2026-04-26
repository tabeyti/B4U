using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace B4U.Models.Swarm;

/// <summary>
/// Raw Swarm API transition DTO for deserialization.
/// </summary>
public sealed class SwarmApiTransition
{
    [JsonPropertyName("state")]
    public string? State { get; set; }

    [JsonPropertyName("label")]
    public string? Label { get; set; }
}

/// <summary>
/// Response envelope for review transitions API.
/// Swarm returns transitions as an object where keys are target states and values are labels,
/// e.g. {"approved":"Approve","rejected":"Reject"}, wrapped in a data envelope.
/// </summary>
public sealed class SwarmTransitionsResponse
{
    [JsonPropertyName("transitions")]
    public Dictionary<string, string>? Transitions { get; set; }

    [JsonPropertyName("data")]
    public SwarmTransitionsDataEnvelope? Data { get; set; }
}

/// <summary>
/// Data envelope within transitions response.
/// </summary>
public sealed class SwarmTransitionsDataEnvelope
{
    [JsonPropertyName("transitions")]
    public Dictionary<string, string>? Transitions { get; set; }
}
