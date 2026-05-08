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
                await Dialog.ShowCustomModal<TView, TViewModel, object>(viewModel, options: options);
                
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
                
                var result = await Dialog.ShowCustomModal<TView, TViewModel, TResult>(viewModel, options: options);
                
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
                    await OverlayDialog.ShowCustomModal<TView, TViewModel, object>(viewModel, hostId, options: options)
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
                
                var result = await OverlayDialog.ShowCustomModal<TView, TViewModel, TResult>(viewModel, hostId, options: options);
                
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
                
                var options = new DialogOptions
                {
                    Title = title,
                    Mode = DialogMode.None,
                    Button = DialogButton.None,
                    CanResize = false,
                    StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                };

                await ShowModalAsync<InputDialog, InputDialogViewModel>(viewModel, options);
                
                var result = viewModel.DialogResult == true ? viewModel.Value : null;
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

                var options = new OverlayDialogOptions
                {
                    Title = "Create Change Group",
                    HorizontalAnchor = HorizontalPosition.Center,
                    VerticalAnchor = VerticalPosition.Center,
                    CanLightDismiss = true,
                    CanDragMove = true,
                    IsCloseButtonVisible = true
                };

                await ShowOverlayModalAsync<ChangeGroupDialogView, ChangeGroupDialogViewModel>(
                    viewModel, "LocalHost", options);

                if (viewModel.DialogResult == true)
                {
                    var result = new ChangeGroupDialogResult
                    {
                        IsConfirmed = true,
                        GroupName = viewModel.GroupName,
                        Description = viewModel.Description,
                        IsDefault = viewModel.IsDefault,
                        GroupColor = viewModel.GroupColor
                    };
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

                var options = new OverlayDialogOptions
                {
                    Title = "Edit Change Group",
                    HorizontalAnchor = HorizontalPosition.Center,
                    VerticalAnchor = VerticalPosition.Center,
                    CanLightDismiss = true,
                    CanDragMove = true,
                    IsCloseButtonVisible = true
                };

                await ShowOverlayModalAsync<ChangeGroupDialogView, ChangeGroupDialogViewModel>(
                    viewModel, "LocalHost", options);

                if (viewModel.DialogResult == true)
                {
                    var result = new ChangeGroupDialogResult
                    {
                        IsConfirmed = true,
                        GroupName = viewModel.GroupName,
                        Description = viewModel.Description,
                        IsDefault = viewModel.IsDefault,
                        GroupColor = viewModel.GroupColor
                    };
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

                var viewModel = new SettingsDialogViewModel(
                    _userSettings,
                    autoRefreshService,
                    contextMenuRegistry,
                    contextMenuSettingsService,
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

                await ShowModalAsync<SettingsDialogView, SettingsDialogViewModel, bool>(viewModel, options);

                var result = viewModel.DialogResult == true;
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

                var viewModel = new ConnectionManagerDialogViewModel(_logger, _notificationService, _connectionManager);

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

                var options = new OverlayDialogOptions
                {
                    Title = "Create Layout",
                    HorizontalAnchor = HorizontalPosition.Center,
                    VerticalAnchor = VerticalPosition.Center,
                    CanLightDismiss = true,
                    CanDragMove = true,
                    IsCloseButtonVisible = true
                };

                await ShowOverlayModalAsync<LayoutEditorDialogView, LayoutEditorDialogViewModel>(
                    viewModel, "LocalHost", options);

                if (viewModel.DialogResult == true)
                {
                    var result = new LayoutEditorDialogResult
                    {
                        IsConfirmed = true,
                        LayoutName = viewModel.LayoutName,
                        Description = viewModel.Description,
                        IconKey = viewModel.SelectedIconKey,
                        IconColor = viewModel.IconColor,
                        IsDefault = viewModel.IsDefault
                    };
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

                var options = new OverlayDialogOptions
                {
                    Title = "Edit Layout",
                    HorizontalAnchor = HorizontalPosition.Center,
                    VerticalAnchor = VerticalPosition.Center,
                    CanLightDismiss = true,
                    CanDragMove = true,
                    IsCloseButtonVisible = true
                };

                await ShowOverlayModalAsync<LayoutEditorDialogView, LayoutEditorDialogViewModel>(
                    viewModel, "LocalHost", options);

                if (viewModel.DialogResult == true)
                {
                    var result = new LayoutEditorDialogResult
                    {
                        IsConfirmed = true,
                        LayoutName = viewModel.LayoutName,
                        Description = viewModel.Description,
                        IconKey = viewModel.SelectedIconKey,
                        IconColor = viewModel.IconColor,
                        IsDefault = viewModel.IsDefault
                    };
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
                    CanDragMove = true,
                    IsCloseButtonVisible = true
                };

                Show<WorkspaceDetailsDialogView, WorkspaceDetailsDialogViewModel>(
                    viewModel,
                    options);

                return viewModel.EditRequested;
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
                var viewModel = new WorkspaceEditorDialogViewModel(_logger, _notificationService, defaultOwner, defaultHost);
                var options = new OverlayDialogOptions
                {
                    Title = "Create Workspace",
                    HorizontalAnchor = HorizontalPosition.Center,
                    VerticalAnchor = VerticalPosition.Center,
                    CanLightDismiss = true,
                    CanDragMove = true,
                    IsCloseButtonVisible = true
                };

                await ShowOverlayModalAsync<WorkspaceEditorDialogView, WorkspaceEditorDialogViewModel>(
                    viewModel,
                    "LocalHost",
                    options);

                if (viewModel.DialogResult == true)
                {
                    return new WorkspaceEditorDialogResult
                    {
                        IsConfirmed = true,
                        WorkspaceSpec = viewModel.BuildSpec()
                    };
                }

                return null;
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
                var viewModel = new WorkspaceEditorDialogViewModel(
                    _logger,
                    _notificationService,
                    workspaceSpec.Owner,
                    workspaceSpec.Host);
                viewModel.PopulateForEdit(workspaceSpec);

                var options = new OverlayDialogOptions
                {
                    Title = $"Edit Workspace: {workspaceSpec.Client}",
                    HorizontalAnchor = HorizontalPosition.Center,
                    VerticalAnchor = VerticalPosition.Center,
                    CanLightDismiss = true,
                    CanDragMove = true,
                    IsCloseButtonVisible = true
                };

                await ShowOverlayModalAsync<WorkspaceEditorDialogView, WorkspaceEditorDialogViewModel>(
                    viewModel,
                    "LocalHost",
                    options);

                if (viewModel.DialogResult == true)
                {
                    return new WorkspaceEditorDialogResult
                    {
                        IsConfirmed = true,
                        WorkspaceSpec = viewModel.BuildSpec()
                    };
                }

                return null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing edit workspace dialog");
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

                var options = new OverlayDialogOptions
                {
                    Title = viewModel.SettingsTitle,
                    HorizontalAnchor = HorizontalPosition.Center,
                    VerticalAnchor = VerticalPosition.Center,
                    CanLightDismiss = true,
                    CanDragMove = true,
                    IsCloseButtonVisible = true
                };

                await ShowOverlayModalAsync<HistoryToolSettingsDialogView, HistoryToolSettingsDialogViewModel>(
                    viewModel,
                    "LocalHost",
                    options);

                return viewModel.DialogResult == true
                    ? viewModel.BuildResultSettings()
                    : null;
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

                var options = new DialogOptions
                {
                    Mode = DialogMode.None,
                    Button = DialogButton.None,
                    CanResize = true,
                    CanDragMove = true,
                    StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                };

                await ShowModalAsync<CreateReviewDialogView, CreateReviewDialogViewModel>(viewModel, options);

                if (viewModel.DialogResult == true)
                {
                    _logger.Debug("Create review dialog confirmed");
                    return new CreateReviewDialogResult { IsConfirmed = true };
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

                var options = new DialogOptions
                {
                    Mode = DialogMode.None,
                    Button = DialogButton.None,
                    CanResize = false,
                    CanDragMove = true,
                    StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                };

                await ShowModalAsync<SubmitConfirmationDialogView, SubmitConfirmationDialogViewModel>(
                    viewModel,
                    options);

                return viewModel.DialogResult == true
                    ? new SubmitConfirmationDialogResult { Confirmed = true }
                    : null;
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

                var viewModel = new ExternalToolsDialogViewModel(
                    _logger,
                    _notificationService,
                    externalToolService,
                    this);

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

                var options = new DialogOptions
                {
                    Mode = DialogMode.None,
                    Button = DialogButton.None,
                    CanResize = true,
                    CanDragMove = true,
                    StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                };

                await ShowModalAsync<GetRevisionDialogView, GetRevisionDialogViewModel>(viewModel, options);

                if (viewModel.DialogResult == true)
                {
                    return new GetRevisionDialogResult
                    {
                        Confirmed = true,
                        Revision = viewModel.ResultRevision,
                        Options = viewModel.ResultOptions,
                        Paths = paths
                    };
                }

                return null;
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

                await ShowModalAsync<ChangeUndoDialogView, ChangeUndoDialogViewModel>(viewModel, options);

                if (viewModel.DialogResult == true)
                {
                    return new ChangeUndoDialogResult
                    {
                        Confirmed = true,
                        Request = viewModel.ResultRequest
                    };
                }

                return null;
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

                await ShowModalAsync<ChangeUndoDialogView, ChangeUndoDialogViewModel>(viewModel, options);

                if (viewModel.DialogResult == true)
                {
                    return new ChangeUndoDialogResult
                    {
                        Confirmed = true,
                        Request = viewModel.ResultRequest
                    };
                }

                return null;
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

                await ShowModalAsync<PendingChangelistPickerDialogView, PendingChangelistPickerDialogViewModel>(
                    viewModel,
                    options);

                return viewModel.DialogResult == true
                    ? viewModel.Result
                    : null;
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

                    await ShowModalAsync<ProgressQueueDialogView, ProgressQueueDialogViewModel>(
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

        #endregion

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
