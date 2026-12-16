namespace B4U.Perforce.Records;

/// <summary>
/// Represents a Perforce depot form specification.
/// </summary>
public sealed class DepotSpecRecord
{
    public string Depot { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Type { get; set; } = "stream";
    public string Map { get; set; } = string.Empty;
    public string StreamDepth { get; set; } = "1";
}
