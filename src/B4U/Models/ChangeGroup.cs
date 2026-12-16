using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace B4U.Models;

public class ConnectionKey
{
    public string Server { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
}

public class ChangeGroup
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ConnectionKey ConnectionKey { get; set; } = new();

    // TODO: only opened/pending CL IDs right now (maybe shelved later)
    public List<string> ChangeIds { get; set; } = new();

    /// <summary>
    /// Border color for the group UI. Format: #RRGGBB hex color, default is blue.
    /// </summary>
    public string BorderColor { get; set; } = "#4472C4";

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    [JsonIgnore]
    public bool IsEmpty => ChangeIds.Count == 0;
}
