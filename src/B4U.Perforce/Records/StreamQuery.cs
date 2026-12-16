namespace B4U.Perforce.Records;

/// <summary>
/// Query options for <c>p4 streams</c>.
/// </summary>
public sealed class StreamQuery
{
    public string? PathSpec { get; set; }
    public bool IncludeDeleted { get; set; }
    public bool IncludeUnloadedTaskStreams { get; set; }
    public int MaxResults { get; set; }
    public string? Filter { get; set; }
    public string? Fields { get; set; }
}
