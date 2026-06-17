using Avalonia.Controls;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Base
{
    /// <summary>
    /// Shows the approval message dialog for Swarm reviews.
    /// </summary>
    public interface IApproveReviewDialogService
    {
        /// <summary>
        /// Shows the approval message dialog before approving a Swarm review.
        /// </summary>
        Task<B4U.ViewModels.Dialogs.ApproveReviewDialogResult?> ShowApproveReviewDialogAsync(int reviewId);
    }

    /// <summary>
    /// Service for managing application dialogs using Ursa's dialog system.
    /// Provides both window dialogs and overlay dialogs with consistent patterns.
    /// </summary>
    public interface IDialogService : IApproveReviewDialogService
    {
        #region Window Dialogs
        
        /// <summary>
        /// Shows a modal window dialog without expecting a return value.
        /// </summary>
        /// <typeparam name="TView">The dialog view type</typeparam>
        /// <typeparam name="TViewModel">The dialog view model type</typeparam>
        /// <param name="viewModel">The view model instance</param>
        /// <param name="options">Dialog display options</param>
        Task ShowModalAsync<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class;

        /// <summary>
        /// Shows a modal window dialog expecting a return value.
        /// </summary>
        /// <typeparam name="TView">The dialog view type</typeparam>
        /// <typeparam name="TViewModel">The dialog view model type</typeparam>
        /// <typeparam name="TResult">The expected result type</typeparam>
        /// <param name="viewModel">The view model instance</param>
        /// <param name="options">Dialog display options</param>
        Task<TResult?> ShowModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, DialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class;

        /// <summary>
        /// Shows a non-modal window dialog.
        /// </summary>
        /// <typeparam name="TView">The dialog view type</typeparam>
        /// <typeparam name="TViewModel">The dialog view model type</typeparam>
        /// <param name="viewModel">The view model instance</param>
        /// <param name="options">Dialog display options</param>
        void Show<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class;

        #endregion

        #region Overlay Dialogs

        /// <summary>
        /// Shows a modal overlay dialog without expecting a return value.
        /// </summary>
        /// <typeparam name="TView">The dialog view type</typeparam>
        /// <typeparam name="TViewModel">The dialog view model type</typeparam>
        /// <param name="viewModel">The view model instance</param>
        /// <param name="hostId">Optional host ID for localized overlays</param>
        /// <param name="options">Overlay dialog display options</param>
        Task ShowOverlayModalAsync<TView, TViewModel>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class;

        /// <summary>
        /// Shows a modal overlay dialog expecting a return value.
        /// </summary>
        /// <typeparam name="TView">The dialog view type</typeparam>
        /// <typeparam name="TViewModel">The dialog view model type</typeparam>
        /// <typeparam name="TResult">The expected result type</typeparam>
        /// <param name="viewModel">The view model instance</param>
        /// <param name="hostId">Optional host ID for localized overlays</param>
        /// <param name="options">Overlay dialog display options</param>
        Task<TResult?> ShowOverlayModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class;

        /// <summary>
        /// Shows a non-modal overlay dialog.
        /// </summary>
        /// <typeparam name="TView">The dialog view type</typeparam>
        /// <typeparam name="TViewModel">The dialog view model type</typeparam>
        /// <param name="viewModel">The view model instance</param>
        /// <param name="hostId">Optional host ID for localized overlays</param>
        /// <param name="options">Overlay dialog display options</param>
        void ShowOverlay<TView, TViewModel>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class;

        #endregion

        #region Quick Methods for Common Scenarios

        /// <summary>
        /// Shows a simple confirmation dialog with Yes/No buttons.
        /// </summary>
        /// <param name="message">The confirmation message</param>
        /// <param name="title">Dialog title (defaults to "Confirm")</param>
        /// <returns>True if user confirmed, false otherwise</returns>
        Task<bool> ShowConfirmationAsync(string message, string title = "Confirm", MessageBoxIcon icon = MessageBoxIcon.None);

        /// <summary>
        /// Shows a simple information message dialog.
        /// </summary>
        /// <param name="message">The information message</param>
        /// <param name="title">Dialog title (defaults to "Information")</param>
        Task ShowMessageAsync(string message, string title = "Information");

        /// <summary>
        /// Shows a simple input dialog requesting text input from user.
        /// </summary>
        /// <param name="prompt">The input prompt</param>
        /// <param name="title">Dialog title (defaults to "Input")</param>
        /// <param name="defaultValue">Default input value</param>
        /// <returns>User input or null if cancelled</returns>
        Task<string?> ShowInputAsync(string prompt, string title = "Input", string? defaultValue = null);

        /// <summary>
        /// Shows a dialog for creating a new change group with name and color selection.
        /// </summary>
        /// <param name="titleValidator">Optional validator function for the group title</param>
        /// <returns>The dialog result containing group name and color, or null if cancelled</returns>
        Task<B4U.ViewModels.Dialogs.ChangeGroupDialogResult?> ShowCreateChangeGroupDialogAsync(
            System.Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null);

        /// <summary>
        /// Shows a dialog for editing an existing change group.
        /// </summary>
        /// <param name="groupId">The ID of the group being edited</param>
        /// <param name="groupName">Current group name</param>
        /// <param name="description">Current description</param>
        /// <param name="borderColor">Current border color in hex format</param>
        /// <param name="titleValidator">Optional validator function for the group title</param>
        /// <returns>The dialog result containing updated group info, or null if cancelled</returns>
        Task<B4U.ViewModels.Dialogs.ChangeGroupDialogResult?> ShowEditChangeGroupDialogAsync(
            string groupId,
            string groupName,
            string description,
            string borderColor,
            System.Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null);

        /// <summary>
        /// Shows the application settings dialog.
        /// </summary>
        /// <returns>True if settings were saved, false if cancelled</returns>
        Task<bool> ShowSettingsDialogAsync();

        /// <summary>
        /// Shows the connection manager dialog.
        /// </summary>
        Task ShowConnectionManagerDialogAsync();

        /// <summary>
        /// Shows a dialog for creating a new layout.
        /// </summary>
        /// <param name="nameValidator">Optional validator function for the layout name</param>
        /// <returns>The dialog result containing layout info, or null if cancelled</returns>
        Task<B4U.ViewModels.Dialogs.LayoutEditorDialogResult?> ShowCreateLayoutDialogAsync(
            System.Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null);

        /// <summary>
        /// Shows a dialog for editing an existing layout.
        /// </summary>
        /// <param name="layout">The layout to edit</param>
        /// <param name="nameValidator">Optional validator function for the layout name</param>
        /// <returns>The dialog result containing updated layout info, or null if cancelled</returns>
        Task<B4U.ViewModels.Dialogs.LayoutEditorDialogResult?> ShowEditLayoutDialogAsync(
            B4U.Models.LayoutDefinition layout,
            System.Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null);

        /// <summary>
        /// Shows workspace details in read-only mode.
        /// Returns true when user requests edit, otherwise false.
        /// </summary>
        Task<bool> ShowWorkspaceDetailsDialogAsync(B4U.Perforce.Records.WorkspaceSpecRecord workspaceSpec);

        /// <summary>
        /// Shows dialog for creating a workspace.
        /// </summary>
        Task<B4U.ViewModels.Dialogs.WorkspaceEditorDialogResult?> ShowCreateWorkspaceDialogAsync(string defaultOwner, string defaultHost);

        /// <summary>
        /// Shows dialog for editing an existing workspace.
        /// </summary>
        Task<B4U.ViewModels.Dialogs.WorkspaceEditorDialogResult?> ShowEditWorkspaceDialogAsync(B4U.Perforce.Records.WorkspaceSpecRecord workspaceSpec);

        /// <summary>
        /// Shows the stream spec dialog in read-only, edit, or create mode.
        /// </summary>
        /// <returns>The edited stream spec if confirmed, otherwise null.</returns>
        Task<B4U.Perforce.Records.StreamSpecRecord?> ShowStreamSpecDialogAsync(
            B4U.Perforce.Records.StreamSpecRecord spec,
            B4U.ViewModels.Dialogs.StreamSpecDialogMode mode);

        /// <summary>
        /// Shows the create label editor dialog.
        /// </summary>
        Task<B4U.ViewModels.Dialogs.LabelEditorDialogResult?> ShowCreateLabelEditorDialogAsync(string currentUser);

        /// <summary>
        /// Shows the edit label editor dialog.
        /// </summary>
        Task<B4U.ViewModels.Dialogs.LabelEditorDialogResult?> ShowEditLabelEditorDialogAsync(
            B4U.Perforce.Records.LabelSpecRecord spec,
            string currentUser);

        /// <summary>
        /// Shows the clone label editor dialog.
        /// </summary>
        Task<B4U.ViewModels.Dialogs.LabelEditorDialogResult?> ShowCloneLabelEditorDialogAsync(
            B4U.Perforce.Records.LabelSpecRecord sourceSpec,
            string currentUser);

        /// <summary>
        /// Shows the tag with label dialog.
        /// </summary>
        Task<B4U.ViewModels.Dialogs.TagWithLabelDialogResult?> ShowTagWithLabelDialogAsync(
            B4U.ViewModels.Dialogs.TagWithLabelDialogRequest request);

        /// <summary>
        /// Shows tool settings for the History tool.
        /// </summary>
        /// <param name="currentSettings">The current settings to display</param>
        /// <returns>The updated settings if confirmed, null if cancelled</returns>
        Task<B4U.Configuration.HistoryToolSettings?> ShowHistoryToolSettingsDialogAsync(
            B4U.Configuration.HistoryToolSettings currentSettings);

        /// <summary>
        /// Shows the Swarm review creation dialog.
        /// </summary>
        /// <param name="changeId">The changelist ID to create a review for</param>
        /// <param name="description">The changelist description</param>
        /// <param name="workspace">The workspace name</param>
        /// <returns>The dialog result containing review info, or null if cancelled</returns>
        Task<B4U.ViewModels.Dialogs.CreateReviewDialogResult?> ShowCreateReviewDialogAsync(
            string changeId,
            string description,
            string workspace);

        /// <summary>
        /// Shows the confirmation dialog before submitting a numbered pending changelist.
        /// </summary>
        /// <param name="request">Submit confirmation details.</param>
        /// <returns>The dialog result, or null if cancelled.</returns>
        Task<B4U.ViewModels.Dialogs.SubmitConfirmationDialogResult?> ShowSubmitConfirmationDialogAsync(
            B4U.ViewModels.Dialogs.SubmitConfirmationRequest request);

        /// <summary>
        /// Shows the external tools management dialog.
        /// </summary>
        /// <returns>True if tools were saved, false if cancelled</returns>
        Task<bool> ShowExternalToolsDialogAsync();

        /// <summary>
        /// Shows the Get Revision dialog for syncing files to a specific revision.
        /// </summary>
        /// <param name="paths">Target paths to sync</param>
        /// <param name="isFromHistory">Whether dialog was opened from history view</param>
        /// <param name="historyChangeId">Pre-filled changelist ID when from history</param>
        /// <returns>The dialog result containing sync options, or null if cancelled</returns>
        Task<B4U.ViewModels.Dialogs.GetRevisionDialogResult?> ShowGetRevisionDialogAsync(
            System.Collections.Generic.IReadOnlyList<string> paths,
            bool isFromHistory = false,
            string? historyChangeId = null);

        /// <summary>
        /// Shows the reconcile preview dialog for workspace paths selected in Nav.
        /// </summary>
        /// <param name="localPaths">Workspace-local reconcile scope.</param>
        /// <param name="preferredChangeId">Preferred pending changelist to preselect.</param>
        Task<B4U.ViewModels.Dialogs.ReconcileDialogResult?> ShowReconcileDialogAsync(
            System.Collections.Generic.IReadOnlyList<string> localPaths,
            string? preferredChangeId = null);

        /// <summary>
        /// Shows the submitted changelist undo dialog.
        /// </summary>
        /// <param name="sourceChange">The submitted changelist to undo.</param>
        /// <param name="preferredChangeId">Preferred pending changelist to preselect.</param>
        Task<B4U.ViewModels.Dialogs.ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(
            B4U.Perforce.Records.ChangeRecord sourceChange,
            string? preferredChangeId = null);

        /// <summary>
        /// Shows the depot file revision undo dialog.
        /// </summary>
        /// <param name="sourceFile">The file history revision to undo.</param>
        /// <param name="preferredChangeId">Preferred pending changelist to preselect.</param>
        Task<B4U.ViewModels.Dialogs.ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(
            B4U.ViewModels.Tools.FileHistoryRowViewModel sourceFile,
            string? preferredChangeId = null);

        /// <summary>
        /// Shows the reusable pending changelist picker dialog.
        /// </summary>
        /// <param name="request">Picker configuration and preselection details.</param>
        Task<B4U.ViewModels.Dialogs.PendingChangelistPickerResult?> ShowPendingChangelistPickerAsync(
            B4U.ViewModels.Dialogs.PendingChangelistPickerRequest request);

        /// <summary>
        /// Shows the global progress queue details dialog.
        /// </summary>
        /// <param name="progressQueueViewModel">The shared progress queue to inspect.</param>
        Task ShowProgressQueueDialogAsync(B4U.ViewModels.ProgressQueueViewModel progressQueueViewModel);

        /// <summary>
        /// Shows the icon editor dialog for customizing AppIcon.* overrides.
        /// </summary>
        Task ShowIconEditorDialogAsync();

        /// <summary>
        /// Shows onboarding and first-run setup.
        /// </summary>
        Task<B4U.Models.Onboarding.OnboardingCompletionResult?> ShowOnboardingDialogAsync(bool isStartup, int initialStepIndex = 0);

        #endregion

        #region File Pickers

        /// <summary>
        /// Shows a file picker dialog.
        /// </summary>
        /// <param name="title">Dialog title</param>
        /// <param name="filters">Optional file type filters (e.g., "*.exe", "*.png")</param>
        /// <returns>Selected file path, or null if cancelled</returns>
        Task<string?> ShowOpenFileDialogAsync(string title, IReadOnlyList<string>? filters = null);

        /// <summary>
        /// Shows a folder picker dialog.
        /// </summary>
        /// <param name="title">Dialog title</param>
        /// <returns>Selected folder path, or null if cancelled</returns>
        Task<string?> ShowOpenFolderDialogAsync(string title);

        #endregion
    }
}
