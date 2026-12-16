namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Result payload for tool settings dialogs.
/// </summary>
public sealed class ToolSettingsDialogResult
{
    public bool IsConfirmed { get; init; }
    public bool BindToSubmittedInstance { get; init; }
    public int MaxResults { get; init; }
}
