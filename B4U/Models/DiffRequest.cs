namespace B4U.Models;

/// <summary>
/// Represents a request to display a diff in the DiffViewModel.
/// This unified model replaces fragmented AppState properties and provides
/// atomic, self-contained diff context for all diff scenarios.
/// </summary>
public sealed class DiffRequest
{
    /// <summary>
    /// The type of diff to perform.
    /// </summary>
    public DiffRequestType Type { get; init; }

    /// <summary>
    /// The depot file path for the diff.
    /// </summary>
    public required string DepotFile { get; init; }

    /// <summary>
    /// For submitted change diffs: the change number to diff against.
    /// </summary>
    public string? ChangeNumber { get; init; }

    /// <summary>
    /// For explicit two-file diffs: the left file spec.
    /// </summary>
    public string? LeftSpec { get; init; }

    /// <summary>
    /// For explicit two-file diffs: the right file spec.
    /// </summary>
    public string? RightSpec { get; init; }

    /// <summary>
    /// For workspace-spec diffs: the depot or shelved spec to diff against the workspace file.
    /// </summary>
    public string? WorkspaceSpec { get; init; }

    /// <summary>
    /// For pending files: the action being performed (add, edit, delete, etc.).
    /// Used to handle special cases like newly added files that have no depot revision.
    /// </summary>
    public string? Action { get; init; }

    /// <summary>
    /// Whether this is a shelved file (requires @=changeId specifier for diff2).
    /// </summary>
    public bool IsShelved { get; init; }

    /// <summary>
    /// Creates a diff request for a file in a submitted changelist.
    /// Shows the diff between the previous revision and the revision in this change.
    /// </summary>
    public static DiffRequest ForSubmittedChange(string depotFile, string changeNumber)
        => new()
        {
            Type = DiffRequestType.SubmittedChange,
            DepotFile = depotFile,
            ChangeNumber = changeNumber
        };

    /// <summary>
    /// Creates a diff request for a pending/opened file against the depot (have) revision.
    /// </summary>
    public static DiffRequest ForPendingFile(string depotFile, string? action = null)
        => new()
        {
            Type = DiffRequestType.PendingFile,
            DepotFile = depotFile,
            Action = action
        };

    /// <summary>
    /// Creates a diff request for a shelved file against its base revision.
    /// Uses diff2 with @=changeId specifier.
    /// </summary>
    public static DiffRequest ForShelvedFile(string depotFile, string changeId, string? action = null)
        => new()
        {
            Type = DiffRequestType.PendingFile,
            DepotFile = depotFile,
            ChangeNumber = changeId,
            Action = action,
            IsShelved = true
        };

    /// <summary>
    /// Creates a diff request comparing two explicit file specs.
    /// </summary>
    public static DiffRequest ForExplicitDiff(string leftSpec, string rightSpec)
        => new()
        {
            Type = DiffRequestType.Explicit,
            DepotFile = rightSpec,
            LeftSpec = leftSpec,
            RightSpec = rightSpec
        };

    /// <summary>
    /// Creates a diff request comparing a workspace file against an arbitrary depot or shelved spec.
    /// </summary>
    public static DiffRequest ForWorkspaceSpec(string workspaceSpec)
        => new()
        {
            Type = DiffRequestType.WorkspaceAgainstSpec,
            DepotFile = workspaceSpec,
            WorkspaceSpec = workspaceSpec
        };
}

/// <summary>
/// The type of diff operation to perform.
/// </summary>
public enum DiffRequestType
{
    /// <summary>
    /// Diff a file within a submitted changelist (shows change vs previous revision).
    /// </summary>
    SubmittedChange,

    /// <summary>
    /// Diff a pending/opened file against the depot (have) revision.
    /// </summary>
    PendingFile,

    /// <summary>
    /// Explicit two-file diff with specified left and right specs.
    /// </summary>
    Explicit,

    /// <summary>
    /// Diff the local workspace file against an arbitrary depot or shelved spec.
    /// </summary>
    WorkspaceAgainstSpec
}
