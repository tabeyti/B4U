using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using B4U.Services.Base;
using Splat;

namespace B4U.Behaviors;

/// <summary>
/// Shows changelist context menus for TreeDataGrid-based changelist views.
/// </summary>
public class TreeDataGridChangelistContextMenuBehavior : Behavior<TreeDataGrid>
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

        var service = Locator.Current.GetService<IChangelistContextMenuService>();
        if (service == null)
        {
            return;
        }

        var selectedObjects = AssociatedObject.RowSelection?.SelectedItems?.Cast<object>().ToList() ?? [];
        if (selectedObjects.Count == 0
            && e.Source is Control sourceControl
            && sourceControl.FindAncestorOfType<TreeDataGridRow>() is { } row
            && row.DataContext != null)
        {
            selectedObjects.Add(row.DataContext);
        }

        var contextDataContext = AssociatedObject.DataContext;
        var flyout = service.BuildFor(contextDataContext, selectedObjects);
        flyout.ShowAt(AssociatedObject, true);
        e.Handled = true;
    }
}

