using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Threading;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using B4U.Models;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using Splat;

namespace B4U.Behaviors;

/// <summary>
/// Opens diff documents on double-tap/double-click for TreeDataGrid file views.
/// Supports batch diffs when multiple files are selected.
/// Shift+single-click triggers preview mode (updates the live preview document).
/// </summary>
public class TreeDataGridDoubleTapDiffBehavior : Behavior<TreeDataGrid>
{
    protected override void OnAttached()
    {
        base.OnAttached();
        if (AssociatedObject != null)
        {
            //AssociatedObject.DoubleTapped += OnDoubleTapped;
            //AssociatedObject.PointerPressed += OnPreviewPointerPressed;
            AssociatedObject.PointerReleased += OnPreviewPointerReleased;
        }
    }

    protected override void OnDetaching()
    {
        if (AssociatedObject != null)
        {
            //AssociatedObject.DoubleTapped -= OnDoubleTapped;
            AssociatedObject.PointerReleased -= OnPreviewPointerReleased;
        }

        base.OnDetaching();
    }

    /// <summary>
    /// Handles Shift+click for preview mode by updating the live preview document.
    /// </summary>
    private void OnPreviewPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (AssociatedObject == null) return;

        var point = e.GetCurrentPoint(AssociatedObject);
        if (!point.Properties.PointerUpdateKind.HasFlag(PointerUpdateKind.LeftButtonReleased)) return;

        // Only handle Alt+click for preview mode.
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Alt)) return;

        object? rowItem = TryGetRowDataContext(e.Source);
        if (rowItem == null) return;

        // Let TreeDataGrid finish its own focus/selection handling first.
        // Running preview dispatch after the click avoids the "first Shift+click only selects"
        // behavior seen when preview work is queued directly from PointerPressed.
        Dispatcher.UIThread.Post(() =>
        {
            IDiffCoordinatorService? diffCoordinatorService = Locator.Current.GetService<IDiffCoordinatorService>();
            if (diffCoordinatorService == null) return;

            DiffRequest? request = CreateDiffRequest(rowItem, AssociatedObject.DataContext);
            if (request != null)
            {
                _ = diffCoordinatorService.ShowDiffRequestAsync(request, usePreviewTab: true);
            }
        }, DispatcherPriority.Input);
    }

    private static object? TryGetRowDataContext(object? eventSource)
    {
        if (eventSource is not Visual sourceVisual)
        {
            return null;
        }

        if (sourceVisual is TreeDataGridRow row)
        {
            return row.DataContext;
        }

        return sourceVisual.FindAncestorOfType<TreeDataGridRow>()?.DataContext;
    }

    private static DiffRequest? CreateDiffRequest(object item, object? gridContext)
    {
        return item switch
        {
            // Opened/Shelved files from Pending view
            PendingFileViewModel openedFile when openedFile.IsShelved && !string.IsNullOrWhiteSpace(openedFile.Change)
                => DiffRequest.ForShelvedFile(openedFile.DepotFile, openedFile.Change, openedFile.Action),

            PendingFileViewModel openedFile
                => DiffRequest.ForPendingFile(openedFile.DepotFile, openedFile.Action),

            // Submitted change files from ChangeDetails view
            DescribeFile describeFile when gridContext is ChangeDetailsViewModel changeDetails && changeDetails.Record != null
                => DiffRequest.ForSubmittedChange(describeFile.DepotFile, changeDetails.Record.Change),

            _ => null
        };
    }
}
