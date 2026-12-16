using System;
using System.Threading.Tasks;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using B4U.ViewModels.Embedded;
using Serilog;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Dialog shell for the reusable external tools content.
/// </summary>
public partial class ExternalToolsDialogViewModel : DialogViewModelBase
{
    /// <summary>
    /// Gets the embeddable external tools content.
    /// </summary>
    public ExternalToolsViewModel Content { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalToolsDialogViewModel"/> class.
    /// </summary>
    public ExternalToolsDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        ExternalToolsViewModel content)
        : base(logger, notificationService)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
    }

    /// <inheritdoc />
    protected override async Task<bool> OnOKAsync()
    {
        if (!await Content.SaveAsync().ConfigureAwait(false))
        {
            return false;
        }

        return await base.OnOKAsync().ConfigureAwait(false);
    }
}
