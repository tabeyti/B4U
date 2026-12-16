namespace B4U.Perforce.Records;

/// <summary>
/// Represents stream integration status from "p4 istat".
/// </summary>
public sealed class IstatRecord
{
    public string Stream { get; set; } = string.Empty;
    public string Parent { get; set; } = string.Empty;
    public string ParentType { get; set; } = string.Empty;

    // These fields are present (empty string value) when the action is available,
    // and absent (null) when not. Use the computed bool properties for convenience.
    public string? ToParentMergeStatus { get; set; }
    public string? ToParentCopyStatus { get; set; }
    public string? FromParentMergeStatus { get; set; }
    public string? FromParentCopyStatus { get; set; }
    public string? FirmerThanParent { get; set; }
    public string? ChangeFlowsToParent { get; set; }
    public string? ChangeFlowsFromParent { get; set; }
    public string? ResolveStatus { get; set; }

    /// <summary>
    /// True when changes can be merged to the parent stream.
    /// </summary>
    public bool CanMergeToParent => ToParentMergeStatus is not null;

    /// <summary>
    /// True when changes can be copied to the parent stream.
    /// </summary>
    public bool CanCopyToParent => ToParentCopyStatus is not null;

    /// <summary>
    /// True when changes from the parent stream can be merged down.
    /// </summary>
    public bool CanMergeFromParent => FromParentMergeStatus is not null;

    /// <summary>
    /// True when changes from the parent stream can be copied down.
    /// </summary>
    public bool CanCopyFromParent => FromParentCopyStatus is not null;

    /// <summary>
    /// True when this stream is firmer (more stable) than its parent.
    /// </summary>
    public bool IsFirmerThanParent => FirmerThanParent is not null;
}
