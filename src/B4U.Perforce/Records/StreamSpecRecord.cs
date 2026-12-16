namespace B4U.Perforce.Records;

/// <summary>
/// Represents a Perforce stream form specification.
/// </summary>
public sealed class StreamSpecRecord
{
    public string Stream { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Parent { get; set; } = "none";
    public string Type { get; set; } = "mainline";
    public string Update { get; set; } = string.Empty;
    public string Access { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Options { get; set; } = "allsubmit unlocked toparent fromparent mergedown";
    public string ParentView { get; set; } = string.Empty;
    public string ChangeView { get; set; } = string.Empty;
    public string PathsText { get; set; } = "share ...";
    public string RemappedText { get; set; } = string.Empty;
    public string IgnoredText { get; set; } = string.Empty;
    public string ComponentsText { get; set; } = string.Empty;
    public string RawSpecText { get; set; } = string.Empty;
}
