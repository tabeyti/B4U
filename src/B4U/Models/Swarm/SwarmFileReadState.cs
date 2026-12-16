using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace B4U.Models.Swarm;

/// <summary>
/// Per-file read state returned by Swarm for the authenticated user's review file read status.
/// </summary>
public sealed class SwarmFileReadState
{
    /// <summary>
    /// Gets or sets the review id that owns the file.
    /// </summary>
    [JsonPropertyName("review")]
    public int Review { get; set; }

    /// <summary>
    /// Gets or sets the depot file path.
    /// </summary>
    [JsonPropertyName("depotFile")]
    public string? DepotFile { get; set; }

    /// <summary>
    /// Gets or sets the users who marked this file as read.
    /// </summary>
    [JsonPropertyName("readBy")]
    public Dictionary<string, SwarmFileReadByEntry>? ReadBy { get; set; }
}

/// <summary>
/// Swarm read marker metadata for one user and file.
/// </summary>
public sealed class SwarmFileReadByEntry
{
    /// <summary>
    /// Gets or sets the review version marked as read.
    /// </summary>
    [JsonPropertyName("version")]
    public int Version { get; set; }

    /// <summary>
    /// Gets or sets the file digest marked as read.
    /// </summary>
    [JsonPropertyName("digest")]
    public string? Digest { get; set; }
}
