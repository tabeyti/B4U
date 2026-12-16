using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Ursa.Controls;

namespace B4U.Services;

/// <summary>
/// Raw Ursa dialog host and file-picker adapter used by dialog coordinators.
/// </summary>
public class DialogService : IDialogHost
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;

    public DialogService(
        Serilog.ILogger logger,
        INotificationService notificationService)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
    }

    /// <inheritdoc />
    public async Task ShowModalAsync<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class
    {
        try
        {
            _logger.Debug("Showing modal dialog: {ViewType} with {ViewModelType}", typeof(TView).Name, typeof(TViewModel).Name);

            await Dialog.ShowCustomAsync<object>(CreateDialogView<TView>(viewModel), viewModel, options: options);

            _logger.Debug("Modal dialog closed: {ViewType}", typeof(TView).Name);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing modal dialog: {ViewType}", typeof(TView).Name);
            await _notificationService.NotifyError(ex, "Failed to show dialog");
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<TResult?> ShowModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, DialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class
    {
        try
        {
            _logger.Debug(
                "Showing modal dialog with result: {ViewType} with {ViewModelType} expecting {ResultType}",
                typeof(TView).Name,
                typeof(TViewModel).Name,
                typeof(TResult).Name);

            TResult? result = await Dialog.ShowCustomAsync<TResult>(CreateDialogView<TView>(viewModel), viewModel, options: options);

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

    /// <inheritdoc />
    public void Show<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class
    {
        try
        {
            _logger.Debug("Showing non-modal dialog: {ViewType} with {ViewModelType}", typeof(TView).Name, typeof(TViewModel).Name);

            Dialog.ShowCustom(CreateDialogView<TView>(viewModel), viewModel, options: options);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing non-modal dialog: {ViewType}", typeof(TView).Name);
            _ = Task.Run(async () => await _notificationService.NotifyError(ex, "Failed to show dialog"));
            throw;
        }
    }

    /// <inheritdoc />
    public async Task ShowOverlayModalAsync<TView, TViewModel>(
        TViewModel viewModel,
        string? hostId = null,
        OverlayDialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class
    {
        try
        {
            _logger.Debug(
                "Showing overlay modal dialog: {ViewType} with {ViewModelType}, host: {HostId}",
                typeof(TView).Name,
                typeof(TViewModel).Name,
                hostId ?? "default");

            await Dispatcher.UIThread.InvokeAsync(async () =>
                await OverlayDialog.ShowCustomAsync<object>(CreateDialogView<TView>(viewModel), viewModel, hostId, options: options));

            _logger.Debug("Overlay modal dialog closed: {ViewType}", typeof(TView).Name);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing overlay modal dialog: {ViewType}", typeof(TView).Name);
            await _notificationService.NotifyError(ex, "Failed to show overlay dialog");
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<TResult?> ShowOverlayModalAsync<TView, TViewModel, TResult>(
        TViewModel viewModel,
        string? hostId = null,
        OverlayDialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class
    {
        try
        {
            _logger.Debug(
                "Showing overlay modal dialog with result: {ViewType} with {ViewModelType} expecting {ResultType}, host: {HostId}",
                typeof(TView).Name,
                typeof(TViewModel).Name,
                typeof(TResult).Name,
                hostId ?? "default");

            TResult? result = await OverlayDialog.ShowCustomAsync<TResult>(CreateDialogView<TView>(viewModel), viewModel, hostId, options: options);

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

    /// <inheritdoc />
    public void ShowOverlay<TView, TViewModel>(
        TViewModel viewModel,
        string? hostId = null,
        OverlayDialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class
    {
        try
        {
            _logger.Debug(
                "Showing non-modal overlay dialog: {ViewType} with {ViewModelType}, host: {HostId}",
                typeof(TView).Name,
                typeof(TViewModel).Name,
                hostId ?? "default");

            OverlayDialog.ShowCustom(CreateDialogView<TView>(viewModel), viewModel, hostId, options: options);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing non-modal overlay dialog: {ViewType}", typeof(TView).Name);
            _ = Task.Run(async () => await _notificationService.NotifyError(ex, "Failed to show overlay dialog"));
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<TResult?> ShowDialogWithResultAsync<TView, TViewModel, TResult>(
        TViewModel viewModel,
        DialogOptions options,
        Func<TViewModel, TResult> mapResult)
        where TView : UserControl, new()
        where TViewModel : DialogViewModelBase
    {
        await ShowModalAsync<TView, TViewModel>(viewModel, options).ConfigureAwait(false);
        return viewModel.DialogResult == true ? mapResult(viewModel) : default;
    }

    /// <inheritdoc />
    public async Task<TResult?> ShowOverlayDialogWithResultAsync<TView, TViewModel, TResult>(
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

    /// <inheritdoc />
    public async Task<string?> ShowOpenFileDialogAsync(string title, IReadOnlyList<string>? filters = null)
    {
        try
        {
            TopLevel? topLevel = GetTopLevel();
            if (topLevel?.StorageProvider == null)
            {
                _logger.Warning("StorageProvider not available for file picker");
                return null;
            }

            List<FilePickerFileType> fileTypes = [];
            if (filters != null && filters.Count > 0)
            {
                fileTypes.Add(new FilePickerFileType("Filtered") { Patterns = filters.ToList() });
            }

            fileTypes.Add(FilePickerFileTypes.All);

            IReadOnlyList<IStorageFile> result = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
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

    /// <inheritdoc />
    public async Task<string?> ShowOpenFolderDialogAsync(string title)
    {
        try
        {
            TopLevel? topLevel = GetTopLevel();
            if (topLevel?.StorageProvider == null)
            {
                _logger.Warning("StorageProvider not available for folder picker");
                return null;
            }

            IReadOnlyList<IStorageFolder> result = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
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

    internal static TView CreateDialogView<TView>(object viewModel) where TView : UserControl, new()
    {
        var view = new TView();
        if (viewModel is not DialogViewModelBase dialog)
        {
            return view;
        }

        Control? host = null;
        view.AttachedToVisualTree += (_, _) =>
        {
            host = (Control?)view.FindAncestorOfType<CustomDialogControl>() ?? TopLevel.GetTopLevel(view) as CustomDialogWindow;
            host?.AddHandler(InputElement.KeyDownEvent, CancelOnEscape, RoutingStrategies.Bubble);
        };
        view.DetachedFromVisualTree += (_, _) =>
        {
            host?.RemoveHandler(InputElement.KeyDownEvent, CancelOnEscape);
            host = null;
        };
        return view;

        void CancelOnEscape(object? sender, KeyEventArgs args)
        {
            if (args.Key != Key.Escape || args.KeyModifiers != KeyModifiers.None)
            {
                return;
            }

            args.Handled = true;
            ICommand cancel = dialog.CancelCommand;
            if (((ICommand)dialog.OKCommand).CanExecute(null) && cancel.CanExecute(null))
            {
                cancel.Execute(null);
            }
        }
    }

    private static TopLevel? GetTopLevel()
    {
        return Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
    }
}
