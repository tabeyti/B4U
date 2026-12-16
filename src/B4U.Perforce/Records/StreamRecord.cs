namespace B4U.Perforce.Records;

/// <summary>
/// Represents a Perforce stream summary record from "p4 streams".
/// </summary>
public sealed class StreamRecord
{
    public string Stream { get; set; } = string.Empty;
    public string Parent { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Options { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Update { get; set; } = string.Empty;
    public string Access { get; set; } = string.Empty;
    public string ParentView { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;

    /// <summary>
    /// True when this stream matches the current workspace stream.
    /// </summary>
    public bool IsCurrentWorkspaceStream { get; set; }
}
