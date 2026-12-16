using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using Splat;

namespace B4U.Behaviors;

/// <summary>
/// Shows the changelist context menu for the selected change in the pending details pane.
/// </summary>
public class PendingChangeDetailsContextMenuBehavior : Behavior<Control>
{
    protected override void OnAttached()
    {
        base.OnAttached();
        if (AssociatedObject != null)
        {
            AssociatedObject.ContextRequested += OnContextRequested;
        }
    }

    protected override void OnDetaching()
    {
        if (AssociatedObject != null)
        {
            AssociatedObject.ContextRequested -= OnContextRequested;
        }

        base.OnDetaching();
    }

    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (AssociatedObject?.DataContext is not PendingChangeDetailsViewModel detailsViewModel)
        {
            return;
        }

        PendingViewModel? pendingViewModel = detailsViewModel.ParentViewModel;
        PendingChangeViewModel? selectedChange = detailsViewModel.SelectedChange;
        if (pendingViewModel == null || selectedChange == null)
        {
            return;
        }

        IChangelistContextMenuService? service = Locator.Current.GetService<IChangelistContextMenuService>();
        if (service == null)
        {
            return;
        }

        ChangelistBrowserEntry syntheticEntry = new(selectedChange, pendingViewModel);
        IReadOnlyList<object> selectedItems = [syntheticEntry];
        pendingViewModel.LoadSelectedChange(selectedChange);

        var flyout = service.BuildFor(pendingViewModel, selectedItems);
        flyout.ShowAt(AssociatedObject, true);
        e.Handled = true;
    }
}
