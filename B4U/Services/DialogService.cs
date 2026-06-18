using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using B4U.Configuration;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Dialogs.Base;
using B4U.ViewModels.Embedded;
using B4U.ViewModels.Tools;
using B4U.Views.Dialogs;
using B4U.Views.Dialogs.Base;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Splat;
using Ursa.Controls;

namespace B4U.Services
{
    /// <summary>
    /// Implementation of dialog service using Ursa's dialog system.
    /// Provides consistent dialog management across the B4U application.
    /// </summary>
    public class DialogService : IDialogService
    {
        private readonly Serilog.ILogger _logger;
        private readonly INotificationService _notificationService;
        private readonly UserSettings _userSettings;
        private readonly ConnectionManager _connectionManager;
        private readonly PerforceService _perforceService;
        private readonly ISwarmService _swarmService;
        private readonly IToolNavigationService _toolNavigationService;
        private ProgressQueueViewModel? _activeProgressDialogQueue;
        private readonly object _progressDialogGate = new();

        public DialogService(
            Serilog.ILogger logger,
            INotificationService notificationService,
            UserSettings userSettings,
            ConnectionManager connectionManager,
            PerforceService perforceService,
            ISwarmService swarmService,
            IToolNavigationService toolNavigationService)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
            _userSettings = userSettings ?? throw new ArgumentNullException(nameof(userSettings));
            _connectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager));
            _perforceService = perforceService ?? throw new ArgumentNullException(nameof(perforceService));
            _swarmService = swarmService ?? throw new ArgumentNullException(nameof(swarmService));
            _toolNavigationService = toolNavigationService ?? throw new ArgumentNullException(nameof(toolNavigationService));
        }

        #region Window Dialogs

        /// <summary>
        /// Shows a modal dialog window with custom content.
        /// Uses Dialog.ShowCustomModal which supports IDialogContext for proper close handling.
        /// </summary>
        public async Task ShowModalAsync<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class
        {
            if (!string.IsNullOrEmpty(options?.Title))
            {
                throw new Exception("REMOVE TITLE ASSIGNMENT FROM OPTIONS. Titles are applied in the view so dialog option titles conflict with this.");
            }

            try
            {
                _logger.Debug("Showing modal dialog: {ViewType} with {ViewModelType}", typeof(TView).Name, typeof(TViewModel).Name);
                
                // Use ShowCustomModal (not ShowModal) to support IDialogContext for proper close handling. Dawg.
                await Dialog.ShowCustomAsync<TView, TViewModel, object>(viewModel, options: options);
                
                _logger.Debug("Modal dialog closed: {ViewType}", typeof(TView).Name);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing modal dialog: {ViewType}", typeof(TView).Name);
                await _notificationService.NotifyError(ex, "Failed to show dialog");
                throw;
            }
        }

        public async Task<TResult?> ShowModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, DialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class
        {
            try
            {
                _logger.Debug("Showing modal dialog with result: {ViewType} with {ViewModelType} expecting {ResultType}", 
                    typeof(TView).Name, typeof(TViewModel).Name, typeof(TResult).Name);
                
                var result = await Dialog.ShowCustomAsync<TView, TViewModel, TResult>(viewModel, options: options);
                
                _logger.Debug("Modal dialog with result closed: {ViewType}, result: {Result}", typeof(TView).Name, result);
                return result;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing modal dialog with result: {ViewType}", typeof(TView).Name);
                await _notificationService.NotifyError(ex, "Failed to show dialog");
                throw;
            }
        }

        /// <summary>
        /// Shows a non-modal dialog window with custom content.
        /// Uses Dialog.ShowCustom which supports IDialogContext for proper close handling.
        /// </summary>
        public void Show<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class
        {
            try
            {
                _logger.Debug("Showing non-modal dialog: {ViewType} with {ViewModelType}", typeof(TView).Name, typeof(TViewModel).Name);
                
                // Use ShowCustom (not Show) to support IDialogContext for proper close handling
                Dialog.ShowCustom<TView, TViewModel>(viewModel, options: options);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing non-modal dialog: {ViewType}", typeof(TView).Name);
                // For non-modal dialogs, we don't want to await, so fire-and-forget the notification
                _ = Task.Run(async () => await _notificationService.NotifyError(ex, "Failed to show dialog"));
                throw;
            }
        }

        #endregion

        #region Overlay Dialogs

        public async Task ShowOverlayModalAsync<TView, TViewModel>(
            TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class
        {
            try
            {
                _logger.Debug("Showing overlay modal dialog: {ViewType} with {ViewModelType}, host: {HostId}", 
                    typeof(TView).Name, typeof(TViewModel).Name, hostId ?? "default");
                
                await Dispatcher.UIThread.InvokeAsync(async () =>
                    await OverlayDialog.ShowCustomAsync<TView, TViewModel, object>(viewModel, hostId, options: options)
                );
                
                _logger.Debug("Overlay modal dialog closed: {ViewType}", typeof(TView).Name);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing overlay modal dialog: {ViewType}", typeof(TView).Name);
                await _notificationService.NotifyError(ex, "Failed to show overlay dialog");
                throw;
            }
        }

        public async Task<TResult?> ShowOverlayModalAsync<TView, TViewModel, TResult>(
            TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class
        {
            try
            {
                _logger.Debug("Showing overlay modal dialog with result: {ViewType} with {ViewModelType} expecting {ResultType}, host: {HostId}", 
                    typeof(TView).Name, typeof(TViewModel).Name, typeof(TResult).Name, hostId ?? "default");
                
                var result = await OverlayDialog.ShowCustomAsync<TView, TViewModel, TResult>(viewModel, hostId, options: options);
                
                _logger.Debug("Overlay modal dialog with result closed: {ViewType}, result: {Result}", typeof(TView).Name, result);
                return result;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing overlay modal dialog with result: {ViewType}", typeof(TView).Name);
                await _notificationService.NotifyError(ex, "Failed to show overlay dialog");
                throw;
            }
        }

        /// <summary>
        /// Shows a non-modal overlay dialog with custom content.
        /// Uses OverlayDialog.ShowCustom which supports IDialogContext for proper close handling.
        /// </summary>
        public void ShowOverlay<TView, TViewModel>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class
        {
            try
            {
                _logger.Debug("Showing non-modal overlay dialog: {ViewType} with {ViewModelType}, host: {HostId}", 
                    typeof(TView).Name, typeof(TViewModel).Name, hostId ?? "default");
                
                // Use ShowCustom (not Show) to support IDialogContext for proper close handling
                OverlayDialog.ShowCustom<TView, TViewModel>(viewModel, hostId, options: options);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing non-modal overlay dialog: {ViewType}", typeof(TView).Name);
                // For non-modal dialogs, we don't want to await, so fire-and-forget the notification
                _ = Task.Run(async () => await _notificationService.NotifyError(ex, "Failed to show overlay dialog"));
                throw;
            }
        }

        #endregion

        #region Quick Methods for Common Scenarios

        public async Task<bool> ShowConfirmationAsync(string message, string title = "Confirm", MessageBoxIcon icon = MessageBoxIcon.None)
        {
            try
            {
                _logger.Debug("Showing confirmation dialog: {Title} - {Message}", title, message);
                var  result = await MessageBox.ShowAsync(message, title, icon: icon, button: MessageBoxButton.YesNo);
                _logger.Debug("Confirmation dialog result: {Result}", result);
                return result.Equals(MessageBoxResult.Yes);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing confirmation dialog");
                return false;
            }
        }

        public async Task ShowMessageAsync(string message, string title = "Information")
        {
            try
            {
                _logger.Debug("Showing message dialog: {Title} - {Message}", title, message);
                
                var viewModel = new ConfirmationDialogViewModel(message, title, _logger, _notificationService)
                {
                    ConfirmButtonText = "OK",
                    CancelButtonText = ""
                };
                
                var options = new DialogOptions
                {
                    Title = title,
                    Mode = DialogMode.None,
                    Button = DialogButton.None,
                    CanResize = false,
                    StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                };

                await ShowModalAsync<ConfirmationDialog, ConfirmationDialogViewModel>(viewModel, options);
                
                _logger.Debug("Message dialog closed");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing message dialog");
                await _notificationService.NotifyError(ex, "Failed to show message");
            }
        }

        public async Task<string?> ShowInputAsync(string prompt, string title = "Input", string? defaultValue = null)
        {
            try
            {
                _logger.Debug("Showing input dialog: {Title} - {Prompt}", title, prompt);
                
                var viewModel = new InputDialogViewModel(prompt, title, _logger, _notificationService)
                {
                    Value = defaultValue ?? string.Empty
                };
                
                var result = await ShowDialogWithResultAsync<InputDialog, InputDialogViewModel, string?>(
                    viewModel,
                    CreateDialogOptions(title, canResize: false),
                    vm => vm.Value).ConfigureAwait(false);
                _logger.Debug("Input dialog result: {Result}", result);
                return result;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing input dialog");
                return null;
            }
        }

        public async Task<ChangeGroupDialogResult?> ShowCreateChangeGroupDialogAsync(
            Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null)
        {
            try
            {
                _logger.Debug("Showing create change group dialog");

                var viewModel = new ChangeGroupDialogViewModel(
                    _logger, _notificationService, titleValidator);

                var result = await ShowOverlayDialogWithResultAsync<ChangeGroupDialogView, ChangeGroupDialogViewModel, ChangeGroupDialogResult?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions("Create Change Group"),
                    vm => new ChangeGroupDialogResult
                    {
                        IsConfirmed = true,
                        GroupName = vm.GroupName,
                        Description = vm.Description,
                        IsDefault = vm.IsDefault,
                        GroupColor = vm.GroupColor
                    }).ConfigureAwait(false);
                if (result != null)
                {
                    _logger.Debug("Create change group dialog confirmed: {GroupName}, Color: {Color}", result.GroupName, result.GroupColor);
                    return result;
                }

                _logger.Debug("Create change group dialog cancelled");
                return null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing create change group dialog");
                return null;
            }
        }

        public async Task<ChangeGroupDialogResult?> ShowEditChangeGroupDialogAsync(
            string groupId,
            string groupName,
            string description,
            string borderColor,
            Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null)
        {
            try
            {
                _logger.Debug("Showing edit change group dialog for {GroupId}", groupId);

                var viewModel = new ChangeGroupDialogViewModel(
                    _logger, _notificationService, titleValidator);
                viewModel.PopulateForEdit(groupId, groupName, description, borderColor);

                var result = await ShowOverlayDialogWithResultAsync<ChangeGroupDialogView, ChangeGroupDialogViewModel, ChangeGroupDialogResult?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions("Edit Change Group"),
                    vm => new ChangeGroupDialogResult
                    {
                        IsConfirmed = true,
                        GroupName = vm.GroupName,
                        Description = vm.Description,
                        IsDefault = vm.IsDefault,
                        GroupColor = vm.GroupColor
                    }).ConfigureAwait(false);
                if (result != null)
                {
                    _logger.Debug("Edit change group dialog confirmed: {GroupName}, Color: {Color}", result.GroupName, result.GroupColor);
                    return result;
                }

                _logger.Debug("Edit change group dialog cancelled");
                return null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing edit change group dialog");
                return null;
            }
        }

        public async Task<bool> ShowSettingsDialogAsync()
        {
            try
            {
                _logger.Debug("Showing settings dialog");

                if (Locator.Current.GetService(typeof(IAutoRefreshService)) is not IAutoRefreshService autoRefreshService)
                {
                    _logger.Error("AutoRefreshService not found in DI container");
                    await _notificationService.NotifyError("Auto-refresh service not available", "Configuration Error");
                    return false;
                }

                if (Locator.Current.GetService(typeof(IContextMenuRegistry)) is not IContextMenuRegistry contextMenuRegistry)
                {
                    _logger.Error("ContextMenuRegistry not found in DI container");
                    await _notificationService.NotifyError("Context menu registry not available", "Configuration Error");
                    return false;
                }

                if (Locator.Current.GetService(typeof(IContextMenuSettingsService)) is not IContextMenuSettingsService contextMenuSettingsService)
                {
                    _logger.Error("ContextMenuSettingsService not found in DI container");
                    await _notificationService.NotifyError("Context menu settings service not available", "Configuration Error");
                    return false;
                }

                IToolCatalogService? toolCatalogService = Locator.Current.GetService(typeof(IToolCatalogService)) as IToolCatalogService;

                var viewModel = new SettingsDialogViewModel(
                    _userSettings,
                    autoRefreshService,
                    _perforceService,
                    contextMenuRegistry,
                    contextMenuSettingsService,
                    toolCatalogService,
                    _notificationService,
                    _logger);

                var options = new DialogOptions
                {
                    Mode = DialogMode.None,
                    Button = DialogButton.None,
                    CanResize = true,
                    CanDragMove = true,
                    StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                };

                await ShowModalAsync<SettingsDialogView, SettingsDialogViewModel>(viewModel, options);

                var result = viewModel.DialogResult == true;
                if (!result)
                {
                    // Ensure appearance previews are reverted when the dialog is closed without Save
                    // (including window close/title-bar close, not only Cancel command).
                    viewModel.RestoreAppearanceAndAnimationSettings();
                }

                _logger.Debug("Settings dialog closed, saved: {Result}", result);
                return result;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing settings dialog");
                return false;
            }
        }

        public async Task ShowConnectionManagerDialogAsync()
        {
            try
            {
                _logger.Debug("Showing connection manager dialog");

                var content = new ConnectionManagerViewModel(_logger, _notificationService, _connectionManager, this);
                var viewModel = new ConnectionManagerDialogViewModel(_logger, _notificationService, content);

                var options = new DialogOptions
                {
                    Mode = DialogMode.None,
                    Button = DialogButton.None,
                    CanResize = true,
                    CanDragMove = true,
                    StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                };

                await ShowModalAsync<ConnectionManagerDialogView, ConnectionManagerDialogViewModel>(viewModel, options);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing connection manager dialog");
            }
        }

        public async Task<LayoutEditorDialogResult?> ShowCreateLayoutDialogAsync(
            Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null)
        {
            try
            {
                _logger.Debug("Showing create layout dialog");

                var viewModel = new LayoutEditorDialogViewModel(
                    _logger, _notificationService, nameValidator);
                var result = await ShowOverlayDialogWithResultAsync<LayoutEditorDialogView, LayoutEditorDialogViewModel, LayoutEditorDialogResult?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions("Create Layout"),
                    vm => new LayoutEditorDialogResult
                    {
                        IsConfirmed = true,
                        LayoutName = vm.LayoutName,
                        Description = vm.Description,
                        IconKey = vm.SelectedIconKey,
                        IconColor = vm.IconColor,
                        IsDefault = vm.IsDefault
                    }).ConfigureAwait(false);
                if (result != null)
                {
                    _logger.Debug("Create layout dialog confirmed: {LayoutName}, Icon: {IconKey}", result.LayoutName, result.IconKey);
                    return result;
                }

                _logger.Debug("Create layout dialog cancelled");
                return null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing create layout dialog");
                return null;
            }
        }

        public async Task<LayoutEditorDialogResult?> ShowEditLayoutDialogAsync(
            LayoutDefinition layout,
            Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null)
        {
            try
            {
                _logger.Debug("Showing edit layout dialog for {LayoutId}", layout?.Id);

                if (layout == null)
                {
                    _logger.Warning("Cannot edit null layout");
                    return null;
                }

                var viewModel = new LayoutEditorDialogViewModel(
                    _logger, _notificationService, nameValidator);
                viewModel.PopulateForEdit(layout);
                var result = await ShowOverlayDialogWithResultAsync<LayoutEditorDialogView, LayoutEditorDialogViewModel, LayoutEditorDialogResult?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions("Edit Layout"),
                    vm => new LayoutEditorDialogResult
                    {
                        IsConfirmed = true,
                        LayoutName = vm.LayoutName,
                        Description = vm.Description,
                        IconKey = vm.SelectedIconKey,
                        IconColor = vm.IconColor,
                        IsDefault = vm.IsDefault
                    }).ConfigureAwait(false);
                if (result != null)
                {
                    _logger.Debug("Edit layout dialog confirmed: {LayoutName}, Icon: {IconKey}", result.LayoutName, result.IconKey);
                    return result;
                }

                _logger.Debug("Edit layout dialog cancelled");
                return null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing edit layout dialog");
                return null;
            }
        }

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

                bool? result = await ShowDialogWithResultAsync<WorkspaceDetailsDialogView, WorkspaceDetailsDialogViewModel, bool?>(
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

        public async Task<WorkspaceEditorDialogResult?> ShowCreateWorkspaceDialogAsync(string defaultOwner, string defaultHost)
        {
            try
            {
                var content = new WorkspaceEditorViewModel(defaultOwner, defaultHost);
                var viewModel = new WorkspaceEditorDialogViewModel(_logger, _notificationService, content);
                return await ShowOverlayDialogWithResultAsync<WorkspaceEditorDialogView, WorkspaceEditorDialogViewModel, WorkspaceEditorDialogResult?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions("Create Workspace"),
                    vm => vm.BuildResult()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing create workspace dialog");
                return null;
            }
        }

        public async Task<WorkspaceEditorDialogResult?> ShowEditWorkspaceDialogAsync(WorkspaceSpecRecord workspaceSpec)
        {
            try
            {
                var content = new WorkspaceEditorViewModel(workspaceSpec.Owner, workspaceSpec.Host);
                content.PopulateForEdit(workspaceSpec);
                var viewModel = new WorkspaceEditorDialogViewModel(
                    _logger,
                    _notificationService,
                    content);
                return await ShowOverlayDialogWithResultAsync<WorkspaceEditorDialogView, WorkspaceEditorDialogViewModel, WorkspaceEditorDialogResult?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions($"Edit Workspace: {workspaceSpec.Client}"),
                    vm => vm.BuildResult()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing edit workspace dialog");
                return null;
            }
        }

        public async Task<StreamSpecRecord?> ShowStreamSpecDialogAsync(
            StreamSpecRecord spec,
            StreamSpecDialogMode mode)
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

                return await ShowDialogWithResultAsync<StreamSpecDialogView, StreamSpecDialogViewModel, StreamSpecRecord?>(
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

        public async Task<LabelEditorDialogResult?> ShowCreateLabelEditorDialogAsync(string currentUser)
        {
            try
            {
                var viewModel = new LabelEditorDialogViewModel(
                    _logger,
                    _notificationService,
                    currentUser,
                    LabelEditorMode.Create);
                return await ShowOverlayDialogWithResultAsync<LabelEditorDialogView, LabelEditorDialogViewModel, LabelEditorDialogResult?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions("Create Label"),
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

        public async Task<LabelEditorDialogResult?> ShowEditLabelEditorDialogAsync(LabelSpecRecord spec, string currentUser)
        {
            try
            {
                var viewModel = new LabelEditorDialogViewModel(
                    _logger,
                    _notificationService,
                    currentUser,
                    LabelEditorMode.Edit,
                    spec);
                return await ShowOverlayDialogWithResultAsync<LabelEditorDialogView, LabelEditorDialogViewModel, LabelEditorDialogResult?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions($"Edit Label: {spec.Label}"),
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

                var viewModel = new LabelEditorDialogViewModel(
                    _logger,
                    _notificationService,
                    currentUser,
                    LabelEditorMode.Clone,
                    clonedSpec);
                return await ShowOverlayDialogWithResultAsync<LabelEditorDialogView, LabelEditorDialogViewModel, LabelEditorDialogResult?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions($"Clone Label: {sourceSpec.Label}"),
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

        public async Task<TagWithLabelDialogResult?> ShowTagWithLabelDialogAsync(TagWithLabelDialogRequest request)
        {
            try
            {
                var viewModel = new TagWithLabelDialogViewModel(_logger, _notificationService, request);
                return await ShowOverlayDialogWithResultAsync<TagWithLabelDialogView, TagWithLabelDialogViewModel, TagWithLabelDialogResult?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions("Tag with Label"),
                    vm => vm.BuildResult()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing Tag with Label dialog");
                return null;
            }
        }

        public async Task<Configuration.HistoryToolSettings?> ShowHistoryToolSettingsDialogAsync(
            Configuration.HistoryToolSettings currentSettings)
        {
            try
            {
                var viewModel = new HistoryToolSettingsDialogViewModel(_logger, _notificationService);
                viewModel.Initialize(currentSettings);
                return await ShowOverlayDialogWithResultAsync<HistoryToolSettingsDialogView, HistoryToolSettingsDialogViewModel, Configuration.HistoryToolSettings?>(
                    viewModel,
                    "LocalHost",
                    CreateCenteredOverlayOptions(viewModel.SettingsTitle),
                    vm => vm.BuildResultSettings()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing history tool settings dialog");
                return null;
            }
        }

        public async Task<CreateReviewDialogResult?> ShowCreateReviewDialogAsync(
            string changeId,
            string description,
            string workspace)
        {
            try
            {
                _logger.Debug("Showing create review dialog for changelist {ChangeId}", changeId);

                var viewModel = new CreateReviewDialogViewModel(
                    _logger,
                    _notificationService,
                    _perforceService,
                    _swarmService,
                    _toolNavigationService);

                // Initialize the dialog with changelist data
                await viewModel.InitializeAsync(changeId, description, workspace);

                var result = await ShowDialogWithResultAsync<CreateReviewDialogView, CreateReviewDialogViewModel, CreateReviewDialogResult?>(
                    viewModel,
                    CreateDialogOptions(canResize: true, canDragMove: true),
                    _ => new CreateReviewDialogResult { IsConfirmed = true }).ConfigureAwait(false);
                if (result != null)
                {
                    _logger.Debug("Create review dialog confirmed");
                    return result;
                }

                _logger.Debug("Create review dialog cancelled");
                return null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing create review dialog");
                return null;
            }
        }

        public async Task<SubmitConfirmationDialogResult?> ShowSubmitConfirmationDialogAsync(
            SubmitConfirmationRequest request)
        {
            try
            {
                _logger.Debug("Showing submit confirmation dialog for changelist {ChangeId}", request.ChangeId);

                var viewModel = new SubmitConfirmationDialogViewModel(
                    _logger,
                    _notificationService,
                    request);

                return await ShowDialogWithResultAsync<SubmitConfirmationDialogView, SubmitConfirmationDialogViewModel, SubmitConfirmationDialogResult?>(
                    viewModel,
                    CreateDialogOptions(canResize: false, canDragMove: true),
                    _ => new SubmitConfirmationDialogResult { Confirmed = true }).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing submit confirmation dialog");
                return null;
            }
        }

        public async Task<bool> ShowExternalToolsDialogAsync()
        {
            try
            {
                _logger.Debug("Showing external tools dialog");

                var externalToolService = Splat.Locator.Current.GetService(typeof(IExternalToolService)) as IExternalToolService;
                if (externalToolService == null)
                {
                    _logger.Error("ExternalToolService not found in DI container");
                    await _notificationService.NotifyError("External tool service not available", "Configuration Error");
                    return false;
                }

                var content = new ExternalToolsViewModel(
                    _logger,
                    _notificationService,
                    externalToolService,
                    this);

                var viewModel = new ExternalToolsDialogViewModel(
                    _logger,
                    _notificationService,
                    content);

                var options = new DialogOptions
                {
                    Mode = DialogMode.None,
                    Button = DialogButton.None,
                    CanResize = true,
                    CanDragMove = true,
                    StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                };

                Show<ExternalToolsDialogView, ExternalToolsDialogViewModel>(viewModel, options);

                var result = viewModel.DialogResult == true;
                _logger.Debug("External tools dialog closed, saved: {Result}", result);
                return result;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing external tools dialog");
                return false;
            }
        }

        public async Task<GetRevisionDialogResult?> ShowGetRevisionDialogAsync(
            IReadOnlyList<string> paths,
            bool isFromHistory = false,
            string? historyChangeId = null)
        {
            try
            {
                _logger.Debug("Showing Get Revision dialog for {PathCount} paths, fromHistory: {FromHistory}",
                    paths.Count, isFromHistory);

                var viewModel = new GetRevisionDialogViewModel(_logger, _notificationService, _perforceService);
                viewModel.Initialize(paths, isFromHistory, historyChangeId);
                return await ShowDialogWithResultAsync<GetRevisionDialogView, GetRevisionDialogViewModel, GetRevisionDialogResult?>(
                    viewModel,
                    CreateDialogOptions(canResize: true, canDragMove: true),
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

        public async Task<ReconcileDialogResult?> ShowReconcileDialogAsync(
            IReadOnlyList<string> localPaths,
            string? preferredChangeId = null)
        {
            try
            {
                _logger.Debug("Showing reconcile dialog for {PathCount} workspace paths", localPaths.Count);

                var viewModel = new ReconcileDialogViewModel(_logger, _notificationService, _perforceService, this);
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

                Show<ReconcileDialogView, ReconcileDialogViewModel>(viewModel, options);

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

        public async Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(
            ChangeRecord sourceChange,
            string? preferredChangeId = null)
        {
            try
            {
                _logger.Debug("Showing undo dialog for submitted changelist {ChangeId}", sourceChange.Change);

                var viewModel = new ChangeUndoDialogViewModel(_logger, _notificationService, _perforceService, this);
                viewModel.Prepare(sourceChange);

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
                        _logger.Error(ex, "Error initializing undo dialog");
                        await _notificationService.NotifyError(ex, "Failed to load undo preview");
                        viewModel.Close();
                    }
                });
                return await ShowDialogWithResultAsync<ChangeUndoDialogView, ChangeUndoDialogViewModel, ChangeUndoDialogResult?>(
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

        public async Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(
            FileHistoryRowViewModel sourceFile,
            string? preferredChangeId = null)
        {
            try
            {
                _logger.Debug("Showing undo dialog for depot file {DepotFile} revision {Revision}",
                    sourceFile.DepotFile,
                    sourceFile.Revision);

                var viewModel = new ChangeUndoDialogViewModel(_logger, _notificationService, _perforceService, this);
                viewModel.Prepare(sourceFile);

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
                        _logger.Error(ex, "Error initializing file undo dialog");
                        await _notificationService.NotifyError(ex, "Failed to load undo preview");
                        viewModel.Close();
                    }
                });
                return await ShowDialogWithResultAsync<ChangeUndoDialogView, ChangeUndoDialogViewModel, ChangeUndoDialogResult?>(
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

        public async Task<PendingChangelistPickerResult?> ShowPendingChangelistPickerAsync(
            PendingChangelistPickerRequest request)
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
                return await ShowDialogWithResultAsync<PendingChangelistPickerDialogView, PendingChangelistPickerDialogViewModel, PendingChangelistPickerResult?>(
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

        public async Task ShowIconEditorDialogAsync()
        {
            try
            {
                _logger.Debug("Showing icon editor dialog");

                var userSettings = Splat.Locator.Current.GetService(typeof(UserSettings)) as UserSettings;
                var uiCustomizationService = Splat.Locator.Current.GetService(typeof(IUiCustomizationService)) as IUiCustomizationService;
                if (userSettings == null || uiCustomizationService == null)
                {
                    _logger.Error("Required services not found in DI container for icon editor");
                    await _notificationService.NotifyError("Icon editor services not available", "Configuration Error");
                    return;
                }

                var viewModel = new IconEditorDialogViewModel(
                    _logger, _notificationService, userSettings, uiCustomizationService);

                var options = new DialogOptions
                {
                    Mode = DialogMode.None,
                    Button = DialogButton.None,
                    CanResize = true,
                    CanDragMove = true,
                    StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                };

                await ShowModalAsync<IconEditorDialogView, IconEditorDialogViewModel>(viewModel, options);
                _logger.Debug("Icon editor dialog closed");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing icon editor dialog");
            }
        }

        public async Task ShowProgressQueueDialogAsync(ProgressQueueViewModel progressQueueViewModel)
        {
            if (progressQueueViewModel is null)
            {
                throw new ArgumentNullException(nameof(progressQueueViewModel));
            }

            lock (_progressDialogGate)
            {
                if (ReferenceEquals(_activeProgressDialogQueue, progressQueueViewModel))
                {
                    return;
                }

                _activeProgressDialogQueue = progressQueueViewModel;
            }

            try
            {
                _logger.Debug("Showing progress queue dialog");

                var viewModel = new ProgressQueueDialogViewModel(_logger, _notificationService, progressQueueViewModel);

                void OnQueueEmptied(object? sender, EventArgs e)
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (!progressQueueViewModel.CanShowDetails)
                        {
                            viewModel.Close();
                        }
                    });
                }

                progressQueueViewModel.QueueEmptied += OnQueueEmptied;

                try
                {
                    var options = new DialogOptions
                    {
                   
                        Mode = DialogMode.None,
                        Button = DialogButton.None,
                        CanResize = false,
                        StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner,
                        CanDragMove = true,
                        IsCloseButtonVisible = true
                    };

                    Show<ProgressQueueDialogView, ProgressQueueDialogViewModel>(
                        viewModel,
                        options);
                }
                finally
                {
                    progressQueueViewModel.QueueEmptied -= OnQueueEmptied;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing progress queue dialog");
                await _notificationService.NotifyError(ex, "Failed to show progress details");
            }
            finally
            {
                lock (_progressDialogGate)
                {
                    if (ReferenceEquals(_activeProgressDialogQueue, progressQueueViewModel))
                    {
                        _activeProgressDialogQueue = null;
                    }
                }
            }
        }

        public async Task<ApproveReviewDialogResult?> ShowApproveReviewDialogAsync(int reviewId)
        {
            try
            {
                _logger.Debug("Showing approve review dialog for review {ReviewId}", reviewId);

                var viewModel = new ApproveReviewDialogViewModel(_logger, _notificationService, reviewId);

                return await ShowDialogWithResultAsync<ApproveReviewDialogView, ApproveReviewDialogViewModel, ApproveReviewDialogResult?>(
                    viewModel,
                    CreateDialogOptions("Approve Review", canResize: false),
                    vm => new ApproveReviewDialogResult(
                        Confirmed: true,
                        Message: string.IsNullOrWhiteSpace(vm.Message) ? null : vm.Message.Trim())).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing approve review dialog");
                return null;
            }
        }

        public async Task<B4U.Models.Onboarding.OnboardingCompletionResult?> ShowOnboardingDialogAsync(bool isStartup, int initialStepIndex = 0)
        {
            try
            {
                _logger.Debug("Showing onboarding dialog (startup: {IsStartup}, step: {Step})", isStartup, initialStepIndex);

                var onboardingConnectionManagerViewModel = new ConnectionManagerViewModel(_logger, _notificationService, _connectionManager, this)
                {
                    IsEmbeddedHost = true
                };

                var onboardingExternalToolsViewModel = new ExternalToolsViewModel(
                    _logger,
                    _notificationService,
                    Locator.Current.GetService<IExternalToolService>()!,
                    this)
                {
                    IsEmbeddedHost = true
                };

                if (Locator.Current.GetService(typeof(IAutoRefreshService)) is not IAutoRefreshService autoRefreshService ||
                    Locator.Current.GetService(typeof(IContextMenuRegistry)) is not IContextMenuRegistry contextMenuRegistry ||
                    Locator.Current.GetService(typeof(IContextMenuSettingsService)) is not IContextMenuSettingsService contextMenuSettingsService)
                {
                    _logger.Error("Required settings services were not found in DI container");
                    await _notificationService.NotifyError("Settings services not available", "Configuration Error");
                    return null;
                }

                var appearanceSettingsViewModel = new SettingsDialogViewModel(
                    _userSettings,
                    autoRefreshService,
                    _perforceService,
                    contextMenuRegistry,
                    contextMenuSettingsService,
                    Locator.Current.GetService(typeof(IToolCatalogService)) as IToolCatalogService,
                    _notificationService,
                    _logger);

                var viewModel = new OnboardingDialogViewModel(
                    _logger,
                    _notificationService,
                    _userSettings,
                    onboardingConnectionManagerViewModel,
                    onboardingExternalToolsViewModel,
                    appearanceSettingsViewModel,
                    Locator.Current.GetService<IDocumentationService>()!,
                    isStartup,
                    initialStepIndex);

                await ShowOverlayModalAsync<OnboardingDialogView, OnboardingDialogViewModel>(
                    viewModel,
                    MainWindowViewModel.LocalHost,
                    CreateCenteredOverlayOptions("Welcome To B4U")).ConfigureAwait(false);

                return viewModel.Result ?? new B4U.Models.Onboarding.OnboardingCompletionResult
                {
                    Skipped = true
                };
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing onboarding dialog");
                await _notificationService.NotifyError(ex, "Failed to show onboarding");
                return null;
            }
        }

        #endregion

        private static DialogOptions CreateDialogOptions(string? title = null, bool canResize = false, bool canDragMove = false)
        {
            return new DialogOptions
            {
                Title = title,
                Mode = DialogMode.None,
                Button = DialogButton.None,
                CanResize = canResize,
                CanDragMove = canDragMove,
                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
            };
        }

        private static OverlayDialogOptions CreateCenteredOverlayOptions(string title)
        {
            return new OverlayDialogOptions
            {
                Title = title,
                HorizontalAnchor = HorizontalPosition.Center,
                VerticalAnchor = VerticalPosition.Center,
                CanLightDismiss = true,
                CanDragMove = true,
                IsCloseButtonVisible = true
            };
        }

        private async Task<TResult?> ShowDialogWithResultAsync<TView, TViewModel, TResult>(
            TViewModel viewModel,
            DialogOptions options,
            Func<TViewModel, TResult> mapResult)
            where TView : UserControl, new()
            where TViewModel : DialogViewModelBase
        {
            await ShowModalAsync<TView, TViewModel>(viewModel, options).ConfigureAwait(false);
            return viewModel.DialogResult == true ? mapResult(viewModel) : default;
        }

        private async Task<TResult?> ShowOverlayDialogWithResultAsync<TView, TViewModel, TResult>(
            TViewModel viewModel,
            string? hostId,
            OverlayDialogOptions options,
            Func<TViewModel, TResult> mapResult)
            where TView : UserControl, new()
            where TViewModel : DialogViewModelBase
        {
            await ShowOverlayModalAsync<TView, TViewModel>(viewModel, hostId, options).ConfigureAwait(false);
            return viewModel.DialogResult == true ? mapResult(viewModel) : default;
        }

        #region File Pickers

        public async Task<string?> ShowOpenFileDialogAsync(string title, IReadOnlyList<string>? filters = null)
        {
            try
            {
                var topLevel = GetTopLevel();
                if (topLevel?.StorageProvider == null)
                {
                    _logger.Warning("StorageProvider not available for file picker");
                    return null;
                }

                var fileTypes = new List<FilePickerFileType>();
                if (filters != null && filters.Count > 0)
                {
                    fileTypes.Add(new FilePickerFileType("Filtered") { Patterns = filters.ToList() });
                }
                fileTypes.Add(FilePickerFileTypes.All);

                var result = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = title,
                    FileTypeFilter = fileTypes,
                    AllowMultiple = false
                });

                return result.Count > 0 ? result[0].Path.LocalPath : null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing file picker dialog");
                return null;
            }
        }

        public async Task<string?> ShowOpenFolderDialogAsync(string title)
        {
            try
            {
                var topLevel = GetTopLevel();
                if (topLevel?.StorageProvider == null)
                {
                    _logger.Warning("StorageProvider not available for folder picker");
                    return null;
                }

                var result = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = title,
                    AllowMultiple = false
                });

                return result.Count > 0 ? result[0].Path.LocalPath : null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing folder picker dialog");
                return null;
            }
        }

        private static TopLevel? GetTopLevel()
        {
            return Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
                ? desktop.MainWindow
                : null;
        }

        #endregion
    }
}
