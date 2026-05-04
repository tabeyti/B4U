//using System;
//using Avalonia;
//using Avalonia.Controls;
//using Avalonia.Controls.Models.TreeDataGrid;
//using Avalonia.Controls.Primitives;
//using Avalonia.Input;
//using Avalonia.Interactivity;
//using Avalonia.Layout;
//using Avalonia.LogicalTree;
//using Avalonia.Media;
//using Avalonia.Media.Imaging;
//using Avalonia.Platform;
//using Avalonia.Rendering;
//using Avalonia.VisualTree;
//using Avalonia.Xaml.Interactivity;
//using System.Collections.Generic;
//using System.Linq;

//namespace B4U.Common;

///// <summary>
///// Behaviour that enables drag-and-drop reordering of rows in a <see cref="TreeDataGrid"/>.
/////
///// The behaviour mirrors the implementation of ListReorderDragBehavior found in the
///// Xaml.Behaviors.Interactions.Draggable package.  It listens to pointer events on
///// the TreeDataGrid, translates the dragged row with a TranslateTransform while a drag
///// operation is in progress and shows a placeholder line indicating where the row will
///// be inserted.  On release, it calls through to the grid's data source to reorder
///// the underlying items.
///// </summary>
//public sealed class TreeDataGridReorderBehavior : Behavior<TreeDataGrid>
//{
//    private TreeDataGridRow? _draggedRow;
//    private int _dragIndex;
//    private int _targetIndex;
//    private Point _startPosition;
//    private Border? _placeholder;
//    private Border? _dragPreview; // Visual drag representation
//    private AdornerLayer? _adornerLayer;
//    private IPointer? _pointer;
//    private Control? _currentDropTarget; // Track current drop target for cross-control operations
//    private bool _isInternalDrag = true; // Track if drag is within same control
//    private Border? _dropZoneIndicator; // Visual indicator for valid drop zones
//    private bool _isDragStarted = false; // Track if drag has actually started
//    private const double MinDragDistance = 5.0; // Minimum distance before starting drag
//    private List<object> _selectedItems = new(); // Track all selected items for multi-row drag
//    private List<int> _selectedIndices = new(); // Track indices of selected items
//    private List<TreeDataGridRow> _selectedRows = new(); // Track actual row controls for visual feedback

//    /// <summary>
//    /// Called when the behaviour is attached to the tree grid.
//    /// </summary>
//    protected override void OnAttached()
//    {
//        base.OnAttached();
//        if (AssociatedObject == null)
//            return;
//        AssociatedObject.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
//        AssociatedObject.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
//        AssociatedObject.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
//    }

//    /// <summary>
//    /// Called when the behaviour is detached from the tree grid.
//    /// </summary>
//    protected override void OnDetaching()
//    {
//        // Clean up any ongoing drag operation
//        if (_draggedRow != null)
//        {
//            _draggedRow.Classes.Remove("dragging");
//            _draggedRow.RenderTransform = null;
//            _draggedRow.ZIndex = 0;
//            _draggedRow.Opacity = 1; // Reset opacity
//        }
        
//        if (_pointer != null && _pointer.Captured == AssociatedObject)
//        {
//            _pointer.Capture(null);
//        }
        
//        RemovePlaceholder();
//        RemoveDragPreview();
//        RemoveDropZoneIndicator();
        
//        // Reset drag state
//        _draggedRow = null;
//        _dragIndex = -1;
//        _targetIndex = -1;
//        _pointer = null;
//        _currentDropTarget = null;
//        _isInternalDrag = true;
//        _isDragStarted = false;
//        _selectedItems.Clear();
//        _selectedIndices.Clear();
//        _selectedRows.Clear();
        
//        if (AssociatedObject != null)
//        {
//            AssociatedObject.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
//            AssociatedObject.RemoveHandler(InputElement.PointerMovedEvent, OnPointerMoved);
//            AssociatedObject.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerReleased);
//        }
//        base.OnDetaching();
//    }

//    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
//    {
//        // Only start a drag for the primary mouse button.
//        var props = e.GetCurrentPoint(AssociatedObject).Properties;
//        if (props.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
//            return;

