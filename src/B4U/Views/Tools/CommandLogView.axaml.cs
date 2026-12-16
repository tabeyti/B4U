using Avalonia.Input;
using B4U.ViewModels.Tools;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools;

public partial class CommandLogView : ReactiveUserControl<CommandLogViewModel>
{
    public CommandLogView()
    {
        InitializeComponent();
        CommandTreeDataGrid.DoubleTapped += OnTreeDataGridDoubleTapped;
        CommandGroupTreeDataGrid.DoubleTapped += OnTreeDataGridDoubleTapped;
        SwarmTreeDataGrid.DoubleTapped += OnTreeDataGridDoubleTapped;
    }

    private void OnTreeDataGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        ViewModel?.ToggleDetailsPanel();
    }
}
