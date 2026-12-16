using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using B4U.ViewModels.Embedded;
using Serilog;
using System;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Dialog shell for the reusable workspace editor content.
/// </summary>
public partial class WorkspaceEditorDialogViewModel : DialogViewModelBase
{
    /// <summary>
    /// Gets the embeddable workspace editor content.
    /// </summary>
    public WorkspaceEditorViewModel Content { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkspaceEditorDialogViewModel"/> class.
    /// </summary>
    public WorkspaceEditorDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        WorkspaceEditorViewModel content)
        : base(logger, notificationService)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
    }

    /// <summary>
    /// Creates a dialog result from the current content state.
    /// </summary>
    public WorkspaceEditorDialogResult BuildResult()
    {
        return new WorkspaceEditorDialogResult
        {
            IsConfirmed = DialogResult == true,
            WorkspaceSpec = Content.BuildSpec()
        };
    }

    /// <inheritdoc />
    protected override async Task<bool> OnOKAsync()
    {
        if (!await Content.ValidateAsync(_notificationService).ConfigureAwait(false))
        {
            return false;
        }

        return await base.OnOKAsync().ConfigureAwait(false);
    }
}
