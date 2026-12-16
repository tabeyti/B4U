namespace B4U.Perforce.Records;

/// <summary>
/// Represents one file or message returned by a <c>p4 undo</c> preview or apply command.
/// </summary>
public sealed class UndoPreviewRecord
{
    /// <summary>
    /// Gets or sets the depot file affected by the undo operation.
    /// </summary>
    public string DepotFile { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the revision or revision spec reported by Perforce.
    /// </summary>
    public string Revision { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the pending action that undo would open or has opened.
    /// </summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the Perforce file type when it is available.
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets an informational, warning, or error message associated with the row.
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the issue severity for message rows.
    /// </summary>
    public string Severity { get; set; } = "Info";
}
