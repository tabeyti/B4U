using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

public class WorkspaceRecord
{
    public string Client { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public string Root { get; set; } = string.Empty;
    public string Stream { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ServerId { get; set; } = string.Empty;
    public long Access { get; set; }
    public long Update { get; set; }

    [JsonIgnore]
    public DateTime AccessDateTime => Access > 0
        ? DateTimeOffset.FromUnixTimeSeconds(Access).LocalDateTime
        : DateTime.MinValue;

    [JsonIgnore]
    public DateTime UpdateDateTime => Update > 0
        ? DateTimeOffset.FromUnixTimeSeconds(Update).LocalDateTime
        : DateTime.MinValue;

    /// <summary>
    /// Indicates whether this workspace is the currently active workspace.
    /// Set by the ViewModel when loading workspaces.
    /// </summary>
    [JsonIgnore]
    public bool IsCurrentWorkspace { get; set; }
}
