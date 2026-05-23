namespace B4U.Perforce.Records;

/// <summary>
/// Represents a full Perforce label spec form.
/// </summary>
public sealed class LabelSpecRecord
{
    public string Label { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Options { get; set; } = string.Empty;
    public string Revision { get; set; } = string.Empty;
    public string ServerId { get; set; } = string.Empty;
    public string Update { get; set; } = string.Empty;
    public string Access { get; set; } = string.Empty;
    public string ViewText { get; set; } = string.Empty;
    public string RawText { get; set; } = string.Empty;
}
