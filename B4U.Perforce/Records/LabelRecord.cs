using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

/// <summary>
/// Represents a Perforce label summary record from <c>p4 labels</c>.
/// </summary>
public sealed class LabelRecord
{
    [JsonPropertyName("label")]
    public string Label { get; set; } = string.Empty;

    [JsonPropertyName("owner")]
    public string Owner { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("access")]
    public long Access { get; set; }

    [JsonPropertyName("update")]
    public long Update { get; set; }

    [JsonPropertyName("options")]
    public string Options { get; set; } = string.Empty;

    [JsonPropertyName("revision")]
    public string Revision { get; set; } = string.Empty;

    [JsonPropertyName("serverID")]
    public string ServerId { get; set; } = string.Empty;

    [JsonIgnore]
    public bool IsAutomatic => !string.IsNullOrWhiteSpace(Revision);

    [JsonIgnore]
    public bool IsLocked => Options.Contains("locked", StringComparison.OrdinalIgnoreCase)
        && !Options.Contains("unlocked", StringComparison.OrdinalIgnoreCase);
}
