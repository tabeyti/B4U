namespace B4U.Models.MergeCopy;

/// <summary>
/// Describes the initial state for a merge or copy operation workspace.
/// </summary>
public sealed record MergeCopyLaunchRequest
{
    /// <summary>
    /// Gets the optional branch mapping to operate on.
    /// </summary>
    public string? BranchSpec { get; init; }

    /// <summary>
    /// Gets the optional source depot path or file specification.
    /// </summary>
    public string? SourcePath { get; init; }

    /// <summary>
    /// Gets the optional target depot path or file specification.
    /// </summary>
    public string? TargetPath { get; init; }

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
