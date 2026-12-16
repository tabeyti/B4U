namespace B4U.Perforce.Records;

/// <summary>
/// Represents a Perforce branch spec form from "p4 branch -o".
/// </summary>
public sealed class BranchSpecRecord
{
    public string Branch { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Options { get; set; } = string.Empty;
    public string ViewText { get; set; } = string.Empty;
    public string Update { get; set; } = string.Empty;
    public string Access { get; set; } = string.Empty;

    /// <summary>
    /// True when the branch spec has the "locked" option set.
    /// </summary>
    public bool IsLocked =>
        Options.Contains("locked", StringComparison.OrdinalIgnoreCase)
        && !Options.Contains("unlocked", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Parsed view mappings from the ViewText field.
    /// </summary>
    public IReadOnlyList<BranchViewMapping> ViewMappings => BranchViewMapping.ParseViewText(ViewText);
}
