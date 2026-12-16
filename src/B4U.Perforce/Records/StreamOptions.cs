namespace B4U.Perforce.Records;

public enum StreamGraphHintScope
{
    FilesAndSpec,
    FilesOnly,
    SpecOnly
}

public enum StreamResolveMode
{
    Safe,
    AutoMerge,
    ForceTextMerge,
    AcceptTheirs,
    AcceptYours
}

public sealed class StreamLogOptions
{
    public string? Change { get; set; }
    public bool IncludeInherited { get; set; }
    public bool ContentHistory { get; set; }
    public bool IncludeTime { get; set; } = true;
    public bool FullDescriptions { get; set; } = true;
    public int MaxResults { get; set; }
}

public sealed class StreamMergeCopyRequest
{
    public string Stream { get; set; } = string.Empty;
    public string? SourceStream { get; set; }
    public string? Parent { get; set; }
    public string? ChangeId { get; set; }
    public StreamGraphHintScope Scope { get; set; } = StreamGraphHintScope.FilesAndSpec;
    public bool Reverse { get; set; }
    public bool Preview { get; set; }
    public bool Force { get; set; }
}

public sealed class StreamSwitchRequest
{
    public string Stream { get; set; } = string.Empty;
    public string? Change { get; set; }
    public bool ReopenFiles { get; set; }
    public bool NoSync { get; set; }
    public bool AllowUnrelated { get; set; }
    public string? ResolveFlag { get; set; }
}
