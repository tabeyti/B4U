namespace B4U.Perforce.Records;

/// <summary>
/// Represents a file action from "p4 integrate -n" (preview / dry run).
/// </summary>
public sealed class IntegratePreviewRecord
{
    public string DepotFile { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string FromFile { get; set; } = string.Empty;
    public string StartFromRev { get; set; } = string.Empty;
    public string EndFromRev { get; set; } = string.Empty;
}
