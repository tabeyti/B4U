namespace B4U.Perforce.Records;

/// <summary>
/// Represents a stream spec resolve preview record.
/// </summary>
public sealed class StreamResolvePreviewRecord
{
    public string Stream { get; set; } = string.Empty;
    public string FromFile { get; set; } = string.Empty;
    public string StartFromRev { get; set; } = string.Empty;
    public string EndFromRev { get; set; } = string.Empty;
    public string BaseFile { get; set; } = string.Empty;
    public string BaseRev { get; set; } = string.Empty;
    public string ResolveType { get; set; } = string.Empty;
    public string How { get; set; } = string.Empty;
}
