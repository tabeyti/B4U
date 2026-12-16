using Avalonia.Controls;
using Avalonia.Input;
using B4U.ViewModels.Tools.Pending;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools.Pending;

public partial class PendingView : ReactiveUserControl<PendingViewModel>
{
    public PendingView()
    {
        InitializeComponent();
    }

    private void OnGroupHeaderPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // Group headers are expand/collapse affordances only. Handling press here prevents
        // the owning ListBoxItem from entering its pressed/selected visual state.
        e.Handled = true;
    }

    private void OnGroupHeaderTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border border &&
            border.DataContext is ChangeGroupItemEntry groupItem)
        {
            groupItem.ToggleExpansion();
            e.Handled = true;
        }
    }
}
