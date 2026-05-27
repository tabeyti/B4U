namespace B4U.Perforce.Records;

/// <summary>
/// Represents one <c>p4 streamlog</c> history entry.
/// </summary>
public sealed class StreamHistoryRecord
{
    public string Stream { get; set; } = string.Empty;
    public string Change { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}
