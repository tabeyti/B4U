using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using B4U.Common;
using B4U.Models;
using B4U.Services.Base;
using B4U.ViewModels;
using Splat;

namespace B4U.Behaviors;

/// <summary>
/// Simplified generic drag behavior for TreeDataGrid that demonstrates the service-based approach.
/// This is a working prototype that can be expanded with more features.
/// </summary>
public sealed class TreeDataGridDragBehavior : Behavior<TreeDataGrid>
{
    #region Styled Properties

    /// <summary>
    /// Unique identifier for this TreeDataGrid control (e.g., "ShelvedFiles", "OpenedFiles").
    /// </summary>
    public static readonly StyledProperty<string> ControlIdProperty =
        AvaloniaProperty.Register<TreeDataGridDragBehavior, string>(nameof(ControlId), string.Empty);

    /// <summary>
    /// Whether this control can be a drop target for external drag operations.
    /// </summary>
    public string ControlId
    {
        get => GetValue(ControlIdProperty);
        set => SetValue(ControlIdProperty, value);
    }

    /// <summary>
    /// Width of the drag preview adorner when not sizing from the dragged row.
    /// </summary>
    public static readonly StyledProperty<double> PreviewWidthProperty =
        AvaloniaProperty.Register<TreeDataGridDragBehavior, double>(nameof(PreviewWidth), 180d);

    public double PreviewWidth
    {
        get => GetValue(PreviewWidthProperty);
        set => SetValue(PreviewWidthProperty, value);
    }

    /// <summary>
    /// Height of the drag preview adorner when not sizing from the dragged row.
    /// </summary>
    public static readonly StyledProperty<double> PreviewHeightProperty =
        AvaloniaProperty.Register<TreeDataGridDragBehavior, double>(nameof(PreviewHeight), 30d);

    public double PreviewHeight
    {
        get => GetValue(PreviewHeightProperty);
        set => SetValue(PreviewHeightProperty, value);
    }

    /// <summary>
    /// Whether the drag preview should match the dragged row size.
    /// </summary>
    public static readonly StyledProperty<bool> SizePreviewFromDraggedRowProperty =
        AvaloniaProperty.Register<TreeDataGridDragBehavior, bool>(nameof(SizePreviewFromDraggedRow), false);

    public bool SizePreviewFromDraggedRow
    {
        get => GetValue(SizePreviewFromDraggedRowProperty);
        set => SetValue(SizePreviewFromDraggedRowProperty, value);
    }

    #endregion

    #region Private Fields

    private IDragDropService? _dragDropService;
    private bool _isDragging = false;
    private Point _startPosition;
    private IPointer? _capturedPointer;
    
    // Visual feedback components
    private TreeDataGridRow? _draggedRow;
    private int _dragIndex;
    private Border? _placeholder;
    private Border? _dragPreview;
    private AdornerLayer? _adornerLayer;
    private bool _isDragStarted = false;
    
    // Multi-selection support
    private List<object> _selectedItems = new();
    private List<int> _selectedIndices = new();
    private List<TreeDataGridRow> _selectedRows = new();
    
