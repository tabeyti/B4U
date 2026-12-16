namespace B4U.Models;

/// <summary>
/// Represents a request to display a diff in the DiffViewModel.
/// This unified model replaces fragmented AppState properties and provides
/// atomic, self-contained diff context for all diff scenarios.
/// </summary>
public sealed class DiffRequest
{
    private const string UnknownComparisonDescription = "Diff comparison";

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
    /// User-facing description that explains the source and sides of the comparison.
    /// </summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// Creates a diff request for a file in a submitted changelist.
    /// Shows the diff between the previous revision and the revision in this change.
    /// </summary>
    public static DiffRequest ForSubmittedChange(string depotFile, string changeNumber, string? description = null)
        => new()
        {
            Type = DiffRequestType.SubmittedChange,
            DepotFile = depotFile,
            ChangeNumber = changeNumber,
            Description = NormalizeDescription(
                description,
                $"{FormatFileName(depotFile)} @prev vs @{changeNumber}")
        };

    /// <summary>
    /// Creates a diff request for a pending/opened file against the depot (have) revision.
    /// </summary>
    public static DiffRequest ForPendingFile(string depotFile, string? action = null, string? description = null)
        => new()
        {
            Type = DiffRequestType.PendingFile,
            DepotFile = depotFile,
            Action = action,
            Description = NormalizeDescription(
                description,
                BuildPendingFileDescription(depotFile, action))
        };

    /// <summary>
    /// Creates a diff request for a shelved file against its base revision.
    /// Uses diff2 with @=changeId specifier.
    /// </summary>
    public static DiffRequest ForShelvedFile(string depotFile, string changeId, string? action = null, string? description = null)
        => new()
        {
            Type = DiffRequestType.PendingFile,
            DepotFile = depotFile,
            ChangeNumber = changeId,
            Action = action,
            IsShelved = true,
            Description = NormalizeDescription(
                description,
                BuildShelvedFileDescription(depotFile, changeId, action))
        };

    /// <summary>
    /// Creates a diff request comparing two explicit file specs.
    /// </summary>
    public static DiffRequest ForExplicitDiff(string leftSpec, string rightSpec, string? description = null)
        => new()
        {
            Type = DiffRequestType.Explicit,
            DepotFile = rightSpec,
            LeftSpec = leftSpec,
            RightSpec = rightSpec,
            Description = NormalizeDescription(
                description,
                $"{FormatSpecForDisplay(leftSpec)} vs {FormatSpecForDisplay(rightSpec)}")
        };

    /// <summary>
    /// Creates a diff request comparing a workspace file against an arbitrary depot or shelved spec.
    /// </summary>
    public static DiffRequest ForWorkspaceSpec(string workspaceSpec, string? description = null)
        => new()
        {
            Type = DiffRequestType.WorkspaceAgainstSpec,
            DepotFile = workspaceSpec,
            WorkspaceSpec = workspaceSpec,
            Description = NormalizeDescription(
                description,
                $"{FormatSpecForDisplay(workspaceSpec)} vs workspace")
        };

    internal static string NormalizeDescription(string? description, string? fallback)
    {
        if (!string.IsNullOrWhiteSpace(description))
        {
            return description.Trim();
        }

        return string.IsNullOrWhiteSpace(fallback)
            ? UnknownComparisonDescription
            : fallback.Trim();
    }

    private static string BuildPendingFileDescription(string depotFile, string? action)
    {
        string fileName = FormatFileName(depotFile);
        if (IsAddLikeAction(action))
        {
            return $"{fileName} empty vs workspace";
        }

        return $"{fileName} #have vs workspace";
    }

    private static string BuildShelvedFileDescription(string depotFile, string changeId, string? action)
    {
        string fileName = FormatFileName(depotFile);
        if (IsAddLikeAction(action))
        {
            return $"{fileName} empty vs shelf @={changeId}";
        }

        return $"{fileName} #base vs shelf @={changeId}";
    }

    private static string FormatFileName(string spec)
    {
        if (string.IsNullOrWhiteSpace(spec))
        {
            return "file";
        }

        string normalized = spec.Replace('\\', '/');
        int specifierIndex = normalized.IndexOfAny(['#', '@']);
        string path = specifierIndex > 0 ? normalized[..specifierIndex] : normalized;
        int lastSlash = path.LastIndexOf('/');
        return lastSlash >= 0 && lastSlash < path.Length - 1
            ? path[(lastSlash + 1)..]
            : path;
    }

    private static string FormatSpecForDisplay(string spec)
    {
        string fileName = FormatFileName(spec);
        string suffix = FormatSpecSuffix(spec);
        return string.IsNullOrWhiteSpace(suffix) ? fileName : $"{fileName}{suffix}";
    }

    private static string FormatSpecSuffix(string spec)
    {
        if (string.IsNullOrWhiteSpace(spec))
        {
            return string.Empty;
        }

        int hashIndex = spec.IndexOf('#', System.StringComparison.Ordinal);
        if (hashIndex >= 0 && hashIndex < spec.Length - 1)
        {
            return spec[hashIndex..];
        }

        int atEqualsIndex = spec.IndexOf("@=", System.StringComparison.Ordinal);
        if (atEqualsIndex >= 0 && atEqualsIndex < spec.Length - 2)
        {
            return $" shelf {spec[atEqualsIndex..]}";
        }

        int atIndex = spec.IndexOf('@', System.StringComparison.Ordinal);
        if (atIndex >= 0 && atIndex < spec.Length - 1)
        {
            return spec[atIndex..];
        }

        return string.Empty;
    }

    private static bool IsAddLikeAction(string? action)
    {
        return string.Equals(action, "add", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "branch", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "move/add", System.StringComparison.OrdinalIgnoreCase);
    }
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
