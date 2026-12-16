namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Result from the approve review dialog.
/// </summary>
public sealed record ApproveReviewDialogResult(bool Confirmed, string? Message);
