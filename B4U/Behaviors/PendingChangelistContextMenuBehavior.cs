using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using Splat;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Behaviors;

/// <summary>
/// Shows changelist context menus for pending changelist row items.
/// </summary>
public class PendingChangelistContextMenuBehavior : Behavior<Control>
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
        if (AssociatedObject == null)
        {
            return;
        }

        if (AssociatedObject.DataContext is not ChangelistBrowserEntry pendingItem)
        {
            return;
        }

        if (AssociatedObject.FindAncestorOfType<UserControl>()?.DataContext is not PendingViewModel pendingViewModel)
        {
            return;
        }

        var service = Locator.Current.GetService<IChangelistContextMenuService>();
        if (service == null)
        {
            return;
        }

        IReadOnlyList<object> selectedItems = ResolveSelectedItems(AssociatedObject, pendingItem, pendingViewModel);
        var firstSelectedItem = selectedItems.OfType<ChangelistBrowserEntry>().FirstOrDefault();
        if (firstSelectedItem != null)
        {
            pendingViewModel.SelectedListItem = firstSelectedItem;
        }

        var flyout = service.BuildFor(pendingViewModel, selectedItems);
        flyout.ShowAt(AssociatedObject, true);
        e.Handled = true;
    }

    private static IReadOnlyList<object> ResolveSelectedItems(
        Control rowControl,
        ChangelistBrowserEntry pendingItem,
        PendingViewModel pendingViewModel)
    {
        if (rowControl.FindAncestorOfType<ListBox>() is not { } listBox)
        {
            pendingViewModel.SelectedListItem = pendingItem;
            return [pendingItem];
        }

        if (listBox.SelectedItems == null)
        {
            pendingViewModel.SelectedListItem = pendingItem;
            return [pendingItem];
        }

        bool clickedItemIsAlreadySelected = listBox.SelectedItems.Contains(pendingItem);
        if (!clickedItemIsAlreadySelected)
        {
            listBox.SelectedItems.Clear();
            listBox.SelectedItems.Add(pendingItem);
            pendingViewModel.SelectedListItem = pendingItem;
            return [pendingItem];
        }

        List<object> selectedChangelists = listBox.SelectedItems
            .OfType<ChangelistBrowserEntry>()
            .Cast<object>()
            .ToList();

        if (selectedChangelists.Count == 0)
        {
            pendingViewModel.SelectedListItem = pendingItem;
            return [pendingItem];
        }

        return selectedChangelists;
    }
}
