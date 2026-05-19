using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using B4U.ViewModels.Embedded;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Dialog shell for the reusable workspace details content.
/// </summary>
public partial class WorkspaceDetailsDialogViewModel : DialogViewModelBase
{
    /// <summary>
    /// Gets the embeddable workspace details content.
    /// </summary>
    public WorkspaceDetailsViewModel Content { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkspaceDetailsDialogViewModel"/> class.
    /// </summary>
    public WorkspaceDetailsDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        WorkspaceSpecRecord spec)
        : base(logger, notificationService)
    {
        Content = new WorkspaceDetailsViewModel(spec ?? throw new ArgumentNullException(nameof(spec)));
    }

    [ReactiveCommand]
    private void Edit()
    {
        Content.EditRequested = true;
        DialogResult = true;
        Close();
    }
}
