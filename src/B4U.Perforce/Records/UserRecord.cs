using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

public sealed class UserRecord
{
    public string User { get; set; } = string.Empty;
    public long Update { get; set; }
    public long Access { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;

    [JsonIgnore]
    public DateTime UpdateDateTime => DateTimeOffset.FromUnixTimeSeconds(Update).UtcDateTime;

    [JsonIgnore]
    public DateTime AccessDateTime => DateTimeOffset.FromUnixTimeSeconds(Access).UtcDateTime;
}