//        if (AssociatedObject == null)
//            return;

//        // Determine the row under the pointer by walking the visual tree.
//        if (e.Source is Visual visual)
//        {
//            var row = visual.FindAncestorOfType<TreeDataGridRow>();
//            if (row != null && row.RowIndex >= 0)
//            {
//                // Prepare for potential drag
//                _draggedRow = row;
//                _dragIndex = row.RowIndex;
//                _targetIndex = _dragIndex;
//                _startPosition = e.GetPosition(AssociatedObject);
//                _pointer = e.Pointer;
//                _isDragStarted = false;

//                // Collect all selected items for multi-row drag
//                CollectSelectedItems();

//                // Capture the pointer to receive move events, but don't start visual feedback yet
//                _pointer.Capture(AssociatedObject);

//                // Create the adorner layer when the first drag starts.
//                _adornerLayer ??= AdornerLayer.GetAdornerLayer(AssociatedObject);

//                // Don't handle the event - let selection work normally
//                // Visual drag feedback will start only after movement threshold is reached
//            }
//        }
//    }

//    /// <summary>
//    /// Collects all currently selected items and their indices for multi-row drag operations
//    /// </summary>
//    private void CollectSelectedItems()
//    {
//        _selectedItems.Clear();
//        _selectedIndices.Clear();
//        _selectedRows.Clear();

//        if (AssociatedObject?.RowSelection == null)
//            return;

//        try
//        {
//            // Get selected indices from the TreeDataGrid's selection model
//            var selectedIndexPaths = AssociatedObject.RowSelection.SelectedIndexes;
            
//            foreach (var indexPath in selectedIndexPaths)
//            {
//                // Convert IndexPath to simple integer index (assuming flat structure)
//                if (indexPath.Count > 0)
//                {
//                    var index = indexPath[0];
//                    _selectedIndices.Add(index);
                    
//                    // Try to get the data item for this index
//                    if (TryGetItemAtIndex(index, out var item))
//                    {
//                        _selectedItems.Add(item);
//                    }
                    
//                    // Try to get the actual row control for this index
//                    if (TryGetRowAtIndex(index, out var row))
//                    {
//                        _selectedRows.Add(row);
//                    }
//                }
//            }

//            // If no items are selected, or the clicked row isn't selected, use just the clicked row
//            if (_selectedItems.Count == 0 || !_selectedIndices.Contains(_dragIndex))
//            {
//                _selectedItems.Clear();
//                _selectedIndices.Clear();
//                _selectedRows.Clear();
                
//                if (TryGetItemAtIndex(_dragIndex, out var draggedItem))
//                {
//                    _selectedItems.Add(draggedItem);
//                    _selectedIndices.Add(_dragIndex);
//                }
                
//                if (TryGetRowAtIndex(_dragIndex, out var draggedRow))
//                {
//                    _selectedRows.Add(draggedRow);
//                }
//            }
//        }
//        catch
//        {
//            // Fallback to single item drag if selection access fails
//            _selectedItems.Clear();
//            _selectedIndices.Clear();
//            _selectedRows.Clear();
            
//            if (TryGetItemAtIndex(_dragIndex, out var draggedItem))
//            {
//                _selectedItems.Add(draggedItem);
//                _selectedIndices.Add(_dragIndex);
//            }
            
//            if (TryGetRowAtIndex(_dragIndex, out var draggedRow))
//            {
//                _selectedRows.Add(draggedRow);
//            }
//        }
//    }

//    /// <summary>
//    /// Attempts to get the data item at the specified index
//    /// </summary>
//    private bool TryGetItemAtIndex(int index, out object item)
//    {
//        item = null!;
        
//        try
//        {
//            if (AssociatedObject?.Source == null)
//                return false;

//            // Try to get the underlying collection
//            var itemsProperty = AssociatedObject.Source.GetType().GetProperty("Items");
//            if (itemsProperty?.GetValue(AssociatedObject.Source) is System.Collections.IList items)
//            {
//                if (index >= 0 && index < items.Count)
//                {
//                    item = items[index];
//                    return true;
//                }
//            }
//        }
//        catch
//        {
//            // Ignore reflection errors
//        }

