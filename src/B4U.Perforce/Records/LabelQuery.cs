namespace B4U.Perforce.Records;

/// <summary>
/// Query options for <c>p4 labels</c>.
/// </summary>
public sealed class LabelQuery
{
    public string? User { get; set; }
    public bool CurrentUserOnly { get; set; }
    public string? NameFilter { get; set; }
    public string? NameFilterCaseInsensitive { get; set; }
    public int MaxResults { get; set; }
    public bool IncludeAllServers { get; set; }
    public string? ServerId { get; set; }
    public bool IncludeUnloaded { get; set; }
    public bool IncludeAutoreload { get; set; }
    public string? FileSpec { get; set; }
}

/// <summary>
/// Save options for <c>p4 label -i</c>.
/// </summary>
public sealed class LabelSaveOptions
{
    public bool Force { get; set; }
    public bool Global { get; set; }
}

/// <summary>
/// Operation options for <c>p4 tag</c>.
/// </summary>
public sealed class LabelTagOptions
{
    public bool Remove { get; set; }
    public bool Global { get; set; }
    public bool PreviewOnly { get; set; }
    public bool Unloaded { get; set; }
}

/// <summary>
/// Operation options for <c>p4 labelsync</c>.
/// </summary>
public sealed class LabelSyncOptions
{
    public bool Add { get; set; }
    public bool Delete { get; set; }
    public bool Global { get; set; }
    public bool PreviewOnly { get; set; }
    public bool Quiet { get; set; }
}
