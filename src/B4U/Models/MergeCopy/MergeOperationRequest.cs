namespace B4U.Models.MergeCopy;

/// <summary>
/// Describes a merge/copy/integrate operation to execute.
/// </summary>
public sealed class MergeOperationRequest
{
    public MergeOperationType Type { get; init; }
    public string? BranchSpec { get; init; }
    public string? FromPath { get; init; }
    public string? ToPath { get; init; }
    public string? TargetChangelist { get; init; }
    public bool Reverse { get; init; }
    public bool PreviewOnly { get; init; }
}
