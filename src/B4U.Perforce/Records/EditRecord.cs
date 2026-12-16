namespace B4U.Perforce.Records;

/// <summary>
/// Result row returned by <c>p4 edit</c>.
/// </summary>
public class EditRecord
{
    public string? Action { get; set; }
    public string? Change { get; set; }
    public string? ClientFile { get; set; }
    public string? DepotFile { get; set; }
    public string? Rev { get; set; }
    public string? Type { get; set; }
}
