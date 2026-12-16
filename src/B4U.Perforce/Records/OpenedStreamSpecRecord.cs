namespace B4U.Perforce.Records;

/// <summary>
/// Represents a stream spec opened in a pending changelist.
/// </summary>
public sealed class OpenedStreamSpecRecord
{
    public string Stream { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public string Change { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
}
