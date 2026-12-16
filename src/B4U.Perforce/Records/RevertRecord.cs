namespace B4U.Perforce.Records;

public class RevertRecord
{
    public string? Action { get; set; }
    public string? DepotFile { get; set; }
    public string? ClientFile { get; set; }
    public string? Rev { get; set; }
}