    private const double MinDragDistance = 5.0;
    private static readonly IBrush FallbackPreviewBackground = new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2), 0.85);
    private static readonly IBrush FallbackPreviewBorder = new SolidColorBrush(Color.FromRgb(0x2E, 0x5C, 0x8A), 0.95);
    private static readonly IBrush FallbackPreviewForeground = Brushes.White;

    #endregion

    #region Behavior Lifecycle

    protected override void OnAttached()
    {
        base.OnAttached();

        if (AssociatedObject == null) return;

        _dragDropService = Locator.Current.GetService<IDragDropService>();

        AssociatedObject.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
        AssociatedObject.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
        AssociatedObject.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
    }

    protected override void OnDetaching()
    {
        CleanupDragOperation();

        if (AssociatedObject != null)
        {
            AssociatedObject.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
            AssociatedObject.RemoveHandler(InputElement.PointerMovedEvent, OnPointerMoved);
            AssociatedObject.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerReleased);
        }

        base.OnDetaching();
    }

    #endregion

    #region Drag Operation Event Handlers

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (AssociatedObject?.Source is not ITreeDataGridSource source)
            return;

        // Check if click is on an expander/toggle button - if so, don't initiate drag
        if (IsClickOnExpander(e))
            return;

        _startPosition = e.GetPosition(AssociatedObject);
        _capturedPointer = e.Pointer;
        _isDragging = false;
        _isDragStarted = false;

        // Find the row that was clicked
        var hitRow = GetRowAtPosition(_startPosition);
        if (hitRow != null)
        {
            _draggedRow = hitRow;
            _dragIndex = GetRowIndex(hitRow);
            
            // Capture current selection state
            CaptureSelectedItems();
        }
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_capturedPointer == null || _draggedRow == null || AssociatedObject?.Source is not ITreeDataGridSource source)
            return;

        // Only respond to moves for the captured pointer - check if captured element is within our TreeDataGrid
        if (_capturedPointer.Captured == null || 
            (_capturedPointer.Captured != AssociatedObject && !IsWithinTreeDataGrid(_capturedPointer.Captured)))
            return;

        var currentPosition = e.GetPosition(AssociatedObject);
        var delta = currentPosition - _startPosition;

        // Check if drag has actually started
        if (!_isDragStarted && Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y) < MinDragDistance)
            return;

        if (!_isDragStarted)
        {
            StartDragOperation();
        }

        if (_isDragStarted)
        {
            UpdateDragVisualFeedback(currentPosition, delta);
            UpdateDropTargetDetection(currentPosition);
        }
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_isDragging)
        {
            CompleteDragOperation(e.GetPosition(AssociatedObject));
        }

        CleanupDragOperation();
    }

    #endregion

    #region Drag Operation Logic

    private void StartDragOperation()
    {
        if (AssociatedObject?.Source is not ITreeDataGridSource source || _dragDropService == null || _draggedRow == null)
            return;

        _isDragStarted = true;
        _isDragging = true;

        _capturedPointer?.Capture(AssociatedObject);

        _adornerLayer = AdornerLayer.GetAdornerLayer(AssociatedObject);

        // Apply visual feedback to dragged rows
        foreach (var row in _selectedRows)
        {
            if (null == row) continue;
            row.Classes.Add("dragging");
            row.Opacity = 0.3; // Make original rows semi-transparent
        }

        CreateDragPreview();

        var draggedItems = GetCurrentDraggedItems();

        _dragDropService.NotifyDragStarted(AssociatedObject, ControlId, draggedItems);

        // Show drop zone indicators for valid targets via centralized service
        _dragDropService.UpdateDropZoneVisibility(ControlId, draggedItems, true);

        Console.WriteLine($"Started drag operation on {ControlId}");
    }

    private async void CompleteDragOperation(Point releasePosition)
    {
        if (AssociatedObject?.Source is not ITreeDataGridSource source || _dragDropService == null)
            return;

        try
        {
            // Get drop target at release position (ensure fresh detection)
            var dropTarget = GetDropTargetAtPosition(releasePosition);
            var draggedItems = GetCurrentDraggedItems();

            if (dropTarget.targetId != null && dropTarget.targetId != ControlId)
            {
                // Cross-control drop - create operation and execute via service
                var operation = new DragDropOperation
                {
                    SourceId = ControlId,
                    TargetId = dropTarget.targetId,
                    DraggedItems = draggedItems,
                    SourceControl = AssociatedObject,
                    TargetControl = dropTarget.targetControl ?? AssociatedObject,
                    SourceDataContext = AssociatedObject.DataContext,
                    TargetDataContext = ResolveTargetDataContext(dropTarget.targetControl, releasePosition),
                    OperationType = DragDropOperationType.Move
                };

                var result = await _dragDropService.ExecuteOperationAsync(operation);

                Console.WriteLine($"Drop operation result: {result.Success} - {result.Data}");

                _dragDropService.NotifyDragEnded(AssociatedObject, ControlId, result.Success, dropTarget.targetControl, dropTarget.targetId);
            }
            else if (dropTarget.targetId == ControlId)
            {
                // Internal reordering - for now just log it
                Console.WriteLine($"Internal reordering within {ControlId}");
                _dragDropService.NotifyDragEnded(AssociatedObject, ControlId, true, AssociatedObject, ControlId);
            }
            else
            {
                // No valid drop target
                Console.WriteLine("No valid drop target");
                _dragDropService.NotifyDragEnded(AssociatedObject, ControlId, false);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Drag operation failed: {ex.Message}");
            _dragDropService?.NotifyDragEnded(AssociatedObject, ControlId, false);
        }
    }

    #endregion

    #region External Drag Operation Handling

    private void OnExternalDragStarted(object? sender, DragStartedEventArgs e)
    {
        if (e.SourceControl == AssociatedObject)
            return; // This is our own drag operation

        // Check if we can accept this drag
        if (_dragDropService?.IsValidDropTarget(e.SourceId, ControlId, e.DraggedItems) == true)
        {
            Console.WriteLine($"{ControlId} can accept drag from {e.SourceId}");
            // In a full implementation, we'd show visual drop zone indicator here
        }
    }

    private void OnExternalDragEnded(object? sender, DragEndedEventArgs e)
    {
        // Hide any drop zone indicators
        Console.WriteLine($"External drag ended - success: {e.Success}");
    }

    #endregion

    #region Helper Methods

    private object[] GetCurrentDraggedItems()
    {
        // Return the data items captured from the TreeDataGrid selection
        return _selectedItems.ToArray();
    }

    private void CreateDragPreview()
    {
        if (_draggedRow == null || _adornerLayer == null)
            return;

        var previewWidth = PreviewWidth;
        var previewHeight = PreviewHeight;
        if (SizePreviewFromDraggedRow)
        {
            previewWidth = _draggedRow.Bounds.Width > 1 ? _draggedRow.Bounds.Width : PreviewWidth;
            previewHeight = _draggedRow.Bounds.Height > 1 ? _draggedRow.Bounds.Height : PreviewHeight;
        }
        var brushes = ResolvePreviewBrushes();

        // Create a visual clone/preview of the dragged content
        var clone = new Border
        {
            Width = previewWidth,
            Height = previewHeight,
            Background = brushes.Background,
            BorderBrush = brushes.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false
        };

        // Add text indicator showing count of dragged rows.
        var itemCount = Math.Max(1, _selectedItems.Count);
        var text = itemCount == 1 ? "Moving 1 row..." : $"Moving {itemCount} rows...";
        
        var textBlock = new TextBlock
        {
            Text = text,
            Foreground = brushes.Foreground,
            FontSize = ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeRegular, 12),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        
        clone.Child = textBlock;
        _dragPreview = clone;
        
        _adornerLayer.Children.Add(_dragPreview);
    }

    private void UpdateDragVisualFeedback(Point currentPosition, Vector delta)
    {
        if (_dragPreview == null || _adornerLayer == null || _draggedRow == null || AssociatedObject == null)
            return;

        // Convert TreeDataGrid coordinates to adorner layer coordinates
        var gridTopLeft = AssociatedObject.TranslatePoint(new Point(0, 0), _adornerLayer);
        if (gridTopLeft != null)
        {
            // Keep the lightweight preview anchored near the pointer.
            Canvas.SetLeft(_dragPreview, gridTopLeft.Value.X + currentPosition.X + 8);
            Canvas.SetTop(_dragPreview, gridTopLeft.Value.Y + currentPosition.Y + 8);
        }
    }

    private string? _currentHighlightedTarget = null;

    private void UpdateDropTargetDetection(Point currentPosition)
    {
        // Check if we're still over our own control (internal drag)
        bool isInternalDrag = AssociatedObject?.Bounds.Contains(currentPosition) == true;
        
        // Get the drop target at current position
        var dropTarget = GetDropTargetAtPosition(currentPosition);
        var targetId = dropTarget.targetId;
        
        // Update highlighting based on current target
        if (targetId != _currentHighlightedTarget)
        {
            // Unhighlight previous target
            if (_currentHighlightedTarget != null)
            {
                _dragDropService?.HighlightDropTarget(_currentHighlightedTarget, false);
            }
            
            // Highlight new target if it's valid and different from source
            if (targetId != null && targetId != ControlId)
            {
                _dragDropService?.HighlightDropTarget(targetId, true);
            }
            
            _currentHighlightedTarget = targetId != ControlId ? targetId : null;
        }

        if (dropTarget.targetControl != null && dropTarget.targetId != ControlId)
        {
            UpdateTargetDropPosition(dropTarget.targetControl, currentPosition);
        }
    }


    private (Control? targetControl, string? targetId) GetDropTargetAtPosition(Point position)
    {
        if (IsInternalDrag(position))
        {
            return (AssociatedObject, ControlId);
        }

        // Check registered drop targets with actual position-based detection
        var registeredTargets = _dragDropService?.GetRegisteredDropTargets();
        if (registeredTargets != null)
        {
            var draggedItems = GetCurrentDraggedItems();
            
            foreach (var kvp in registeredTargets)
            {
                var control = kvp.Value;
                var targetId = kvp.Key;
                
                if (control != AssociatedObject && control.IsVisible)
                {
                    // Check if this target can accept our drag
                    if (_dragDropService?.IsValidDropTarget(ControlId, targetId, draggedItems) ?? false)
                    {
                        // Do simple bounds checking to see if position is over this control
                        try
                        {
                            var controlPosition = AssociatedObject?.TranslatePoint(position, control);
                            if (controlPosition != null && control.Bounds.Contains(controlPosition.Value))
                            {
                                return (control, targetId);
                            }
                        }
                        catch
                        {
                            // If coordinate transformation fails, fall back to simple visibility check
                            // This makes it more reliable than GetSpecificDropTargetAtPosition
                            return (control, targetId);
                        }
                    }
                }
            }
        }

        return (null, null);
    }

    private (Control? targetControl, string? targetId) GetSpecificDropTargetAtPosition(Point position)
    {
        if (_dragDropService == null || AssociatedObject == null)
            return (null, null);

        var registeredTargets = _dragDropService.GetRegisteredDropTargets();
        var draggedItems = GetCurrentDraggedItems();

        // Use hit testing approach
        try
        {
            // Get the parent view (typically MainWindow or similar) for hit testing
            var visualRoot = TopLevel.GetTopLevel(AssociatedObject);
            if (visualRoot is not IInputElement parentView || visualRoot is not Visual parentVisual)
                return (null, null);

            // Convert position to global coordinates for hit testing
            var globalPosition = AssociatedObject.TranslatePoint(position, parentVisual) ?? position;

            // Perform hit test to find what control is at this position
            var hitControl = parentView.InputHitTest(globalPosition);
            
            if (hitControl is Visual hitVisual)
            {
                // Check each registered target to see if the hit visual is within it
                foreach (var kvp in registeredTargets)
                {
                    var targetControl = kvp.Value;
                    var targetId = kvp.Key;

                    // Skip our own control
                    if (targetControl == AssociatedObject)
                        continue;

                    // Check if this target can accept our drag
                    if (!_dragDropService.IsValidDropTarget(ControlId, targetId, draggedItems))
                        continue;

                    // Check if the hit visual is within the target control
                    if (IsVisualWithinControl(hitVisual, targetControl))
                    {
                        return (targetControl, targetId);
                    }
                }
            }
        }
        catch
        {
            // Ignore hit testing errors
        }

        return (null, null);
    }

    private bool IsVisualWithinControl(Visual hitVisual, Control targetControl)
    {
        // Walk up the visual tree to see if we find the target control
        var current = hitVisual;
        while (current != null)
        {
            if (current == targetControl)
                return true;
            current = current.GetVisualParent();
        }
        return false;
    }

    private object? ResolveTargetDataContext(Control? targetControl, Point sourcePosition)
    {
        if (targetControl == null || AssociatedObject == null)
        {
            return targetControl?.DataContext;
        }

        IDropTargetVisualBehavior? behavior = GetDropTargetVisualBehavior(targetControl);
        return behavior?.ResolveDropDataContext(AssociatedObject, sourcePosition)
            ?? targetControl.DataContext;
    }

    private void UpdateTargetDropPosition(Control targetControl, Point sourcePosition)
    {
        if (AssociatedObject == null)
        {
            return;
        }

        GetDropTargetVisualBehavior(targetControl)?.UpdateDropPosition(AssociatedObject, sourcePosition);
    }

    private static IDropTargetVisualBehavior? GetDropTargetVisualBehavior(Control targetControl)
    {
        var behaviors = Interaction.GetBehaviors(targetControl);
        return behaviors?.OfType<IDropTargetVisualBehavior>().FirstOrDefault();
    }

    /// <summary>
    /// Check if the pointer event occurred on an expander/toggle button.
    /// This allows tree expansion to work normally without initiating drag.
    /// </summary>
    private bool IsClickOnExpander(PointerPressedEventArgs e)
    {
        if (e.Source is not Visual sourceVisual)
            return false;

        // Walk up the visual tree to check for expander-related controls
        var current = sourceVisual;
        while (current != null)
        {
            // Check for common expander control types
            if (current is ToggleButton or Expander)
                return true;

            // Check for TreeDataGridExpanderCell which contains the expander
            if (current.GetType().Name.Contains("Expander", StringComparison.OrdinalIgnoreCase))
                return true;

            // Stop at the row level - don't go higher
            if (current is TreeDataGridRow)
                break;

            current = current.GetVisualParent();
        }

        return false;
    }

    private void CleanupDragOperation()
    {
        _isDragging = false;
        _isDragStarted = false;
        
        // Clean up visual feedback
        if (_draggedRow != null)
        {
            foreach (var row in _selectedRows)
            {
                if (null == row) continue;
                row.Classes.Remove("dragging");
                row.Opacity = 1.0; // Reset opacity
            }
        }
        
        // Remove drag preview
        if (_dragPreview != null)
        {
            _adornerLayer?.Children.Remove(_dragPreview);
            _dragPreview = null;
        }
        
        // Remove placeholder
        if (_placeholder != null)
        {
            _adornerLayer?.Children.Remove(_placeholder);
            _placeholder = null;
        }
        
        // Drop zone indicators are now managed centrally by DragDropService
        // Hide drop zones via centralized service
        if (_dragDropService != null)
        {
            var draggedItems = GetCurrentDraggedItems();
            _dragDropService.UpdateDropZoneVisibility(ControlId, draggedItems, false);
            
            // Clear any highlighted target
            if (_currentHighlightedTarget != null)
            {
                _dragDropService.HighlightDropTarget(_currentHighlightedTarget, false);
                _currentHighlightedTarget = null;
            }
        }
        
        // Reset state
        _capturedPointer?.Capture(null);
        _capturedPointer = null;
        _draggedRow = null;
        _selectedItems.Clear();
        _selectedIndices.Clear();
        _selectedRows.Clear();
    }

    private TreeDataGridRow? GetRowAtPosition(Point position)
    {
        if (AssociatedObject == null)
            return null;

        var hitTestResult = AssociatedObject.InputHitTest(position);
        if (hitTestResult is Visual visual)
        {
            return visual.FindAncestorOfType<TreeDataGridRow>();
        }
        return null;
    }


    private int GetRowIndex(TreeDataGridRow row)
    {
        // Try to get the row index from the TreeDataGridRow
        // This is a simplified approach - in practice you might need to traverse the visual tree more carefully
        return row.RowIndex;
    }

    private void CaptureSelectedItems()
    {
        _selectedItems.Clear();
        _selectedIndices.Clear();
        _selectedRows.Clear();

        if (AssociatedObject?.Source is not ITreeDataGridSource source)
            return;

        object? draggedItem = ResolveDraggedRowItem();
        if (AssociatedObject.DataContext is IFlatFileGridDragSelectionProvider dragSelectionProvider)
        {
            IReadOnlyList<object> dragItems = dragSelectionProvider.GetDragItems(draggedItem);
            if (dragItems.Count > 0)
            {
                _selectedItems.AddRange(dragItems);
                CaptureSelectedRows();
                if (_selectedRows.Count == 0 && _draggedRow != null)
                {
                    _selectedRows.Add(_draggedRow);
                    _selectedIndices.Add(_dragIndex);
                }

                return;
            }
        }

        try
        {
            // Try to get actual selection from TreeDataGrid using the correct API (same as original behavior)
            if (AssociatedObject?.RowSelection != null)
            {
                // Get selected indices from the TreeDataGrid's selection model
                var selectedIndexPaths = AssociatedObject.RowSelection.SelectedIndexes;
                
                foreach (var indexPath in selectedIndexPaths)
                {
                    // Convert IndexPath to simple integer index (assuming flat structure)
                    if (indexPath.Count > 0)
                    {
                        var index = indexPath[0];
                        _selectedIndices.Add(index);
                        
                        // Try to get the data item for this index
                        if (TryGetItemAtIndex(index, out var item) && null != item)
                        {
                            _selectedItems.Add(item);
                        }
                        
                        // Try to get the actual row control for this index
                        if (TryGetRowAtIndex(index, out var row))
                        {
                            _selectedRows.Add(row);
                        }
                    }
                }
            }
        }
        catch
        {
            // Fallback to single row if TreeDataGrid selection API doesn't work as expected
        }

        // Fallback: if we couldn't get selection or no items were selected, use the clicked row
        if (_selectedRows.Count == 0 && _draggedRow != null)
        {
            _selectedRows.Add(_draggedRow);
            _selectedIndices.Add(_dragIndex);
            
            if (_draggedRow.DataContext != null)
            {
                _selectedItems.Add(_draggedRow.DataContext);
            }
        }
    }

    private void CaptureSelectedRows()
    {
        if (AssociatedObject?.RowSelection == null)
        {
            return;
        }

        var selectedIndexPaths = AssociatedObject.RowSelection.SelectedIndexes;
        foreach (var indexPath in selectedIndexPaths)
        {
            if (indexPath.Count == 0)
            {
                continue;
            }

            var index = indexPath[0];
            _selectedIndices.Add(index);
            if (TryGetRowAtIndex(index, out var row))
            {
                _selectedRows.Add(row);
            }
        }
    }

    private object? ResolveDraggedRowItem()
    {
        if (_draggedRow != null &&
            AssociatedObject?.TryGetRowModel<object>(_draggedRow, out object? rowModel) == true)
        {
            return rowModel;
        }

        if (_draggedRow?.DataContext != null)
        {
            return _draggedRow.DataContext;
        }

        return TryGetItemAtIndex(_dragIndex, out object? item) ? item : null;
    }

    private bool TryGetItemAtIndex(int index, out object? item)
    {
        item = null;
        
        try
        {
            if (AssociatedObject?.Source == null)
                return false;

            // Try to get the underlying collection using reflection (same as original behavior)
            var itemsProperty = AssociatedObject.Source.GetType().GetProperty("Items");
            if (itemsProperty?.GetValue(AssociatedObject.Source) is System.Collections.IList items)
            {
                if (index >= 0 && index < items.Count)
                {
                    item = items[index];
                    return true;
                }
            }
        }
        catch
        {
            // Ignore reflection errors
        }
        
        return false;
    }

    private bool TryGetRowAtIndex(int index, out TreeDataGridRow row)
    {
        row = null!;
        
        try
        {
            var allRows = GetAllVisibleTreeDataGridRows();
            return allRows?.FirstOrDefault(r => r.RowIndex == index) != null;
        }
        catch
        {
            // Ignore errors
        }
        
        return false;
    }

    private List<TreeDataGridRow> GetAllVisibleTreeDataGridRows()
    {
        var rows = new List<TreeDataGridRow>();
        
        if (AssociatedObject == null)
            return rows;

        // Get all TreeDataGridRow elements from the visual tree
        var visualDescendants = AssociatedObject.GetVisualDescendants().OfType<TreeDataGridRow>();
        rows.AddRange(visualDescendants);
        
        return rows;
    }

    private bool IsWithinTreeDataGrid(IInputElement capturedElement)
    {
        if (AssociatedObject == null)
            return false;

        // Check if the captured element is a child of our TreeDataGrid
        var current = capturedElement as Visual;
        while (current != null)
        {
            if (current == AssociatedObject)
                return true;
            current = current.GetVisualParent();
        }
        return false;
    }

    private bool IsInternalDrag(Point position)
    {
        return AssociatedObject?.Bounds.Contains(position) == true;
    }

    private (IBrush Background, IBrush Border, IBrush Foreground) ResolvePreviewBrushes()
    {
        var theme = ThemeResourceResolver.ResolveThemeVariant(AssociatedObject);
        var background = ThemeResourceResolver.ResolveBrushWithOpacity(
            "AppBrush.Interaction.Secondary.PointerOver",
            0.85,
            FallbackPreviewBackground,
            theme);
        var border = ThemeResourceResolver.ResolveBrushWithOpacity(
            "AppBrush.Interaction.Secondary",
            0.95,
            FallbackPreviewBorder,
            theme);
        var foreground = ThemeResourceResolver.ResolveBrush(
            "AppBrush.Accent.Foreground",
            FallbackPreviewForeground,
            theme);

        return (background, border, foreground);
    }

    #endregion
}
