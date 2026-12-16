using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

/// <summary>
/// Represents a Perforce branch spec summary record from "p4 branches".
/// </summary>
public sealed class BranchRecord
{
    public string Branch { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public long Update { get; set; }
    public long Access { get; set; }
    public string Description { get; set; } = string.Empty;

    [JsonIgnore]
    public DateTime UpdateDateTime => DateTimeOffset.FromUnixTimeSeconds(Update).UtcDateTime;

    [JsonIgnore]
    public DateTime AccessDateTime => DateTimeOffset.FromUnixTimeSeconds(Access).UtcDateTime;
}
