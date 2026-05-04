using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using Splat;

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

        pendingViewModel.SelectedListItem = pendingItem;

        var flyout = service.BuildFor(pendingViewModel, [pendingItem]);
        flyout.ShowAt(AssociatedObject, true);
        e.Handled = true;
    }
}

