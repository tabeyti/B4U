using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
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
    private readonly ISyncWorkflowService _syncWorkflowService;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly IDiffCoordinatorService _diffCoordinatorService;

    public LabelWorkflowService(
        ILogger logger,
        PerforceService perforceService,
        IDialogService dialogService,
        INotificationService notificationService,
        ConnectionManager connectionManager,
        ISyncWorkflowService syncWorkflowService,
        IToolNavigationService toolNavigationService,
        IDiffCoordinatorService diffCoordinatorService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _dialogService = dialogService;
        _notificationService = notificationService;
        _connectionManager = connectionManager;
        _syncWorkflowService = syncWorkflowService;
        _toolNavigationService = toolNavigationService;
        _diffCoordinatorService = diffCoordinatorService;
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

    public async Task<bool> TagWithLabelAsync(LabelTagSource source)
    {
        if (source.FileSpecs.Count == 0)
        {
            await _notificationService.NotifyWarning("No file specs available for label tagging.", "Tag with Label");
            return false;
        }

        IReadOnlyList<LabelRecord> labels = await _perforceService.LabelsAsync(new LabelQuery { MaxResults = 200 });
        string previewOutput = string.Empty;

        while (true)
        {
            var request = new TagWithLabelDialogRequest
            {
                SourceDescription = source.SourceDescription,
                FileSpecs = source.FileSpecs,
                Labels = labels,
                AllowedOperations = source.AllowedOperations,
                DefaultOperation = source.DefaultOperation,
                PreviewOutput = previewOutput
            };

            TagWithLabelDialogResult? dialogResult = await _dialogService.ShowTagWithLabelDialogAsync(request);
            if (dialogResult is null || !dialogResult.IsConfirmed)
            {
                return false;
            }

            bool previewOnly = dialogResult.Action == TagWithLabelDialogAction.Preview;
            LabelOperationResult validationResult = ValidateLabelOperation(labels, dialogResult.LabelName, dialogResult.Operation);
            if (!validationResult.Success)
            {
                if (previewOnly)
                {
                    previewOutput = validationResult.Message;
                    await _notificationService.NotifyWarning(validationResult.Message, "Tag with Label");
                    continue;
                }

                await _notificationService.NotifyWarning(validationResult.Message, "Tag with Label");
                return false;
            }

            LabelOperationResult result;
            try
            {
                result = await ExecuteTagOperationAsync(
                    dialogResult.LabelName,
                    source.FileSpecs,
                    dialogResult.Operation,
                    previewOnly);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Tag with label operation failed for {LabelName}", dialogResult.LabelName);
                result = new LabelOperationResult
                {
                    Success = false,
                    Message = string.IsNullOrWhiteSpace(ex.Message) ? "Tag operation failed." : ex.Message
                };
            }

            if (previewOnly)
            {
                previewOutput = result.Success
                    ? (string.IsNullOrWhiteSpace(result.Message) ? "Preview completed with no output." : result.Message)
                    : $"Preview failed: {result.Message}";
                if (!result.Success)
                {
                    await _notificationService.NotifyWarning(result.Message, "Tag with Label");
                }
                continue;
            }

            if (!result.Success)
            {
                await _notificationService.NotifyWarning(
                    string.IsNullOrWhiteSpace(result.Message) ? "Tag operation failed." : result.Message,
                    "Tag with Label");
                return false;
            }

            await _notificationService.NotifySuccess("Label operation completed.", "Tag with Label");
            return true;
        }
    }

    public async Task<bool> SyncToLabelAsync(string labelName, IReadOnlyList<string>? selectedDepotPaths = null)
    {
        if (string.IsNullOrWhiteSpace(labelName))
        {
            return false;
        }

        IReadOnlyList<string> candidatePaths = selectedDepotPaths?.Where(path => !string.IsNullOrWhiteSpace(path)).ToList()
            ?? [];
        if (candidatePaths.Count > 0)
        {
            await _syncWorkflowService.ShowGetRevisionDialogAsync(candidatePaths, isFromHistory: false, historyChangeId: labelName);
            return true;
        }

        bool recreateWorkspace = await _dialogService.ShowConfirmationAsync(
            $"Recreate workspace exactly from label '{labelName}'? This may remove workspace files not tagged in the label.",
            "Sync to Label",
            MessageBoxIcon.Warning);
        if (!recreateWorkspace)
        {
            return false;
        }

        await _syncWorkflowService.SyncToRevisionAsync([$"@{labelName}"]);
        await _notificationService.NotifyInfo(
            $"Workspace sync to label '{labelName}' started. Review Command Log for details.",
            "Sync to Label");
        return true;
    }

    public Task ShowLabelFileInNavigatorAsync(FilesFileRecord file) =>
        string.IsNullOrWhiteSpace(file.DepotFile)
            ? Task.CompletedTask
            : _toolNavigationService.ShowInNavigatorAsync(file.DepotFile);

    public Task ShowLabelFileInHistoryAsync(FilesFileRecord file) =>
        string.IsNullOrWhiteSpace(file.DepotFile)
            ? Task.CompletedTask
            : _toolNavigationService.ShowInHistoryAsync(file.DepotFile);

    public Task DiffLabelFileAgainstWorkspaceAsync(FilesFileRecord file)
    {
        if (string.IsNullOrWhiteSpace(file.DepotFile) || string.IsNullOrWhiteSpace(file.Rev))
        {
            return Task.CompletedTask;
        }

        return _diffCoordinatorService.ShowWorkspaceDiffAgainstSpecAsync($"{file.DepotFile}#{file.Rev}");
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

    private Task<LabelOperationResult> ExecuteTagOperationAsync(
        string labelName,
        IReadOnlyList<string> fileSpecs,
        LabelTagOperationKind operation,
        bool previewOnly)
    {
        return operation switch
        {
            LabelTagOperationKind.TagWorkspaceRevisions => _perforceService.SyncLabelFromWorkspaceAsync(
                labelName,
                fileSpecs,
                new LabelSyncOptions { PreviewOnly = previewOnly }),
            LabelTagOperationKind.RemoveSelectedFilesFromLabel => _perforceService.TagFilesWithLabelAsync(
                labelName,
                fileSpecs,
                new LabelTagOptions { Remove = true, PreviewOnly = previewOnly }),
            _ => _perforceService.TagFilesWithLabelAsync(
                labelName,
                fileSpecs,
                new LabelTagOptions { PreviewOnly = previewOnly })
        };
    }

    private static LabelOperationResult ValidateLabelOperation(
        IReadOnlyList<LabelRecord> labels,
        string labelName,
        LabelTagOperationKind operation)
    {
        LabelRecord? selectedLabel = labels.FirstOrDefault(label =>
            string.Equals(label.Label, labelName, StringComparison.OrdinalIgnoreCase));
        if (selectedLabel is null)
        {
            return new LabelOperationResult { Success = true };
        }

        if (selectedLabel.IsAutomatic)
        {
            return new LabelOperationResult
            {
                Success = false,
                Message = $"Label '{selectedLabel.Label}' is automatic (Revision is set). Clear Revision to use tag/labelsync."
            };
        }

        return new LabelOperationResult { Success = true };
    }
}
