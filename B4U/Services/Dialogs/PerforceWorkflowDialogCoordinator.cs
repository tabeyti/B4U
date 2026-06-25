using Avalonia.Threading;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Embedded;
using B4U.ViewModels.Tools;
using B4U.Views.Dialogs;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Dialogs;

/// <summary>
/// Coordinates Perforce-domain workflow dialogs.
/// </summary>
public sealed class PerforceWorkflowDialogCoordinator : IPerforceWorkflowDialogCoordinator
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly PerforceService _perforceService;
    private readonly Func<IDialogService> _dialogServiceAccessor;
    private readonly IDialogHost _host;

    public PerforceWorkflowDialogCoordinator(
        Serilog.ILogger logger,
        INotificationService notificationService,
        PerforceService perforceService,
        Func<IDialogService> dialogServiceAccessor,
        IDialogHost host)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _perforceService = perforceService ?? throw new ArgumentNullException(nameof(perforceService));
        _dialogServiceAccessor = dialogServiceAccessor ?? throw new ArgumentNullException(nameof(dialogServiceAccessor));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <inheritdoc />
    public async Task<bool> ShowWorkspaceDetailsDialogAsync(WorkspaceSpecRecord workspaceSpec)
    {
        try
        {
            var viewModel = new WorkspaceDetailsDialogViewModel(_logger, _notificationService, workspaceSpec);
            var options = new DialogOptions
            {
                Mode = DialogMode.None,
                Button = DialogButton.None,
                CanDragMove = true,
                IsCloseButtonVisible = true,
                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
            };

            bool? result = await _host.ShowDialogWithResultAsync<WorkspaceDetailsDialogView, WorkspaceDetailsDialogViewModel, bool?>(
                viewModel,
                options,
                vm => vm.Content.EditRequested).ConfigureAwait(false);

            return result == true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing workspace details dialog");
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<WorkspaceEditorDialogResult?> ShowCreateWorkspaceDialogAsync(string defaultOwner, string defaultHost)
    {
        try
        {
            var content = new WorkspaceEditorViewModel(defaultOwner, defaultHost);
            var viewModel = new WorkspaceEditorDialogViewModel(_logger, _notificationService, content);
            return await _host.ShowOverlayDialogWithResultAsync<WorkspaceEditorDialogView, WorkspaceEditorDialogViewModel, WorkspaceEditorDialogResult?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions("Create Workspace"),
                vm => vm.BuildResult()).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing create workspace dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<WorkspaceEditorDialogResult?> ShowEditWorkspaceDialogAsync(WorkspaceSpecRecord workspaceSpec)
    {
        try
        {
            var content = new WorkspaceEditorViewModel(workspaceSpec.Owner, workspaceSpec.Host);
            content.PopulateForEdit(workspaceSpec);
            var viewModel = new WorkspaceEditorDialogViewModel(_logger, _notificationService, content);
            return await _host.ShowOverlayDialogWithResultAsync<WorkspaceEditorDialogView, WorkspaceEditorDialogViewModel, WorkspaceEditorDialogResult?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions($"Edit Workspace: {workspaceSpec.Client}"),
                vm => vm.BuildResult()).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing edit workspace dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<StreamSpecRecord?> ShowStreamSpecDialogAsync(StreamSpecRecord spec, StreamSpecDialogMode mode)
    {
        try
        {
            _logger.Debug("Showing stream spec dialog for {Stream} mode={Mode}", spec.Stream, mode);

            var viewModel = new StreamSpecDialogViewModel(_logger, _notificationService, spec, mode);
            var options = new DialogOptions
            {
                Mode = DialogMode.None,
                Button = DialogButton.None,
                CanResize = false,
                CanDragMove = true,
                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
            };

            return await _host.ShowDialogWithResultAsync<StreamSpecDialogView, StreamSpecDialogViewModel, StreamSpecRecord?>(
                viewModel,
                options,
                vm => vm.BuildWorkingSpec()).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing stream spec dialog for {Stream}", spec.Stream);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<LabelEditorDialogResult?> ShowCreateLabelEditorDialogAsync(string currentUser)
    {
        try
        {
            var viewModel = new LabelEditorDialogViewModel(_logger, _notificationService, currentUser, LabelEditorMode.Create);
            return await _host.ShowOverlayDialogWithResultAsync<LabelEditorDialogView, LabelEditorDialogViewModel, LabelEditorDialogResult?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions("Create Label"),
                vm => new LabelEditorDialogResult
                {
                    IsConfirmed = true,
                    Spec = vm.BuildSpec()
                }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing create label dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<LabelEditorDialogResult?> ShowEditLabelEditorDialogAsync(LabelSpecRecord spec, string currentUser)
    {
        try
        {
            var viewModel = new LabelEditorDialogViewModel(_logger, _notificationService, currentUser, LabelEditorMode.Edit, spec);
            return await _host.ShowOverlayDialogWithResultAsync<LabelEditorDialogView, LabelEditorDialogViewModel, LabelEditorDialogResult?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions($"Edit Label: {spec.Label}"),
                vm => new LabelEditorDialogResult
                {
                    IsConfirmed = true,
                    Spec = vm.BuildSpec()
                }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing edit label dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<LabelEditorDialogResult?> ShowCloneLabelEditorDialogAsync(LabelSpecRecord sourceSpec, string currentUser)
    {
        try
        {
            var clonedSpec = new LabelSpecRecord
            {
                Label = $"{sourceSpec.Label}-copy",
                Owner = sourceSpec.Owner,
                Description = sourceSpec.Description,
                Options = sourceSpec.Options,
                Revision = sourceSpec.Revision,
                ServerId = sourceSpec.ServerId,
                ViewText = sourceSpec.ViewText
            };

            var viewModel = new LabelEditorDialogViewModel(_logger, _notificationService, currentUser, LabelEditorMode.Clone, clonedSpec);
            return await _host.ShowOverlayDialogWithResultAsync<LabelEditorDialogView, LabelEditorDialogViewModel, LabelEditorDialogResult?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions($"Clone Label: {sourceSpec.Label}"),
                vm => new LabelEditorDialogResult
                {
                    IsConfirmed = true,
                    Spec = vm.BuildSpec()
                }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing clone label dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<TagWithLabelDialogResult?> ShowTagWithLabelDialogAsync(TagWithLabelDialogRequest request)
    {
        try
        {
            var viewModel = new TagWithLabelDialogViewModel(_logger, _notificationService, request);
            return await _host.ShowOverlayDialogWithResultAsync<TagWithLabelDialogView, TagWithLabelDialogViewModel, TagWithLabelDialogResult?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions("Tag with Label"),
                vm => vm.BuildResult()).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing Tag with Label dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<SubmitConfirmationDialogResult?> ShowSubmitConfirmationDialogAsync(SubmitConfirmationRequest request)
    {
        try
        {
            _logger.Debug("Showing submit confirmation dialog for changelist {ChangeId}", request.ChangeId);

            var viewModel = new SubmitConfirmationDialogViewModel(_logger, _notificationService, request);

            return await _host.ShowDialogWithResultAsync<SubmitConfirmationDialogView, SubmitConfirmationDialogViewModel, SubmitConfirmationDialogResult?>(
                viewModel,
                DialogOptionsFactory.CreateDialogOptions(canResize: false, canDragMove: true),
                _ => new SubmitConfirmationDialogResult { Confirmed = true }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing submit confirmation dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<GetRevisionDialogResult?> ShowGetRevisionDialogAsync(
        IReadOnlyList<string> paths,
        bool isFromHistory = false,
        string? historyChangeId = null)
    {
        try
        {
            _logger.Debug("Showing Get Revision dialog for {PathCount} paths, fromHistory: {FromHistory}", paths.Count, isFromHistory);

            var viewModel = new GetRevisionDialogViewModel(_logger, _notificationService, _perforceService);
            viewModel.Initialize(paths, isFromHistory, historyChangeId);
            return await _host.ShowDialogWithResultAsync<GetRevisionDialogView, GetRevisionDialogViewModel, GetRevisionDialogResult?>(
                viewModel,
                DialogOptionsFactory.CreateDialogOptions(canResize: true, canDragMove: true),
                vm => new GetRevisionDialogResult
                {
                    Confirmed = true,
                    Revision = vm.ResultRevision,
                    Options = vm.ResultOptions,
                    Paths = paths
                }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing Get Revision dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<ReconcileDialogResult?> ShowReconcileDialogAsync(
        IReadOnlyList<string> localPaths,
        string? preferredChangeId = null)
    {
        try
        {
            _logger.Debug("Showing reconcile dialog for {PathCount} workspace paths", localPaths.Count);

            var viewModel = new ReconcileDialogViewModel(_logger, _notificationService, _perforceService, _dialogServiceAccessor());
            viewModel.Prepare(localPaths);

            var options = new DialogOptions
            {
                Mode = DialogMode.None,
                Button = DialogButton.None,
                CanResize = true,
                CanDragMove = true,
                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
            };

            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    await viewModel.InitializeAsync(preferredChangeId);
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Error initializing reconcile dialog");
                    await _notificationService.NotifyError(ex, "Failed to load reconcile preview");
                    viewModel.Close();
                }
            });

            _host.Show<ReconcileDialogView, ReconcileDialogViewModel>(viewModel, options);

            if (viewModel.DialogResult == true)
            {
                return new ReconcileDialogResult
                {
                    Confirmed = true,
                    Request = viewModel.ResultRequest
                };
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing reconcile dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(
        ChangeRecord sourceChange,
        string? preferredChangeId = null)
    {
        try
        {
            _logger.Debug("Showing undo dialog for submitted changelist {ChangeId}", sourceChange.Change);

            var viewModel = new ChangeUndoDialogViewModel(_logger, _notificationService, _perforceService, _dialogServiceAccessor());
            viewModel.Prepare(sourceChange);

            var options = CreateWorkflowDialogOptions();
            PostUndoInitialization(viewModel, preferredChangeId, "Error initializing undo dialog", "Failed to load undo preview");

            return await _host.ShowDialogWithResultAsync<ChangeUndoDialogView, ChangeUndoDialogViewModel, ChangeUndoDialogResult?>(
                viewModel,
                options,
                vm => new ChangeUndoDialogResult
                {
                    Confirmed = true,
                    Request = vm.ResultRequest
                }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing undo dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(
        FileHistoryRowViewModel sourceFile,
        string? preferredChangeId = null)
    {
        try
        {
            _logger.Debug("Showing undo dialog for depot file {DepotFile} revision {Revision}", sourceFile.DepotFile, sourceFile.Revision);

            var viewModel = new ChangeUndoDialogViewModel(_logger, _notificationService, _perforceService, _dialogServiceAccessor());
            viewModel.Prepare(sourceFile);

            var options = CreateWorkflowDialogOptions();
            PostUndoInitialization(viewModel, preferredChangeId, "Error initializing file undo dialog", "Failed to load undo preview");

            return await _host.ShowDialogWithResultAsync<ChangeUndoDialogView, ChangeUndoDialogViewModel, ChangeUndoDialogResult?>(
                viewModel,
                options,
                vm => new ChangeUndoDialogResult
                {
                    Confirmed = true,
                    Request = vm.ResultRequest
                }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing file undo dialog");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<PendingChangelistPickerResult?> ShowPendingChangelistPickerAsync(PendingChangelistPickerRequest request)
    {
        try
        {
            _logger.Debug("Showing pending changelist picker");

            var viewModel = new PendingChangelistPickerDialogViewModel(
                _logger,
                _notificationService,
                _perforceService,
                request);
            await viewModel.InitializeAsync();

            var options = new DialogOptions
            {
                CanDragMove = true,
                CanResize = true,
                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner,
                Mode = DialogMode.None,
                Button = DialogButton.None
            };
            return await _host.ShowDialogWithResultAsync<PendingChangelistPickerDialogView, PendingChangelistPickerDialogViewModel, PendingChangelistPickerResult?>(
                viewModel,
                options,
                vm => vm.Result).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing pending changelist picker");
            return null;
        }
    }

    private static DialogOptions CreateWorkflowDialogOptions()
    {
        return new DialogOptions
        {
            Mode = DialogMode.None,
            Button = DialogButton.None,
            CanResize = true,
            CanDragMove = true,
            StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
        };
    }

    private void PostUndoInitialization(
        ChangeUndoDialogViewModel viewModel,
        string? preferredChangeId,
        string logMessage,
        string userMessage)
    {
        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                await viewModel.InitializeAsync(preferredChangeId);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, logMessage);
                await _notificationService.NotifyError(ex, userMessage);
                viewModel.Close();
            }
        });
    }
}
