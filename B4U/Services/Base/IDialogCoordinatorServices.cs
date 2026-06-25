using B4U.Configuration;
using B4U.Models;
using B4U.Models.Onboarding;
using B4U.Perforce.Records;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Tools;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Base;

/// <summary>
/// Coordinates generic and application-structure dialogs.
/// </summary>
public interface ICommonDialogCoordinator
{
    Task<bool> ShowConfirmationAsync(string message, string title = "Confirm", MessageBoxIcon icon = MessageBoxIcon.None);

    Task ShowMessageAsync(string message, string title = "Information");

    Task<string?> ShowInputAsync(string prompt, string title = "Input", string? defaultValue = null);

    Task<ChangeGroupDialogResult?> ShowCreateChangeGroupDialogAsync(Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null);

    Task<ChangeGroupDialogResult?> ShowEditChangeGroupDialogAsync(
        string groupId,
        string groupName,
        string description,
        string borderColor,
        Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null);

    Task<LayoutEditorDialogResult?> ShowCreateLayoutDialogAsync(Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null);

    Task<LayoutEditorDialogResult?> ShowEditLayoutDialogAsync(
        LayoutDefinition layout,
        Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null);

    Task<HistoryToolSettings?> ShowHistoryToolSettingsDialogAsync(HistoryToolSettings currentSettings);

    Task ShowProgressQueueDialogAsync(ProgressQueueViewModel progressQueueViewModel);
}

/// <summary>
/// Coordinates the application settings dialog.
/// </summary>
public interface ISettingsDialogCoordinator
{
    Task<bool> ShowSettingsDialogAsync();
}

/// <summary>
/// Coordinates connection-management dialogs.
/// </summary>
public interface IConnectionDialogCoordinator
{
    Task ShowConnectionManagerDialogAsync();
}

/// <summary>
/// Coordinates external-tool dialogs.
/// </summary>
public interface IExternalToolsDialogCoordinator
{
    Task<bool> ShowExternalToolsDialogAsync();
}

/// <summary>
/// Coordinates icon customization dialogs.
/// </summary>
public interface IIconEditorDialogCoordinator
{
    Task ShowIconEditorDialogAsync();
}

/// <summary>
/// Coordinates onboarding dialogs.
/// </summary>
public interface IOnboardingDialogCoordinator
{
    Task<OnboardingCompletionResult?> ShowOnboardingDialogAsync(bool isStartup, int initialStepIndex = 0);
}

/// <summary>
/// Coordinates Perforce-domain workflow dialogs.
/// </summary>
public interface IPerforceWorkflowDialogCoordinator
{
    Task<bool> ShowWorkspaceDetailsDialogAsync(WorkspaceSpecRecord workspaceSpec);

    Task<WorkspaceEditorDialogResult?> ShowCreateWorkspaceDialogAsync(string defaultOwner, string defaultHost);

    Task<WorkspaceEditorDialogResult?> ShowEditWorkspaceDialogAsync(WorkspaceSpecRecord workspaceSpec);

    Task<StreamSpecRecord?> ShowStreamSpecDialogAsync(StreamSpecRecord spec, StreamSpecDialogMode mode);

    Task<LabelEditorDialogResult?> ShowCreateLabelEditorDialogAsync(string currentUser);

    Task<LabelEditorDialogResult?> ShowEditLabelEditorDialogAsync(LabelSpecRecord spec, string currentUser);

    Task<LabelEditorDialogResult?> ShowCloneLabelEditorDialogAsync(LabelSpecRecord sourceSpec, string currentUser);

    Task<TagWithLabelDialogResult?> ShowTagWithLabelDialogAsync(TagWithLabelDialogRequest request);

    Task<SubmitConfirmationDialogResult?> ShowSubmitConfirmationDialogAsync(SubmitConfirmationRequest request);

    Task<GetRevisionDialogResult?> ShowGetRevisionDialogAsync(
        IReadOnlyList<string> paths,
        bool isFromHistory = false,
        string? historyChangeId = null);

    Task<ReconcileDialogResult?> ShowReconcileDialogAsync(
        IReadOnlyList<string> localPaths,
        string? preferredChangeId = null);

    Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(
        ChangeRecord sourceChange,
        string? preferredChangeId = null);

    Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(
        FileHistoryRowViewModel sourceFile,
        string? preferredChangeId = null);

    Task<PendingChangelistPickerResult?> ShowPendingChangelistPickerAsync(PendingChangelistPickerRequest request);
}

/// <summary>
/// Coordinates Swarm review dialogs.
/// </summary>
public interface IReviewDialogCoordinator
{
    Task<CreateReviewDialogResult?> ShowCreateReviewDialogAsync(string changeId, string description, string workspace);

    Task<ApproveReviewDialogResult?> ShowApproveReviewDialogAsync(int reviewId);
}