//        return false;
//    }

//    /// <summary>
//    /// Attempts to get the actual row control at the specified index
//    /// </summary>
//    private bool TryGetRowAtIndex(int index, out TreeDataGridRow row)
//    {
//        row = null!;
        
//        try
//        {
//            if (AssociatedObject == null)
//                return false;

//            // Get all visible TreeDataGridRow elements from the visual tree
//            var visibleRows = GetVisibleRows();
//            if (!visibleRows.Any())
//                return false;

//            // Find the row at the specified index
//            row = visibleRows.FirstOrDefault(r => r.RowIndex == index);
//            return row != null;
//        }
//        catch
//        {
//            // Ignore reflection errors
//        }

//        return false;
//    }

//    private void OnPointerMoved(object? sender, PointerEventArgs e)
//    {
//        // Only act if a drag operation is in progress.
//        if (_draggedRow == null || _pointer == null)
//            return;

//        // Only respond to moves for the captured pointer.
//        if (_pointer.Captured != AssociatedObject)
//            return;

//        if (AssociatedObject == null)
//            return;

//        // Compute the translation since the drag started.
//        var current = e.GetPosition(AssociatedObject);
//        var delta = current - _startPosition;

//        // Check if drag has actually started
//        if (!_isDragStarted && Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y) < MinDragDistance)
//            return;

//        _isDragStarted = true;

//        // Add a pseudo-class on the row so it can be styled while dragging (e.g. change opacity).
//        foreach (var row in _selectedRows)
//        {
//            row.Classes.Add("dragging");
//            // Directly set opacity to make the original row semi-transparent during drag
//            row.Opacity = 0.3;
//        }

//        // Create a visual drag representation
//        if (_dragPreview == null)
//        {
//            _dragPreview = CreateVisualClone(_draggedRow);
//            _adornerLayer?.Children.Add(_dragPreview);
//        }

//        // Convert TreeDataGrid coordinates to adorner layer coordinates
//        var gridTopLeft = AssociatedObject.TranslatePoint(new Point(0, 0), _adornerLayer);
//        if (gridTopLeft != null && _dragPreview != null)
//        {
//            // Position the drag preview to follow mouse freely, but offset to start from row's natural position
//            var rowTopLeft = _draggedRow.TranslatePoint(new Point(0, 0), AssociatedObject);
//            if (rowTopLeft != null)
//            {
//                // Calculate offset so preview starts at row position but then follows mouse
//                var offsetX = rowTopLeft.Value.X - _startPosition.X;
//                var offsetY = rowTopLeft.Value.Y - _startPosition.Y;
                
//                Canvas.SetLeft(_dragPreview, gridTopLeft.Value.X + _startPosition.X + delta.X + offsetX);
//                Canvas.SetTop(_dragPreview, gridTopLeft.Value.Y + _startPosition.Y + delta.Y + offsetY);
//            }
//        }

//        // Check for cross-control drop targets
//        DetectDropTarget(e);

//        // Only update internal placeholder if we're still within the same control
//        if (_isInternalDrag)
//        {
//            // Determine which row we are currently over to update the target index and placeholder.
//            UpdateTargetIndexAndPlaceholder(current);
//        }
//    }

//    private Border CreateVisualClone(TreeDataGridRow draggedRow)
//    {
//        // Create a simple but visually appealing drag preview
//        var clone = new Border
//        {
//            Width = draggedRow.Bounds.Width,
//            Height = draggedRow.Bounds.Height,
//            Background = new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2)), // Nice blue
//            BorderBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0x5C, 0x8A)), // Darker blue border
//            BorderThickness = new Thickness(1),
//            CornerRadius = new CornerRadius(4),
//            Opacity = 0.85,
//            HorizontalAlignment = HorizontalAlignment.Left,
//            VerticalAlignment = VerticalAlignment.Top,
//        };

//        // Add text indicator showing count of selected items
//        var itemCount = _selectedItems.Count;
//        var text = itemCount > 1 ? $"Moving {itemCount} rows..." : "Moving row...";
        
