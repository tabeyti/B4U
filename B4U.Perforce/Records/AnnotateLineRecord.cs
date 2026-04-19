namespace B4U.Perforce.Records;

/// <summary>
/// Raw tagged Perforce annotate line record.
/// </summary>
public sealed class AnnotateLineRecord
{
    public string DepotFile { get; init; } = string.Empty;
    public int LineNumber { get; init; }
    public int Lower { get; init; }
    public int Upper { get; init; }
    public string Change { get; init; } = string.Empty;
    public string User { get; init; } = string.Empty;
    public long Time { get; init; }
    public string Data { get; init; } = string.Empty;
    public bool IsDeleted { get; init; }
}
