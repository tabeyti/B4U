using System;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using B4U.ViewModels.Embedded;
using Serilog;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Dialog shell for the reusable connection manager content.
/// </summary>
public partial class ConnectionManagerDialogViewModel : DialogViewModelBase
{
    /// <summary>
    /// Gets the embeddable connection manager content.
    /// </summary>
    public ConnectionManagerViewModel Content { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectionManagerDialogViewModel"/> class.
    /// </summary>
    public ConnectionManagerDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        ConnectionManagerViewModel content)
        : base(logger, notificationService)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
    }
}
