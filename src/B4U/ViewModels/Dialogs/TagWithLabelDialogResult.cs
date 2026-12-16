namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Result payload for the Tag With Label dialog.
/// </summary>
public sealed class TagWithLabelDialogResult
{
    public bool IsConfirmed { get; set; }
    public TagWithLabelDialogAction Action { get; set; }
    public string LabelName { get; set; } = string.Empty;
    public LabelTagOperationKind Operation { get; set; }
}

public enum TagWithLabelDialogAction
{
    Apply,
    Preview
}

public enum LabelTagOperationKind
{
    TagHeadRevisions,
    TagWorkspaceRevisions,
    TagSubmittedChangelistFiles,
    TagExactRevisions,
    RemoveSelectedFilesFromLabel
}
