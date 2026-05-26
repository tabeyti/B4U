using B4U.Perforce.Records;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Result payload for the label editor dialog.
/// </summary>
public sealed class LabelEditorDialogResult
{
    public bool IsConfirmed { get; set; }
    public LabelSpecRecord Spec { get; set; } = new();
}
