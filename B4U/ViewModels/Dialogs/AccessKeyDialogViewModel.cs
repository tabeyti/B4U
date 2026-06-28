using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Dialog view model for entering a B4U access key.
/// </summary>
public partial class AccessKeyDialogViewModel : DialogViewModelBase
{
    private readonly IAccessKeyService _accessKeyService;

    [Reactive]
    private string _accessKey = string.Empty;

    [Reactive]
    private string _validationMessage = string.Empty;

    [Reactive]
    private bool _hasValidationMessage;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccessKeyDialogViewModel"/> class.
    /// </summary>
    public AccessKeyDialogViewModel(
        IAccessKeyService accessKeyService,
        ILogger logger,
        INotificationService notificationService)
        : base(logger, notificationService)
    {
        _accessKeyService = accessKeyService ?? throw new ArgumentNullException(nameof(accessKeyService));
    }

    /// <inheritdoc />
    protected override Task<bool> ValidateAsync()
    {
        AccessKeyValidationResult result = _accessKeyService.AcceptAccessKey(AccessKey);
        ValidationMessage = result.IsValid ? string.Empty : result.Message;
        HasValidationMessage = !string.IsNullOrWhiteSpace(ValidationMessage);
        return Task.FromResult(result.IsValid);
    }
}
