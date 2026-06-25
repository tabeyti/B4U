using Avalonia.Controls;
using B4U.Configuration;
using B4U.Models;
using B4U.Models.Onboarding;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Tools;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Dialogs;

/// <summary>
/// Preserves the application-wide dialog facade while feature families live in focused coordinators.
/// </summary>
public sealed class DialogFacade : IDialogService
{
    private readonly IDialogHost _host;
    private readonly ICommonDialogCoordinator _commonDialogs;
    private readonly ISettingsDialogCoordinator _settingsDialogs;
    private readonly IConnectionDialogCoordinator _connectionDialogs;
    private readonly IExternalToolsDialogCoordinator _externalToolsDialogs;
    private readonly IIconEditorDialogCoordinator _iconEditorDialogs;
    private readonly IOnboardingDialogCoordinator _onboardingDialogs;
    private readonly IPerforceWorkflowDialogCoordinator _perforceWorkflowDialogs;
    private readonly IReviewDialogCoordinator _reviewDialogs;

    public DialogFacade(
        IDialogHost host,
        ICommonDialogCoordinator commonDialogs,
        ISettingsDialogCoordinator settingsDialogs,
        IConnectionDialogCoordinator connectionDialogs,
        IExternalToolsDialogCoordinator externalToolsDialogs,
        IIconEditorDialogCoordinator iconEditorDialogs,
        IOnboardingDialogCoordinator onboardingDialogs,
        IPerforceWorkflowDialogCoordinator perforceWorkflowDialogs,
        IReviewDialogCoordinator reviewDialogs)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _commonDialogs = commonDialogs ?? throw new ArgumentNullException(nameof(commonDialogs));
        _settingsDialogs = settingsDialogs ?? throw new ArgumentNullException(nameof(settingsDialogs));
        _connectionDialogs = connectionDialogs ?? throw new ArgumentNullException(nameof(connectionDialogs));
        _externalToolsDialogs = externalToolsDialogs ?? throw new ArgumentNullException(nameof(externalToolsDialogs));
        _iconEditorDialogs = iconEditorDialogs ?? throw new ArgumentNullException(nameof(iconEditorDialogs));
        _onboardingDialogs = onboardingDialogs ?? throw new ArgumentNullException(nameof(onboardingDialogs));
        _perforceWorkflowDialogs = perforceWorkflowDialogs ?? throw new ArgumentNullException(nameof(perforceWorkflowDialogs));
        _reviewDialogs = reviewDialogs ?? throw new ArgumentNullException(nameof(reviewDialogs));
    }

    public Task ShowModalAsync<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class =>
        _host.ShowModalAsync<TView, TViewModel>(viewModel, options);

    public Task<TResult?> ShowModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, DialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class =>
        _host.ShowModalAsync<TView, TViewModel, TResult>(viewModel, options);

    public void Show<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class =>
        _host.Show<TView, TViewModel>(viewModel, options);

    public Task ShowOverlayModalAsync<TView, TViewModel>(
        TViewModel viewModel,
        string? hostId = null,
        OverlayDialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class =>
        _host.ShowOverlayModalAsync<TView, TViewModel>(viewModel, hostId, options);

    public Task<TResult?> ShowOverlayModalAsync<TView, TViewModel, TResult>(
        TViewModel viewModel,
        string? hostId = null,
        OverlayDialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class =>
        _host.ShowOverlayModalAsync<TView, TViewModel, TResult>(viewModel, hostId, options);

    public void ShowOverlay<TView, TViewModel>(
        TViewModel viewModel,
        string? hostId = null,
        OverlayDialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class =>
        _host.ShowOverlay<TView, TViewModel>(viewModel, hostId, options);

    public Task<bool> ShowConfirmationAsync(string message, string title = "Confirm", MessageBoxIcon icon = MessageBoxIcon.None) =>
        _commonDialogs.ShowConfirmationAsync(message, title, icon);

    public Task ShowMessageAsync(string message, string title = "Information") =>
        _commonDialogs.ShowMessageAsync(message, title);

    public Task<string?> ShowInputAsync(string prompt, string title = "Input", string? defaultValue = null) =>
        _commonDialogs.ShowInputAsync(prompt, title, defaultValue);

    public Task<ChangeGroupDialogResult?> ShowCreateChangeGroupDialogAsync(Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null) =>
        _commonDialogs.ShowCreateChangeGroupDialogAsync(titleValidator);

    public Task<ChangeGroupDialogResult?> ShowEditChangeGroupDialogAsync(
        string groupId,
        string groupName,
        string description,
        string borderColor,
        Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null) =>
        _commonDialogs.ShowEditChangeGroupDialogAsync(groupId, groupName, description, borderColor, titleValidator);

    public Task<bool> ShowSettingsDialogAsync() =>
        _settingsDialogs.ShowSettingsDialogAsync();

    public Task ShowConnectionManagerDialogAsync() =>
        _connectionDialogs.ShowConnectionManagerDialogAsync();

    public Task<LayoutEditorDialogResult?> ShowCreateLayoutDialogAsync(Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null) =>
        _commonDialogs.ShowCreateLayoutDialogAsync(nameValidator);

    public Task<LayoutEditorDialogResult?> ShowEditLayoutDialogAsync(
        LayoutDefinition layout,
        Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null) =>
        _commonDialogs.ShowEditLayoutDialogAsync(layout, nameValidator);

    public Task<bool> ShowWorkspaceDetailsDialogAsync(WorkspaceSpecRecord workspaceSpec) =>
        _perforceWorkflowDialogs.ShowWorkspaceDetailsDialogAsync(workspaceSpec);

    public Task<WorkspaceEditorDialogResult?> ShowCreateWorkspaceDialogAsync(string defaultOwner, string defaultHost) =>
        _perforceWorkflowDialogs.ShowCreateWorkspaceDialogAsync(defaultOwner, defaultHost);

    public Task<WorkspaceEditorDialogResult?> ShowEditWorkspaceDialogAsync(WorkspaceSpecRecord workspaceSpec) =>
        _perforceWorkflowDialogs.ShowEditWorkspaceDialogAsync(workspaceSpec);

    public Task<StreamSpecRecord?> ShowStreamSpecDialogAsync(StreamSpecRecord spec, StreamSpecDialogMode mode) =>
        _perforceWorkflowDialogs.ShowStreamSpecDialogAsync(spec, mode);

    public Task<LabelEditorDialogResult?> ShowCreateLabelEditorDialogAsync(string currentUser) =>
        _perforceWorkflowDialogs.ShowCreateLabelEditorDialogAsync(currentUser);

    public Task<LabelEditorDialogResult?> ShowEditLabelEditorDialogAsync(LabelSpecRecord spec, string currentUser) =>
        _perforceWorkflowDialogs.ShowEditLabelEditorDialogAsync(spec, currentUser);

    public Task<LabelEditorDialogResult?> ShowCloneLabelEditorDialogAsync(LabelSpecRecord sourceSpec, string currentUser) =>
        _perforceWorkflowDialogs.ShowCloneLabelEditorDialogAsync(sourceSpec, currentUser);

    public Task<TagWithLabelDialogResult?> ShowTagWithLabelDialogAsync(TagWithLabelDialogRequest request) =>
        _perforceWorkflowDialogs.ShowTagWithLabelDialogAsync(request);

    public Task<HistoryToolSettings?> ShowHistoryToolSettingsDialogAsync(HistoryToolSettings currentSettings) =>
        _commonDialogs.ShowHistoryToolSettingsDialogAsync(currentSettings);

    public Task<CreateReviewDialogResult?> ShowCreateReviewDialogAsync(string changeId, string description, string workspace) =>
        _reviewDialogs.ShowCreateReviewDialogAsync(changeId, description, workspace);

    public Task<SubmitConfirmationDialogResult?> ShowSubmitConfirmationDialogAsync(SubmitConfirmationRequest request) =>
        _perforceWorkflowDialogs.ShowSubmitConfirmationDialogAsync(request);

    public Task<bool> ShowExternalToolsDialogAsync() =>
        _externalToolsDialogs.ShowExternalToolsDialogAsync();

    public Task<GetRevisionDialogResult?> ShowGetRevisionDialogAsync(
        IReadOnlyList<string> paths,
        bool isFromHistory = false,
        string? historyChangeId = null) =>
        _perforceWorkflowDialogs.ShowGetRevisionDialogAsync(paths, isFromHistory, historyChangeId);

    public Task<ReconcileDialogResult?> ShowReconcileDialogAsync(
        IReadOnlyList<string> localPaths,
        string? preferredChangeId = null) =>
        _perforceWorkflowDialogs.ShowReconcileDialogAsync(localPaths, preferredChangeId);

    public Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(
        ChangeRecord sourceChange,
        string? preferredChangeId = null) =>
        _perforceWorkflowDialogs.ShowChangeUndoDialogAsync(sourceChange, preferredChangeId);

    public Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(
        FileHistoryRowViewModel sourceFile,
        string? preferredChangeId = null) =>
        _perforceWorkflowDialogs.ShowChangeUndoDialogAsync(sourceFile, preferredChangeId);

    public Task<PendingChangelistPickerResult?> ShowPendingChangelistPickerAsync(PendingChangelistPickerRequest request) =>
        _perforceWorkflowDialogs.ShowPendingChangelistPickerAsync(request);

    public Task ShowProgressQueueDialogAsync(ProgressQueueViewModel progressQueueViewModel) =>
        _commonDialogs.ShowProgressQueueDialogAsync(progressQueueViewModel);

    public Task ShowIconEditorDialogAsync() =>
        _iconEditorDialogs.ShowIconEditorDialogAsync();

    public Task<OnboardingCompletionResult?> ShowOnboardingDialogAsync(bool isStartup, int initialStepIndex = 0) =>
        _onboardingDialogs.ShowOnboardingDialogAsync(isStartup, initialStepIndex);

    public Task<ApproveReviewDialogResult?> ShowApproveReviewDialogAsync(int reviewId) =>
        _reviewDialogs.ShowApproveReviewDialogAsync(reviewId);

    public Task<string?> ShowOpenFileDialogAsync(string title, IReadOnlyList<string>? filters = null) =>
        _host.ShowOpenFileDialogAsync(title, filters);

    public Task<string?> ShowOpenFolderDialogAsync(string title) =>
        _host.ShowOpenFolderDialogAsync(title);
}