//        var textBlock = new TextBlock
//        {
//            Text = text,
//            Foreground = Brushes.White,
//            FontSize = 12,
//            HorizontalAlignment = HorizontalAlignment.Center,
//            VerticalAlignment = VerticalAlignment.Center,
//        };
        
//        clone.Child = textBlock;
//        return clone;
//    }

//    private void UpdateTargetIndexAndPlaceholder(Point pointerPosition)
//    {
//        if (AssociatedObject == null || _draggedRow == null)
//            return;

//        // Get all visible TreeDataGridRow elements from the visual tree
//        var visibleRows = GetVisibleRows();
//        if (!visibleRows.Any())
//            return;

//        foreach (var row in visibleRows)
//        {
//            if (row == _draggedRow)
//                continue;

//            // Get the bounds of the row relative to the grid.
//            var topLeft = row.TranslatePoint(new Point(0, 0), AssociatedObject);
//            if (topLeft == null)
//                continue;
            
//            var rect = new Rect(topLeft.Value, row.Bounds.Size);

//            // Calculate the vertical midpoint of the row.
//            double midpointY = rect.Top + rect.Height / 2;

//            // If the pointer is above the midpoint, target index is before this row.
//            if (pointerPosition.Y < midpointY)
//            {
//                _targetIndex = row.RowIndex;
//                ShowPlaceholder(rect.Top);
//                return;
//            }
//        }

//        // If pointer is below all rows, place at the end.
//        var lastVisibleRow = visibleRows.LastOrDefault();
//        if (lastVisibleRow != null)
//        {
//            var lastTopLeft = lastVisibleRow.TranslatePoint(new Point(0, 0), AssociatedObject);
//            if (lastTopLeft != null)
//            {
//                _targetIndex = lastVisibleRow.RowIndex + 1; // Insert after the last visible row
//                ShowPlaceholder(lastTopLeft.Value.Y + lastVisibleRow.Bounds.Height);
//            }
//        }
//        else
//        {
//            // Empty grid case - show placeholder at top
//            _targetIndex = 0;
//            ShowPlaceholder(0);
//        }
//    }

//    /// <summary>
//    /// Gets all visible TreeDataGridRow controls from the visual tree.
//    /// </summary>
//    /// <returns>Collection of visible TreeDataGridRow controls ordered by their RowIndex</returns>
//    private IEnumerable<TreeDataGridRow> GetVisibleRows()
//    {
//        if (AssociatedObject == null)
//            return Enumerable.Empty<TreeDataGridRow>();

//        var rows = new List<TreeDataGridRow>();
//        FindRowsInVisualTree(AssociatedObject, rows);
//        return rows.OrderBy(r => r.RowIndex);
//    }

//    /// <summary>
//    /// Recursively searches the visual tree for TreeDataGridRow controls.
//    /// </summary>
//    /// <param name="parent">Parent visual element to search</param>
//    /// <param name="rows">Collection to add found rows to</param>
//    private void FindRowsInVisualTree(Visual parent, List<TreeDataGridRow> rows)
//    {
//        foreach (var child in parent.GetVisualChildren())
//        {
//            if (child is TreeDataGridRow row)
//            {
//                rows.Add(row);
//            }
//            else if (child is Visual visualChild)
//            {
//                FindRowsInVisualTree(visualChild, rows);
//            }
//        }
//    }

//    /// <summary>
//    /// Ensures that a placeholder line exists and positions it at the given Y coordinate.
//    /// </summary>
//    /// <param name="y">The Y position relative to the TreeDataGrid where the placeholder should be shown.</param>
//    private void ShowPlaceholder(double y)
//    {
//        if (AssociatedObject == null)
//            return;
//        if (_adornerLayer == null)
//            return;

//        const double height = 2.0;
//        if (_placeholder == null)
//        {
//            _placeholder = new Border
//            {
//                Height = height,
//                Background = new SolidColorBrush(Color.FromRgb(0x66, 0x99, 0xFF)),
//                HorizontalAlignment = HorizontalAlignment.Stretch,
//                Opacity = 0.8,
//            };
//            _adornerLayer.Children.Add(_placeholder);
//        }

