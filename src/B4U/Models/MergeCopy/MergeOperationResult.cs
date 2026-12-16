using System.Collections.Generic;
using B4U.Perforce.Records;

namespace B4U.Models.MergeCopy;

/// <summary>
/// Result of executing a merge/copy/integrate operation.
/// </summary>
public sealed class MergeOperationResult
{
    public bool Success { get; init; }
    public string RawOutput { get; init; } = string.Empty;
    public int FilesAffected { get; init; }
    public int FilesNeedingResolve { get; init; }
    public string? TargetChangelist { get; init; }
    public string? ErrorMessage { get; init; }
    public IReadOnlyList<IntegratePreviewRecord> PreviewFiles { get; init; } = [];

    /// <summary>
    /// True when some files need conflict resolution after the operation.
    /// </summary>
    public bool HasFilesNeedingResolve => FilesNeedingResolve > 0;

    public static MergeOperationResult Error(string message) =>
        new() { Success = false, ErrorMessage = message };
}
