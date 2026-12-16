using B4U.Perforce.Records;

namespace B4U.Perforce.Models;

/// <summary>
/// Result of a submitted changelist undo preview or apply operation.
/// </summary>
public sealed class UndoResult
{
    /// <summary>
    /// Gets or sets a value indicating whether Perforce reported no blocking errors.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Gets or sets the submitted changelist being undone.
    /// </summary>
    public string SourceChangeId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the pending changelist where undo results were opened.
    /// </summary>
    public string TargetChangeId { get; set; } = "default";

    /// <summary>
    /// Gets or sets the number of file records reported by Perforce.
    /// </summary>
    public int AffectedCount { get; set; }

    /// <summary>
    /// Gets or sets the raw command output for diagnostics.
    /// </summary>
    public string RawOutput { get; set; } = string.Empty;

    /// <summary>
    /// Gets the parsed file and message records.
    /// </summary>
    public List<UndoPreviewRecord> Records { get; } = [];

    /// <summary>
    /// Gets structured issues parsed from Perforce output.
    /// </summary>
    public List<PerforceIssue> Issues { get; } = [];

    /// <summary>
    /// Gets a value indicating whether any parsed issue is an error.
    /// </summary>
    public bool HasErrors => Issues.Any(issue => issue.Severity == PerforceIssueSeverity.Error);
}
