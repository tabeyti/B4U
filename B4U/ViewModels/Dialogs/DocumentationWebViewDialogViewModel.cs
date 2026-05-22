using System;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Dialog view model that hosts bundled documentation in a native web view.
/// </summary>
public partial class DocumentationWebViewDialogViewModel : DialogViewModelBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DocumentationWebViewDialogViewModel"/> class.
    /// </summary>
    public DocumentationWebViewDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        Uri source,
        string title)
        : base(logger, notificationService)
    {
        Source = source ?? throw new ArgumentNullException(nameof(source));
        Title = string.IsNullOrWhiteSpace(title) ? "Documentation" : title;
    }

    [Reactive] private Uri _source;
    [Reactive] private string _title;
}
