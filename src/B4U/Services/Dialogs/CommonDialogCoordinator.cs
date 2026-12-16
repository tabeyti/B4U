using Avalonia.Threading;
using B4U.Configuration;
using B4U.Models;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Dialogs.Base;
using B4U.Views.Dialogs;
using B4U.Views.Dialogs.Base;
using System;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Dialogs;

/// <summary>
/// Coordinates generic and application-structure dialogs.
/// </summary>
public sealed class CommonDialogCoordinator : ICommonDialogCoordinator
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly IDialogHost _host;
    private ProgressQueueViewModel? _activeProgressDialogQueue;
    private readonly object _progressDialogGate = new();

    public CommonDialogCoordinator(
        Serilog.ILogger logger,
        INotificationService notificationService,
        IDialogHost host)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <inheritdoc />
    public async Task<bool> ShowConfirmationAsync(string message, string title = "Confirm", MessageBoxIcon icon = MessageBoxIcon.None)
    {
        try
        {
            _logger.Debug("Showing confirmation dialog: {Title} - {Message}", title, message);
            MessageBoxResult result = await MessageBox.ShowAsync(message, title, icon: icon, button: MessageBoxButton.YesNo);
            _logger.Debug("Confirmation dialog result: {Result}", result);
            return result.Equals(MessageBoxResult.Yes);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing confirmation dialog");
            return false;
        }
    }

    /// <inheritdoc />
    public async Task ShowMessageAsync(string message, string title = "Information")
    {
        try
        {
            _logger.Debug("Showing message dialog: {Title} - {Message}", title, message);

            var viewModel = new ConfirmationDialogViewModel(message, title, _logger, _notificationService)
            {
                ConfirmButtonText = "OK",
                CancelButtonText = string.Empty
            };

            var options = new DialogOptions
            {
                Title = title,
                Mode = DialogMode.None,
                Button = DialogButton.None,
                CanResize = false,
                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
            };

            await _host.ShowModalAsync<ConfirmationDialog, ConfirmationDialogViewModel>(viewModel, options);

            _logger.Debug("Message dialog closed");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing message dialog");
            await _notificationService.NotifyError(ex, "Failed to show message");
        }
    }

    /// <inheritdoc />
    public async Task<string?> ShowInputAsync(string prompt, string title = "Input", string? defaultValue = null)
    {
        try
        {
            _logger.Debug("Showing input dialog: {Title} - {Prompt}", title, prompt);

            var viewModel = new InputDialogViewModel(prompt, title, _logger, _notificationService)
            {
                Value = defaultValue ?? string.Empty
            };

            string? result = await _host.ShowDialogWithResultAsync<InputDialog, InputDialogViewModel, string?>(
                viewModel,
                DialogOptionsFactory.CreateDialogOptions(title, canResize: false),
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

    /// <inheritdoc />
    public async Task<ChangeGroupDialogResult?> ShowCreateChangeGroupDialogAsync(
        Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null)
    {
        try
        {
            _logger.Debug("Showing create change group dialog");

            var viewModel = new ChangeGroupDialogViewModel(_logger, _notificationService, titleValidator);

            ChangeGroupDialogResult? result = await _host.ShowOverlayDialogWithResultAsync<ChangeGroupDialogView, ChangeGroupDialogViewModel, ChangeGroupDialogResult?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions("Create Change Group"),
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

    /// <inheritdoc />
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

            var viewModel = new ChangeGroupDialogViewModel(_logger, _notificationService, titleValidator);
            viewModel.PopulateForEdit(groupId, groupName, description, borderColor);

            ChangeGroupDialogResult? result = await _host.ShowOverlayDialogWithResultAsync<ChangeGroupDialogView, ChangeGroupDialogViewModel, ChangeGroupDialogResult?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions("Edit Change Group"),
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

    /// <inheritdoc />
    public async Task<LayoutEditorDialogResult?> ShowCreateLayoutDialogAsync(
        Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null)
    {
        try
        {
            _logger.Debug("Showing create layout dialog");

            var viewModel = new LayoutEditorDialogViewModel(_logger, _notificationService, nameValidator);
            LayoutEditorDialogResult? result = await _host.ShowOverlayDialogWithResultAsync<LayoutEditorDialogView, LayoutEditorDialogViewModel, LayoutEditorDialogResult?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions("Create Layout"),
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

    /// <inheritdoc />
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

            var viewModel = new LayoutEditorDialogViewModel(_logger, _notificationService, nameValidator);
            viewModel.PopulateForEdit(layout);
            LayoutEditorDialogResult? result = await _host.ShowOverlayDialogWithResultAsync<LayoutEditorDialogView, LayoutEditorDialogViewModel, LayoutEditorDialogResult?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions("Edit Layout"),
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

    /// <inheritdoc />
    public async Task<HistoryToolSettings?> ShowHistoryToolSettingsDialogAsync(HistoryToolSettings currentSettings)
    {
        try
        {
            var viewModel = new HistoryToolSettingsDialogViewModel(_logger, _notificationService);
            viewModel.Initialize(currentSettings);
            return await _host.ShowOverlayDialogWithResultAsync<HistoryToolSettingsDialogView, HistoryToolSettingsDialogViewModel, HistoryToolSettings?>(
                viewModel,
                "LocalHost",
                DialogOptionsFactory.CreateCenteredOverlayOptions(viewModel.SettingsTitle),
                vm => vm.BuildResultSettings()).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing history tool settings dialog");
            return null;
        }
    }

    /// <inheritdoc />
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

                _host.Show<ProgressQueueDialogView, ProgressQueueDialogViewModel>(viewModel, options);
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
}
