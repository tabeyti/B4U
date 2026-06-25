using Avalonia.Controls;
using B4U.ViewModels.Dialogs.Base;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services.Base;

/// <summary>
/// Shows raw Ursa dialogs for dialog coordinators.
/// </summary>
public interface IDialogHost
{
    /// <summary>
    /// Shows a modal window dialog without expecting a return value.
    /// </summary>
    Task ShowModalAsync<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class;

    /// <summary>
    /// Shows a modal window dialog expecting a return value.
    /// </summary>
    Task<TResult?> ShowModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, DialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class;

    /// <summary>
    /// Shows a non-modal window dialog.
    /// </summary>
    void Show<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class;

    /// <summary>
    /// Shows a modal overlay dialog without expecting a return value.
    /// </summary>
    Task ShowOverlayModalAsync<TView, TViewModel>(
        TViewModel viewModel,
        string? hostId = null,
        OverlayDialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class;

    /// <summary>
    /// Shows a modal overlay dialog expecting a return value.
    /// </summary>
    Task<TResult?> ShowOverlayModalAsync<TView, TViewModel, TResult>(
        TViewModel viewModel,
        string? hostId = null,
        OverlayDialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class;

    /// <summary>
    /// Shows a non-modal overlay dialog.
    /// </summary>
    void ShowOverlay<TView, TViewModel>(
        TViewModel viewModel,
        string? hostId = null,
        OverlayDialogOptions? options = null)
        where TView : UserControl, new()
        where TViewModel : class;

    /// <summary>
    /// Shows a dialog and maps a confirmed dialog ViewModel to a result.
    /// </summary>
    Task<TResult?> ShowDialogWithResultAsync<TView, TViewModel, TResult>(
        TViewModel viewModel,
        DialogOptions options,
        Func<TViewModel, TResult> mapResult)
        where TView : UserControl, new()
        where TViewModel : DialogViewModelBase;

    /// <summary>
    /// Shows an overlay dialog and maps a confirmed dialog ViewModel to a result.
    /// </summary>
    Task<TResult?> ShowOverlayDialogWithResultAsync<TView, TViewModel, TResult>(
        TViewModel viewModel,
        string? hostId,
        OverlayDialogOptions options,
        Func<TViewModel, TResult> mapResult)
        where TView : UserControl, new()
        where TViewModel : DialogViewModelBase;

    /// <summary>
    /// Shows a file picker dialog.
    /// </summary>
    Task<string?> ShowOpenFileDialogAsync(string title, IReadOnlyList<string>? filters = null);

    /// <summary>
    /// Shows a folder picker dialog.
    /// </summary>
    Task<string?> ShowOpenFolderDialogAsync(string title);
}
