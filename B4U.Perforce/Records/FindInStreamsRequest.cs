namespace B4U.Perforce.Records;

/// <summary>
/// Request options for finding streams whose view maps one or more files.
/// </summary>
public sealed class FindInStreamsRequest
{
    public IReadOnlyList<string> Files { get; set; } = [];
    public IReadOnlyList<string> StreamPathSpecs { get; set; } = [];
    public bool IncludeDeleted { get; set; }
    public bool IncludeUnloadedTaskStreams { get; set; }
}
