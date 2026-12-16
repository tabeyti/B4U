namespace B4U.Perforce.Records;

/// <summary>
/// Represents an integration record from "p4 integrated".
/// </summary>
public sealed class IntegratedRecord
{
    public string FromFile { get; set; } = string.Empty;
    public string FromRev { get; set; } = string.Empty;
    public string ToFile { get; set; } = string.Empty;
    public string ToRev { get; set; } = string.Empty;
    public string How { get; set; } = string.Empty;
    public string Change { get; set; } = string.Empty;
}
