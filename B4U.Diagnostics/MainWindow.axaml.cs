using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using B4U.Diagnostics.ViewModels;

namespace B4U.Diagnostics;

public sealed partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainWindowViewModel();
        DataContext = _viewModel;
        _viewModel.CopyTextRequested += OnCopyTextRequested;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Closed += OnClosed;
        Loaded += (_, _) =>
        {
            if (_viewModel.SelectedLogEntry is not null)
            {
                LogEntriesListBox.ScrollIntoView(_viewModel.SelectedLogEntry);
            }
        };
    }

    private async void OnCopyTextRequested(object? sender, string text)
    {
        IClipboard? clipboard = Clipboard;
        if (clipboard is not null)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if ((e.PropertyName == nameof(MainWindowViewModel.SelectedLogEntry)
                || e.PropertyName == nameof(MainWindowViewModel.SelectedLogScrollRequest))
            && _viewModel.SelectedLogEntry is not null)
        {
            Dispatcher.UIThread.Post(
                () => LogEntriesListBox.ScrollIntoView(_viewModel.SelectedLogEntry),
                DispatcherPriority.Background);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        Closed -= OnClosed;
        _viewModel.CopyTextRequested -= OnCopyTextRequested;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.Dispose();
        DataContext = null;
    }
}
