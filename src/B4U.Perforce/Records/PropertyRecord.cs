namespace B4U.Perforce.Records;

/// <summary>
/// Tagged output record for <c>p4 property</c>.
/// </summary>
public class PropertyRecord
{
    public string? Name { get; set; }
    public string? Value { get; set; }
    public string? User { get; set; }
    public string? Group { get; set; }
    public string? Host { get; set; }
    public string? Program { get; set; }
}