//        // Convert TreeDataGrid coordinates to adorner layer coordinates
//        var gridTopLeft = AssociatedObject.TranslatePoint(new Point(0, 0), _adornerLayer);
//        if (gridTopLeft != null)
//        {
//            // Set the width to match the grid and position it at the desired Y coordinate
//            _placeholder.Width = AssociatedObject.Bounds.Width;
//            Canvas.SetLeft(_placeholder, gridTopLeft.Value.X);
//            Canvas.SetTop(_placeholder, gridTopLeft.Value.Y + y - height / 2);
//        }
//    }

//    /// <summary>
//    /// Removes the placeholder from the adorner layer.
//    /// </summary>
//    private void RemovePlaceholder()
//    {
//        if (_placeholder != null && _adornerLayer != null)
//        {
//            _adornerLayer.Children.Remove(_placeholder);
//            _placeholder = null;
//        }
//    }

//    /// <summary>
//    /// Removes the drag preview from the adorner layer.
//    /// </summary>
//    private void RemoveDragPreview()
//    {
//        if (_dragPreview != null && _adornerLayer != null)
//        {
//            _adornerLayer.Children.Remove(_dragPreview);
//            _dragPreview = null;
//        }
//    }

//    private void RemoveDropZoneIndicator()
//    {
//        if (_dropZoneIndicator != null && _adornerLayer != null)
//        {
//            _adornerLayer.Children.Remove(_dropZoneIndicator);
//            _dropZoneIndicator = null;
//        }
//    }

//    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
//    {
//        // Only finish the drag for the captured pointer.
//        if (_pointer == null)
//            return;

//        // If drag never started, just reset state and let normal click behavior proceed
//        if (!_isDragStarted)
//        {
//            // Release pointer capture if it was captured
//            if (_pointer.Captured == AssociatedObject)
//                _pointer.Capture(null);
                
//            _draggedRow = null;
//            _dragIndex = -1;
//            _targetIndex = -1;
//            _pointer = null;
//            _currentDropTarget = null;
//            _isInternalDrag = true;
//            _isDragStarted = false;
//            _selectedItems.Clear();
//            _selectedIndices.Clear();
//            _selectedRows.Clear();
//            return;
//        }

//        // Only proceed if pointer was actually captured (drag was started)
//        if (_pointer.Captured != AssociatedObject)
//            return;

//        // Release pointer capture and reset transformation.
//        _pointer.Capture(null);
//        _pointer = null;

//        if (_draggedRow != null)
//        {
//            _draggedRow.Classes.Remove("dragging");
//            _draggedRow.RenderTransform = null;
//            // Reset Z-index to normal layer
//            _draggedRow.ZIndex = 0;
//            _draggedRow.Opacity = 1; // Reset opacity
//        }

//        foreach (var row in _selectedRows)
//        {
//            row.Classes.Remove("dragging");
//            row.Opacity = 1; // Reset opacity
//        }

//        RemovePlaceholder();
//        RemoveDragPreview();
//        RemoveDropZoneIndicator();
        
//        // Handle the drop operation
//        if (_currentDropTarget != null && !_isInternalDrag)
//        {
//            // Cross-control drop operation
//            PerformCrossControlDrop();
//        }
//        else if (AssociatedObject != null && _draggedRow != null && _dragIndex != _targetIndex && _isInternalDrag)
//        {
//            // Internal reorder operation
//            PerformReorder();
//        }

//        // Reset state.
//        _draggedRow = null;
//        _dragIndex = -1;
//        _targetIndex = -1;
//        _currentDropTarget = null;
//        _isInternalDrag = true;
//        _isDragStarted = false;
//        _selectedItems.Clear();
//        _selectedIndices.Clear();
//        _selectedRows.Clear();
//    }

