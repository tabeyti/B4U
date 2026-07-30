namespace B4U.Models.MergeCopy;

/// <summary>
/// Describes the initial state for a classic branch mapping operation workspace.
/// </summary>
public sealed record MergeCopyLaunchRequest
{
    /// <summary>
    /// Gets the branch mapping to operate on.
    /// </summary>
    public required string BranchSpec { get; init; }

    /// <summary>
    /// Gets the requested operation.
    /// </summary>
    public MergeOperationType OperationType { get; init; } = MergeOperationType.Integrate;

    /// <summary>
    /// Gets a value indicating whether the branch mapping direction is reversed.
    /// </summary>
    public bool Reverse { get; init; }

    /// <summary>
    /// Gets the preferred pending changelist, or <see langword="null"/> for default.
    /// </summary>
    public string? TargetChangelist { get; init; }
}
