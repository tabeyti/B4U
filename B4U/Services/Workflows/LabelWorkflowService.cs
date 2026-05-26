using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using Serilog;
using System;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Workflows;

/// <summary>
/// Handles create/edit/clone/delete label workflows.
/// </summary>
public sealed class LabelWorkflowService : ILabelWorkflowService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly IDialogService _dialogService;
    private readonly INotificationService _notificationService;
    private readonly ConnectionManager _connectionManager;

    public LabelWorkflowService(
        ILogger logger,
        PerforceService perforceService,
        IDialogService dialogService,
        INotificationService notificationService,
        ConnectionManager connectionManager)
    {
        _logger = logger;
        _perforceService = perforceService;
        _dialogService = dialogService;
        _notificationService = notificationService;
        _connectionManager = connectionManager;
    }

    public async Task<bool> CreateLabelAsync()
    {
        LabelEditorDialogResult? dialogResult = await _dialogService.ShowCreateLabelEditorDialogAsync(GetCurrentUser());
        if (dialogResult is null || !dialogResult.IsConfirmed)
        {
            return false;
        }

        return await SaveLabelSpecAsync(dialogResult.Spec);
    }

    public async Task<bool> EditLabelAsync(string labelName)
    {
        if (string.IsNullOrWhiteSpace(labelName))
        {
            return false;
        }

        LabelSpecRecord? existingSpec = await _perforceService.GetLabelSpecAsync(labelName);
        if (existingSpec is null)
        {
            await _notificationService.NotifyWarning($"Unable to load label '{labelName}'.");
            return false;
        }

        LabelEditorDialogResult? dialogResult = await _dialogService.ShowEditLabelEditorDialogAsync(existingSpec, GetCurrentUser());
        if (dialogResult is null || !dialogResult.IsConfirmed)
        {
            return false;
        }

        return await SaveLabelSpecAsync(dialogResult.Spec);
    }

    public async Task<bool> CloneLabelAsync(string labelName)
    {
        if (string.IsNullOrWhiteSpace(labelName))
        {
            return false;
        }

        LabelSpecRecord? existingSpec = await _perforceService.GetLabelSpecAsync(labelName);
        if (existingSpec is null)
        {
            await _notificationService.NotifyWarning($"Unable to load label '{labelName}'.");
            return false;
        }

        LabelEditorDialogResult? dialogResult = await _dialogService.ShowCloneLabelEditorDialogAsync(existingSpec, GetCurrentUser());
        if (dialogResult is null || !dialogResult.IsConfirmed)
        {
            return false;
        }

        return await SaveLabelSpecAsync(dialogResult.Spec);
    }

    public async Task<bool> DeleteLabelAsync(LabelRecord label)
    {
        if (string.IsNullOrWhiteSpace(label.Label))
        {
            return false;
        }

        string title = "Delete Label";
        bool confirmed = await _dialogService.ShowConfirmationAsync(
            $"Delete label '{label.Label}'?",
            title,
            MessageBoxIcon.Warning);
        if (!confirmed)
        {
            return false;
        }

        bool force = false;
        if (label.IsLocked)
        {
            force = await _dialogService.ShowConfirmationAsync(
                $"Label '{label.Label}' is locked. Force delete this label?",
                "Locked Label",
                MessageBoxIcon.Warning);
            if (!force)
            {
                return false;
            }
        }

        LabelOperationResult result = await _perforceService.DeleteLabelAsync(label.Label, force: force, global: false);
        if (!result.Success)
        {
            await _notificationService.NotifyWarning(
                string.IsNullOrWhiteSpace(result.Message)
                    ? $"Failed to delete label '{label.Label}'."
                    : result.Message,
                "Delete Label");
            return false;
        }

        await _notificationService.NotifySuccess($"Deleted label '{label.Label}'.", "Delete Label");
        return true;
    }

    private async Task<bool> SaveLabelSpecAsync(LabelSpecRecord spec)
    {
        try
        {
            LabelOperationResult result = await _perforceService.SaveLabelSpecAsync(spec);
            if (!result.Success)
            {
                await _notificationService.NotifyWarning(
                    string.IsNullOrWhiteSpace(result.Message)
                        ? $"Failed to save label '{spec.Label}'."
                        : result.Message,
                    "Save Label");
                return false;
            }

            await _notificationService.NotifySuccess($"Saved label '{spec.Label}'.", "Save Label");
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to save label spec for {Label}", spec.Label);
            await _notificationService.NotifyError(ex, "Failed to save label");
            return false;
        }
    }

    private string GetCurrentUser() => _connectionManager.ActiveConnection?.User ?? string.Empty;
}