//    /// <summary>
//    /// Performs cross-control drop operations (TreeDataGrid to TreeDataGrid or TreeDataGrid to ListBox)
//    /// </summary>
//    private void PerformCrossControlDrop()
//    {
//        if (_currentDropTarget == null || AssociatedObject?.Source == null || _selectedItems.Count == 0)
//            return;

//        if (_currentDropTarget is TreeDataGrid targetGrid)
//        {
//            // TreeDataGrid to TreeDataGrid transfer
//            PerformTreeDataGridTransfer(targetGrid, _selectedItems);
//        }
//        else if (_currentDropTarget is ListBox targetListBox)
//        {
//            // TreeDataGrid to ListBox transfer
//            PerformListBoxTransfer(targetListBox, _selectedItems);
//        }
//    }

//    /// <summary>
//    /// Gets the data object for the dragged row (legacy single-item method)
//    /// </summary>
//    private object? GetDraggedItemData()
//    {
//        // Return the first selected item for backward compatibility
//        return _selectedItems.FirstOrDefault();
//    }

//    /// <summary>
//    /// Performs transfer between TreeDataGrids (e.g., opened files -> shelved files)
//    /// </summary>
//    private void PerformTreeDataGridTransfer(TreeDataGrid targetGrid, List<object> draggedItems)
//    {
//        try
//        {
//            var itemsToRestore = new List<(object item, int originalIndex)>();
            
//            // Remove all selected items from source (in reverse order to maintain indices)
//            var sortedIndices = _selectedIndices.OrderByDescending(i => i).ToList();
//            foreach (var index in sortedIndices)
//            {
//                if (index < draggedItems.Count && TryRemoveFromSourceAtIndex(AssociatedObject.Source, index, out var removedItem))
//                {
//                    itemsToRestore.Add((removedItem, index));
//                }
//            }

//            // Add all items to target
//            bool allSucceeded = true;
//            foreach (var item in draggedItems)
//            {
//                if (!TryAddToTarget(targetGrid.Source, item))
//                {
//                    allSucceeded = false;
//                    break;
//                }
//            }

//            // If any addition failed, restore all items to source
//            if (!allSucceeded)
//            {
//                // Remove any items that were successfully added to target
//                foreach (var item in draggedItems)
//                {
//                    TryRemoveFromSource(targetGrid.Source, item);
//                }

//                // Restore items to source in original order
//                foreach (var (item, originalIndex) in itemsToRestore.OrderBy(x => x.originalIndex))
//                {
//                    TryInsertIntoSourceAtIndex(AssociatedObject.Source, item, originalIndex);
//                }
                
//                // TODO: Add error notification
//            }
//            // TODO: Add success notification for successful transfers
//        }
//        catch (Exception)
//        {
//            // TODO: Add error handling/logging
//        }
//    }

//    /// <summary>
//    /// Performs transfer from TreeDataGrid to ListBox (e.g., files -> changelist)
//    /// </summary>
//    private void PerformListBoxTransfer(ListBox targetListBox, List<object> draggedItems)
//    {
//        try
//        {
//            // For ListBox transfers, we might not remove from source (depends on business logic)
//            // This would typically add the files to a changelist without removing them from the grid
            
//            if (targetListBox.ItemsSource is System.Collections.IList targetList)
//            {
//                foreach (var item in draggedItems)
//                {
//                    targetList.Add(item);
//                }
//                // TODO: Add success notification
//            }
//        }
//        catch (Exception)
//        {
//            // TODO: Add error handling/logging
//        }
//    }

//    /// <summary>
//    /// Attempts to remove an item from a TreeDataGrid source at a specific index
//    /// </summary>
//    private bool TryRemoveFromSourceAtIndex(ITreeDataGridSource? source, int index, out object removedItem)
//    {
//        removedItem = null!;
        
//        if (source == null)
//            return false;

//        try
//        {
//            // Try to get the underlying collection
//            var itemsProperty = source.GetType().GetProperty("Items");
//            if (itemsProperty?.GetValue(source) is System.Collections.IList items)
//            {
//                if (index >= 0 && index < items.Count)
//                {
//                    removedItem = items[index];
//                    items.RemoveAt(index);
//                    return true;
//                }
//            }
//        }
//        catch
//        {
//            // Ignore reflection errors
//        }

