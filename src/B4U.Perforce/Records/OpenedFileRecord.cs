namespace B4U.Perforce.Records;

public class OpenedFileRecord
{
    public string Action { get; set; } = string.Empty;
    public string Change { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public string ClientFile { get; set; } = string.Empty;
    public string DepotFile { get; set; } = string.Empty;
    public string HaveRev { get; set; } = string.Empty;
    public string Rev { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
}