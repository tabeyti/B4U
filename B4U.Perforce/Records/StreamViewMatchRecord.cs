namespace B4U.Perforce.Records;

/// <summary>
/// Represents a stream returned by <c>p4 streams --viewmatch</c>.
/// </summary>
public sealed class StreamViewMatchRecord
{
    public string Stream { get; set; } = string.Empty;
    public string Parent { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
}