//        return false;
//    }

//    /// <summary>
//    /// Attempts to insert an item into a TreeDataGrid source at a specific index
//    /// </summary>
//    private bool TryInsertIntoSourceAtIndex(ITreeDataGridSource? source, object item, int index)
//    {
//        if (source == null)
//            return false;

//        try
//        {
//            // Try to get the underlying collection
//            var itemsProperty = source.GetType().GetProperty("Items");
//            if (itemsProperty?.GetValue(source) is System.Collections.IList items)
//            {
//                if (index >= 0 && index <= items.Count)
//                {
//                    items.Insert(index, item);
//                    return true;
//                }
//            }
//        }
//        catch
//        {
//            // Ignore reflection errors
//        }

//        return false;
//    }

//    /// <summary>
//    /// Performs the actual reordering operation on the data source.
//    /// </summary>
//    private void PerformReorder()
//    {
//        if (AssociatedObject?.Source == null)
//            return;

//        // Handle different types of TreeDataGrid sources
//        var source = AssociatedObject.Source;
        
//        // Try to use the DragDropRows method if it exists (for newer versions)
//        if (TryDragDropRows(source))
//            return;

//        // Fallback: manipulate the underlying collection directly
//        if (TryManipulateUnderlyingCollection(source))
//            return;
//    }

//    /// <summary>
//    /// Attempts to use the DragDropRows method if available.
//    /// </summary>
//    private bool TryDragDropRows(ITreeDataGridSource source)
//    {
//        try
//        {
//            var dragDropMethod = source.GetType().GetMethod("DragDropRows");
//            if (dragDropMethod != null)
//            {
//                // Adjust target index if moving down
//                int adjustedTargetIndex = _targetIndex;
//                if (_targetIndex > _dragIndex)
//                    adjustedTargetIndex--;

//                // Try to invoke DragDropRows method
//                dragDropMethod.Invoke(source, new object[] 
//                { 
//                    new[] { _dragIndex }, 
//                    adjustedTargetIndex, 
//                    0 // Assuming 0 is "Before" position
//                });
//                return true;
//            }
//        }
//        catch
//        {
//            // If reflection fails, fall back to collection manipulation
//        }
        
//        return false;
//    }

//    /// <summary>
//    /// Attempts to manipulate the underlying collection directly.
//    /// </summary>
//    private bool TryManipulateUnderlyingCollection(ITreeDataGridSource source)
//    {
//        try
//        {
//            // For FlatTreeDataGridSource, try to get the Items property
//            var itemsProperty = source.GetType().GetProperty("Items");
//            if (itemsProperty?.GetValue(source) is System.Collections.IList items && items.Count > _dragIndex)
//            {
//                // Perform the move operation
//                var item = items[_dragIndex];
//                items.RemoveAt(_dragIndex);
                
//                int insertIndex = _targetIndex;
//                if (_targetIndex > _dragIndex)
//                    insertIndex--;
                    
//                if (insertIndex >= items.Count)
//                    items.Add(item);
//                else
//                    items.Insert(insertIndex, item);
                    
//                return true;
//            }
//        }
//        catch
//        {
//            // If collection manipulation fails, ignore silently
//        }
        
//        return false;
//    }

//    /// <summary>
//    /// Detects valid drop targets for cross-control drag operations
//    /// </summary>
//    private void DetectDropTarget(PointerEventArgs e)
//    {
//        if (AssociatedObject?.FindAncestorOfType<UserControl>() is not UserControl parentView)
//            return;

//        // Get the global pointer position
//        var globalPosition = e.GetPosition(parentView);
        
//        // Find the control under the pointer
//        var hitControl = parentView.InputHitTest(globalPosition);
        
//        // Reset state
//        _isInternalDrag = true;
//        _currentDropTarget = null;

//        // Check if we're over a valid drop target
//        if (hitControl is Visual hitVisual)
//        {
//            // Look for TreeDataGrid or ListBox ancestors
//            var treeDataGrid = hitVisual.FindAncestorOfType<TreeDataGrid>();
//            var listBox = hitVisual.FindAncestorOfType<ListBox>();

