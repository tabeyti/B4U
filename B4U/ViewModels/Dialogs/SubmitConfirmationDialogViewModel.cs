using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Confirmation view model for submitting a numbered pending changelist.
/// </summary>
public partial class SubmitConfirmationDialogViewModel : DialogViewModelBase
{
    [Reactive] private string _changeId = string.Empty;
    [Reactive] private string _description = string.Empty;
    [Reactive] private string _workspace = string.Empty;
    [Reactive] private int _openedFileCount;

    public SubmitConfirmationDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        SubmitConfirmationRequest request)
        : base(logger, notificationService)
    {
        ChangeId = request.ChangeId;
        Description = string.IsNullOrWhiteSpace(request.Description)
            ? "(no description)"
            : request.Description.Trim();
        Workspace = request.Workspace;
        OpenedFileCount = request.OpenedFileCount;
    }
}

/// <summary>
/// Data required to confirm a submit operation.
/// </summary>
public sealed class SubmitConfirmationRequest
{
    /// <summary>
    /// Numbered changelist to submit.
    /// </summary>
    public string ChangeId { get; init; } = string.Empty;

    /// <summary>
    /// Changelist description shown for confirmation.
    /// </summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// Workspace owning the changelist.
    /// </summary>
    public string Workspace { get; init; } = string.Empty;

    /// <summary>
    /// Opened file count in the changelist.
    /// </summary>
    public int OpenedFileCount { get; init; }
}

/// <summary>
/// Result from the submit confirmation dialog.
/// </summary>
public sealed class SubmitConfirmationDialogResult
{
    /// <summary>
    /// True when the user confirmed the submit.
    /// </summary>
    public bool Confirmed { get; init; }
}
