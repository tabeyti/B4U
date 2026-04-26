using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace B4U.Models.Swarm;

/// <summary>
/// Raw Swarm API comment DTO for deserialization.
/// </summary>
public sealed class SwarmApiComment
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("body")]
    public string? Body { get; set; }

    [JsonPropertyName("user")]
    public string? User { get; set; }

    [JsonPropertyName("updated")]
    public long? Updated { get; set; }

    [JsonPropertyName("time")]
    public long Time { get; set; }

    /// <summary>
    /// Swarm returns edited as null, true/false, or a Unix epoch int (e.g., 1777043250).
    /// Using JsonElement to handle the polymorphic shape.
    /// </summary>
    [JsonPropertyName("edited")]
    public JsonElement? EditedRaw { get; set; }

    /// <summary>
    /// Whether this comment has been edited. Treats any truthy/non-null value as edited.
    /// </summary>
    [JsonIgnore]
    public bool Edited
    {
        get
        {
            if (EditedRaw is not { } el) return false;
            return el.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Null => false,
                JsonValueKind.Undefined => false,
                JsonValueKind.Number => true,
                JsonValueKind.String => !string.IsNullOrEmpty(el.GetString()),
                _ => false
            };
        }
    }

    [JsonPropertyName("taskState")]
    public string? TaskState { get; set; }

    [JsonPropertyName("likes")]
    public List<string>? Likes { get; set; }

    [JsonPropertyName("reactions")]
    public JsonElement? ReactionsRaw { get; set; }

    [JsonPropertyName("readBy")]
    public List<string>? ReadBy { get; set; }

    [JsonPropertyName("context")]
    public SwarmApiCommentContext? Context { get; set; }
}

/// <summary>
/// Context of a Swarm comment (file, line, version, parent comment).
/// Swarm is inconsistent with types: "version" may be an int or a string,
/// "content" may be a string array or null. Using JsonElement for polymorphic fields.
/// </summary>
public sealed class SwarmApiCommentContext
{
    [JsonPropertyName("file")]
    public string? File { get; set; }

    [JsonPropertyName("leftLine")]
    public int? LeftLine { get; set; }

    [JsonPropertyName("rightLine")]
    public int? RightLine { get; set; }

    [JsonPropertyName("line")]
    public int? Line { get; set; }

    [JsonPropertyName("startLine")]
    public int? StartLine { get; set; }

    [JsonPropertyName("endLine")]
    public int? EndLine { get; set; }

    /// <summary>
    /// Swarm returns content as a JSON array of strings (diff context lines) or null.
    /// </summary>
    [JsonPropertyName("content")]
    public JsonElement? Content { get; set; }

    /// <summary>
    /// Swarm returns version as an int or a string (e.g. "1" or 2).
    /// </summary>
    [JsonPropertyName("version")]
    public JsonElement? VersionRaw { get; set; }

    /// <summary>
    /// Safely extracts the version as an int from the polymorphic VersionRaw field.
    /// </summary>
    [JsonIgnore]
    public int? Version
    {
        get
        {
            if (VersionRaw is not { } el) return null;
            return el.ValueKind switch
            {
                JsonValueKind.Number => el.TryGetInt32(out int v) ? v : null,
                JsonValueKind.String => int.TryParse(el.GetString(), out int v2) ? v2 : null,
                _ => null
            };
        }
    }

    [JsonPropertyName("comment")]
    public int? Comment { get; set; }

    [JsonPropertyName("review")]
    public int? Review { get; set; }

    [JsonPropertyName("description")]
    public int? Description { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("md5")]
    public string? Md5 { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("change")]
    public int? Change { get; set; }
}

/// <summary>
/// Response envelope for Swarm comments API.
/// </summary>
public sealed class SwarmCommentsResponse
{
    [JsonPropertyName("comments")]
    public SwarmApiComment[]? Comments { get; set; }

    [JsonPropertyName("data")]
    public SwarmCommentsDataEnvelope? Data { get; set; }

    [JsonPropertyName("lastSeen")]
    public int? LastSeen { get; set; }
}

/// <summary>
/// Data envelope within comments response.
/// </summary>
public sealed class SwarmCommentsDataEnvelope
{
    [JsonPropertyName("comments")]
    public SwarmApiComment[]? Comments { get; set; }
}