//            if (treeDataGrid != null && treeDataGrid != AssociatedObject)
//            {
//                // Cross-control TreeDataGrid drop
//                _isInternalDrag = false;
//                _currentDropTarget = treeDataGrid;
//                UpdateCrossControlVisualFeedback(treeDataGrid, "Move to grid");
//                ShowDropZoneIndicator(treeDataGrid);
//            }
//            else if (listBox != null)
//            {
//                // Cross-control ListBox drop
//                _isInternalDrag = false;
//                _currentDropTarget = listBox;
//                UpdateCrossControlVisualFeedback(listBox, "Add to changelist");
//                ShowDropZoneIndicator(listBox);
//            }
//        }

//        // Hide internal placeholder if we're doing cross-control drag
//        if (!_isInternalDrag)
//        {
//            RemovePlaceholder();
//        }
//    }

//    /// <summary>
//    /// Updates visual feedback for cross-control drag operations
//    /// </summary>
//    private void UpdateCrossControlVisualFeedback(Control dropTarget, string operation)
//    {
//        if (_dragPreview != null)
//        {
//            // Update drag preview to show cross-control operation
//            var textBlock = _dragPreview.Child as TextBlock;
//            if (textBlock != null)
//            {
//                textBlock.Text = operation;
//            }
//        }
//    }

//    private void ShowDropZoneIndicator(Control dropTarget)
//    {
//        if (_dropZoneIndicator == null)
//        {
//            _dropZoneIndicator = new Border
//            {
//                Background = new SolidColorBrush(Color.FromArgb(80, 0x66, 0x99, 0xFF)), // Semi-transparent blue overlay
//                BorderBrush = new SolidColorBrush(Color.FromRgb(0x66, 0x99, 0xFF)), // Solid blue border
//                BorderThickness = new Thickness(2),
//                CornerRadius = new CornerRadius(4),
//                HorizontalAlignment = HorizontalAlignment.Left,
//                VerticalAlignment = VerticalAlignment.Top,
//            };
//            _adornerLayer?.Children.Add(_dropZoneIndicator);
//        }

//        // Convert target control coordinates to adorner layer coordinates
//        var controlTopLeft = dropTarget.TranslatePoint(new Point(0, 0), _adornerLayer);
//        if (controlTopLeft != null)
//        {
//            // Set the overlay to match the entire target control size and position
//            _dropZoneIndicator.Width = dropTarget.Bounds.Width;
//            _dropZoneIndicator.Height = dropTarget.Bounds.Height;
//            Canvas.SetLeft(_dropZoneIndicator, controlTopLeft.Value.X);
//            Canvas.SetTop(_dropZoneIndicator, controlTopLeft.Value.Y);
//        }
//    }

//    /// <summary>
//    /// Attempts to add an item to a TreeDataGrid source
//    /// </summary>
//    private bool TryAddToTarget(ITreeDataGridSource? source, object item)
//    {
//        if (source == null)
//            return false;

//        try
//        {
//            // Try to get the underlying collection
//            var itemsProperty = source.GetType().GetProperty("Items");
//            if (itemsProperty?.GetValue(source) is System.Collections.IList items)
//            {
//                items.Add(item);
//                return true;
//            }
//        }
//        catch
//        {
//            // Ignore reflection errors
//        }

//        return false;
//    }

//    /// <summary>
//    /// Attempts to remove an item from a TreeDataGrid source
//    /// </summary>
//    private bool TryRemoveFromSource(ITreeDataGridSource? source, object item)
//    {
//        if (source == null)
//            return false;

//        try
//        {
//            // Try to get the underlying collection
//            var itemsProperty = source.GetType().GetProperty("Items");
//            if (itemsProperty?.GetValue(source) is System.Collections.IList items)
//            {
//                // Check if item exists before removing
//                if (items.Contains(item))
//                {
//                    items.Remove(item);
//                    return true;
//                }
//            }
//        }
//        catch
//        {
//            // Ignore reflection errors
//        }

//        return false;
//    }
//}
