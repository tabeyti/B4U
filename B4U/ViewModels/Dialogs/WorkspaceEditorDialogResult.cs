using B4U.Perforce.Records;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Result data returned from the workspace editor dialog.
/// </summary>
public class WorkspaceEditorDialogResult
{
    /// <summary>
    /// True when the dialog was confirmed.
    /// </summary>
    public bool IsConfirmed { get; set; }

    /// <summary>
    /// The workspace spec produced by the editor.
    /// </summary>
    public WorkspaceSpecRecord WorkspaceSpec { get; set; } = new();
}
