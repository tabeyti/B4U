using Avalonia.Controls;
using Avalonia.Threading;
using B4U.Diagnostics.ViewModels;

namespace B4U.Diagnostics;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        MainWindowViewModel viewModel = new();
        DataContext = viewModel;
        viewModel.PropertyChanged += (_, e) =>
        {
            if ((e.PropertyName == nameof(MainWindowViewModel.SelectedLogEntry)
                    || e.PropertyName == nameof(MainWindowViewModel.SelectedLogScrollRequest))
                && viewModel.SelectedLogEntry is not null)
            {
                Dispatcher.UIThread.Post(
                    () => LogEntriesListBox.ScrollIntoView(viewModel.SelectedLogEntry),
                    DispatcherPriority.Background);
            }
        };
    }
}
