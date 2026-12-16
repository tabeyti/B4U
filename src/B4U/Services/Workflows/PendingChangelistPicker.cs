using System.Threading.Tasks;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using Serilog;

namespace B4U.Services.Workflows;

/// <summary>
/// Uses the application dialog service to choose a pending changelist.
/// </summary>
public class PendingChangelistPicker : IPendingChangelistPicker
{
    private readonly ILogger _logger;
    private readonly IDialogService _dialogService;

    /// <summary>
    /// Initializes a new instance of the <see cref="PendingChangelistPicker"/> class.
    /// </summary>
    public PendingChangelistPicker(ILogger logger, IDialogService dialogService)
    {
        _logger = logger;
        _dialogService = dialogService;
    }

    /// <inheritdoc />
    public async Task<string?> PickAsync(string title, string confirmText, string? preferredChangeId = null)
    {
        PendingChangelistPickerResult? result = await _dialogService.ShowPendingChangelistPickerAsync(
            new PendingChangelistPickerRequest
            {
                PreferredChangeId = preferredChangeId,
                ConfirmText = confirmText,
                AllowCreate = true,
                IncludeDefault = true
            });

        if (result == null)
        {
            _logger.Debug("Pending changelist picker cancelled for {Title}", title);
        }

        return result?.SelectedChangeId;
    }
}
