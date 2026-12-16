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
using B4U.ViewModels.Tools.Pending;
using Splat;
using System;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Behaviors;

/// <summary>
/// Enhanced drag source behavior for ListBox that integrates with IDragDropService.
/// Provides TreeDataGrid-like functionality including visual feedback, drop zone indicators,
/// and robust multi-selection support for dragging items to registered drop targets.
/// </summary>
public sealed class ListBoxDragSourceBehavior : Behavior<ListBox>, IDropTargetVisualBehavior
{
    public static readonly StyledProperty<string> ControlIdProperty =
        AvaloniaProperty.Register<ListBoxDragSourceBehavior, string>(
            nameof(ControlId),
            string.Empty
        );

    public string ControlId
    {
        get => GetValue(ControlIdProperty);
        set => SetValue(ControlIdProperty, value);
    }

    public static readonly StyledProperty<double> PreviewWidthProperty =
        AvaloniaProperty.Register<ListBoxDragSourceBehavior, double>(
            nameof(PreviewWidth),
            180d
        );

    public double PreviewWidth
    {
        get => GetValue(PreviewWidthProperty);
        set => SetValue(PreviewWidthProperty, value);
    }

    public static readonly StyledProperty<double> PreviewHeightProperty =
        AvaloniaProperty.Register<ListBoxDragSourceBehavior, double>(
            nameof(PreviewHeight),
            30d
        );

    public double PreviewHeight
    {
        get => GetValue(PreviewHeightProperty);
        set => SetValue(PreviewHeightProperty, value);
    }

    public static readonly StyledProperty<bool> SizePreviewFromDraggedControlProperty =
        AvaloniaProperty.Register<ListBoxDragSourceBehavior, bool>(
            nameof(SizePreviewFromDraggedControl),
            false
        );

    public bool SizePreviewFromDraggedControl
    {
        get => GetValue(SizePreviewFromDraggedControlProperty);
        set => SetValue(SizePreviewFromDraggedControlProperty, value);
    }

    public static readonly StyledProperty<string> DropAcceptedTypesProperty =
        AvaloniaProperty.Register<ListBoxDragSourceBehavior, string>(
            nameof(DropAcceptedTypes),
            string.Empty
        );

    /// <summary>
    /// Comma-separated list of ViewModel type names this list accepts as a drop target.
    /// </summary>
    public string DropAcceptedTypes
    {
        get => GetValue(DropAcceptedTypesProperty);
        set => SetValue(DropAcceptedTypesProperty, value);
    }

    private IDragDropService? _dragDropService;
    private bool _isDragging = false;
    private bool _isDragStarted = false;
    private IPointer? _pointer;
    private Point _start;
    private AdornerLayer? _adornerLayer;
    private Border? _dragPreview;
    private Border? _dropIndicator;
    private TranslateTransform? _dropIndicatorTransform;
    private Control? _draggedControl;
    private object? _currentDropDataContext;
    private bool _isDropZoneVisible;

    // Multi-selection and visual feedback support
    private List<object> _selectedItems = new();
    private List<ListBoxItem> _selectedListBoxItems = new();
    private string? _currentHighlightedTarget = null;

    private const double MinDragDistance = 5.0;
    private static readonly IBrush FallbackPreviewBackground = new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2), 0.85);
    private static readonly IBrush FallbackPreviewBorder = new SolidColorBrush(Color.FromRgb(0x2E, 0x5C, 0x8A), 0.95);
    private static readonly IBrush FallbackPreviewForeground = Brushes.White;

    protected override void OnAttached()
    {
        base.OnAttached();
        if (AssociatedObject is null) return;

        _dragDropService = Locator.Current.GetService<IDragDropService>();
        RegisterDropTargetIfNeeded();

        AssociatedObject.AddHandler(InputElement.PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
        AssociatedObject.AddHandler(InputElement.PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
        AssociatedObject.AddHandler(InputElement.PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
    }

    protected override void OnDetaching()
    {
        if (AssociatedObject is not null)
        {
            AssociatedObject.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
            AssociatedObject.RemoveHandler(InputElement.PointerMovedEvent, OnPointerMoved);
            AssociatedObject.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerReleased);
            _dragDropService?.UnregisterDropTarget(AssociatedObject);
        }
        Cleanup();
        base.OnDetaching();
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (AssociatedObject is null) return;
        _pointer = e.Pointer;
        _start = e.GetPosition(AssociatedObject);
        _isDragging = false;
        _isDragStarted = false;
        _draggedControl = null;

        if (e.Source is Visual sourceVisual)
        {
            _draggedControl = sourceVisual.FindAncestorOfType<ListBoxItem>();
        }

        _draggedControl ??= GetListBoxItemAtPosition(_start);

        if (_draggedControl == null && _pointer.Captured is Control control)
        {
            _draggedControl = control.FindAncestorOfType<ListBoxItem>() ?? control;
        }

        // Capture current selection state
        CaptureSelectedItems();
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (AssociatedObject is null || _pointer == null || _dragDropService == null) return;
        if (_pointer.Captured == null || _pointer.Captured is not Control) return;

        var pos = e.GetPosition(AssociatedObject);
        var delta = pos - _start;
        
        if (!_isDragging && Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y) < MinDragDistance) return;

        if (!_isDragStarted)
        {
            StartDragOperation();
        }

        if (_isDragStarted)
        {
            UpdateDragPreview(delta);
            UpdateDropTargetHighlighting(pos);
        }
    }

    private async void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isDragging || AssociatedObject is null || _dragDropService == null)
        {
            Cleanup();
            return;
        }
        var pos = e.GetPosition(AssociatedObject);
        bool dropSucceeded = false;
        try
        {
            var dropTarget = GetDropTargetAtPosition(pos);
            if (!string.IsNullOrWhiteSpace(dropTarget.targetId) && dropTarget.targetId != ControlId)
            {
                var operation = new DragDropOperation
                {
                    SourceId = ControlId,
                    TargetId = dropTarget.targetId,
                    DraggedItems = GetSelectedItems(),
                    SourceControl = AssociatedObject,
                    TargetControl = dropTarget.targetControl ?? AssociatedObject,
                    SourceDataContext = AssociatedObject.DataContext,
                    TargetDataContext = dropTarget.targetControl?.DataContext,
                    OperationType = DragDropOperationType.Move
                };

                var result = await _dragDropService.ExecuteOperationAsync(operation);
                dropSucceeded = result.Success;
            }

            _dragDropService.NotifyDragEnded(
                AssociatedObject,
                ControlId,
                dropSucceeded,
                dropTarget.targetControl,
                dropTarget.targetId
            );
        }
        finally
        {
            Cleanup(hideOnSuccess: dropSucceeded);
        }
    }

    private object[] GetSelectedItems()
    {
        return BuildDragPayload(_selectedItems);
    }

    internal static object[] BuildDragPayload(IEnumerable<object> sourceItems)
    {
        var draggedItems = new List<object>();
        foreach (object item in sourceItems)
        {
            if (item is ChangelistBrowserEntry changeItem)
            {
                draggedItems.Add(changeItem.Changelist);
            }
            else if (item is not ChangeGroupItemEntry) // Don't drag group headers
            {
                draggedItems.Add(item);
            }
        }

        return draggedItems.ToArray();
    }

    private (Control? targetControl, string? targetId) GetDropTargetAtPosition(Point position)
    {
        if (_dragDropService == null || AssociatedObject == null) return (null, null);
        var registered = _dragDropService.GetRegisteredDropTargets();
        foreach (var kvp in registered)
        {
            var control = kvp.Value;
            var targetId = kvp.Key;
            if (control == AssociatedObject || !control.IsVisible) continue;
            try
            {
                var ctlPos = AssociatedObject.TranslatePoint(position, control);
                if (ctlPos != null && control.Bounds.Contains(ctlPos.Value))
                {
                    if (_dragDropService.IsValidDropTarget(
                            ControlId,
                            targetId,
                            GetSelectedItems()
                        ))
                        return (control, targetId);
                }
            }
            catch
            {
                // ignore
            }
        }
        return (null, null);
    }

    /// <inheritdoc />
    public void ShowDropZone()
    {
        _isDropZoneVisible = true;
        EnsureDropIndicator();
    }

    /// <inheritdoc />
    public void HideDropZone()
    {
        _isDropZoneVisible = false;
        _currentDropDataContext = null;
        RemoveDropIndicator();
    }

    /// <inheritdoc />
    public void HighlightDropZone()
    {
        if (_dropIndicator != null)
        {
            _dropIndicator.Opacity = 0.72;
        }
    }

    /// <inheritdoc />
    public void UnhighlightDropZone()
    {
        if (_dropIndicator != null)
        {
            _dropIndicator.Opacity = 0.48;
            _dropIndicator.IsVisible = false;
        }

        _currentDropDataContext = null;
    }

    /// <inheritdoc />
    public void UpdateDropPosition(Control sourceControl, Point sourcePosition)
    {
        if (!_isDropZoneVisible || AssociatedObject == null)
        {
            return;
        }

        EnsureDropIndicator();
        if (_dropIndicator == null || _adornerLayer == null)
        {
            return;
        }

        ListBoxItem? targetItem = GetDropListBoxItem(sourceControl, sourcePosition);
        if (targetItem?.DataContext is not ChangelistBrowserEntry)
        {
            _currentDropDataContext = null;
            _dropIndicator.IsVisible = false;
            return;
        }

        Point itemTopLeft = targetItem.TranslatePoint(new Point(0, 0), _adornerLayer) ?? new Point();
        _currentDropDataContext = targetItem.DataContext;
        _dropIndicator.Width = AssociatedObject.Bounds.Width;
        _dropIndicator.Height = targetItem.Bounds.Height;
        _dropIndicator.IsVisible = true;

        if (_dropIndicatorTransform != null)
        {
            _dropIndicatorTransform.X = itemTopLeft.X;
            _dropIndicatorTransform.Y = itemTopLeft.Y;
        }
    }

    /// <inheritdoc />
    public object? ResolveDropDataContext(Control sourceControl, Point sourcePosition)
    {
        UpdateDropPosition(sourceControl, sourcePosition);
        return _currentDropDataContext ?? AssociatedObject?.DataContext;
    }

    private void StartDragOperation()
    {
        if (AssociatedObject == null || _dragDropService == null) return;

        _isDragStarted = true;
        _isDragging = true;

        _pointer?.Capture(AssociatedObject);
        _adornerLayer = AdornerLayer.GetAdornerLayer(AssociatedObject);

        if (_draggedControl == null && _selectedListBoxItems.Count > 0)
        {
            _draggedControl = _selectedListBoxItems[0];
        }

        // Apply visual feedback to selected items
        foreach (var item in _selectedListBoxItems)
        {
            if (item != null)
            {
                item.Classes.Add("dragging");
                item.Opacity = 0.3; // Make original items semi-transparent
            }
        }

        CreateDragPreview();

        var draggedItems = GetSelectedItems();
        _dragDropService.NotifyDragStarted(AssociatedObject, ControlId, draggedItems);

        // Show drop zone indicators for valid targets via centralized service
        _dragDropService.UpdateDropZoneVisibility(ControlId, draggedItems, true);

        Console.WriteLine($"Started drag operation on {ControlId}");
    }

    private void CreateDragPreview()
    {
        if (_adornerLayer == null) return;

        double width = PreviewWidth;
        double height = PreviewHeight;
        if (SizePreviewFromDraggedControl && _draggedControl != null)
        {
            if (_draggedControl.Bounds.Width > 1)
            {
                width = _draggedControl.Bounds.Width;
            }

            if (_draggedControl.Bounds.Height > 1)
            {
                height = _draggedControl.Bounds.Height;
            }
        }

        var brushes = ResolvePreviewBrushes();

        var preview = new Border
        {
            Width = width, Height = height,
            Background = brushes.Background,
            BorderBrush = brushes.Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false
        };

        // Add text indicator showing count of actual dragged payload items.
        var itemCount = Math.Max(1, GetSelectedItems().Length);
        var text = itemCount == 1 ? "Moving 1 item..." : $"Moving {itemCount} items...";

        var textBlock = new TextBlock
        {
            Text = text,
            Foreground = brushes.Foreground,
            FontSize = ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeRegular, 12),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        preview.Child = textBlock;
        _dragPreview = preview;
        _adornerLayer.Children.Add(preview);
    }

    private void UpdateDragPreview(Vector delta)
    {
        if (_dragPreview == null || _adornerLayer == null || AssociatedObject == null) return;

        // Convert ListBox coordinates to adorner layer coordinates and keep preview near pointer.
        var topLeft = AssociatedObject.TranslatePoint(new Point(0, 0), _adornerLayer) ?? new Point();
        Canvas.SetLeft(_dragPreview, topLeft.X + _start.X + delta.X + 8);
        Canvas.SetTop(_dragPreview, topLeft.Y + _start.Y + delta.Y + 8);
    }

    private void Cleanup(bool hideOnSuccess = false)
    {
        _isDragging = false;
        _isDragStarted = false;

        // Clean up visual feedback on selected items
        foreach (var item in _selectedListBoxItems)
        {
            if (item != null)
            {
                item.Classes.Remove("dragging");
                // On successful drop, keep items hidden until refresh removes them
                // This prevents visual persistence of moved items
                item.Opacity = hideOnSuccess ? 0.0 : 1.0;
            }
        }

        // Remove drag preview
        if (_dragPreview != null)
        {
            _adornerLayer?.Children.Remove(_dragPreview);
            _dragPreview = null;
        }

        RemoveDropIndicator();
        _isDropZoneVisible = false;

        // Hide drop zone indicators via centralized service
        _dragDropService?.UpdateDropZoneVisibility(ControlId, Array.Empty<object>(), false);

        // Clear any highlighted target
        if (_currentHighlightedTarget != null && _dragDropService != null)
        {
            _dragDropService.HighlightDropTarget(_currentHighlightedTarget, false);
            _currentHighlightedTarget = null;
        }

        // Reset state
        _pointer?.Capture(null);
        _pointer = null;
        _adornerLayer = null;
        _selectedItems.Clear();
        _selectedListBoxItems.Clear();
    }

    private void UpdateDropTargetHighlighting(Point currentPosition)
    {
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
    }

    private void CaptureSelectedItems()
    {
        _selectedItems.Clear();
        _selectedListBoxItems.Clear();

        if (AssociatedObject?.SelectedItems == null) return;

        // Capture selected data items
        foreach (var item in AssociatedObject.SelectedItems)
        {
            if (item != null)
            {
                _selectedItems.Add(item);
            }
        }

        // If the press started on an unselected row, drag that row instead of an old selection.
        object? draggedItem = _draggedControl?.DataContext;
        if (draggedItem is not null && _selectedItems.Count > 0 && !_selectedItems.Contains(draggedItem))
        {
            _selectedItems.Clear();
            _selectedItems.Add(draggedItem);
        }

        // Find corresponding ListBoxItem controls for visual feedback
        var allListBoxItems = GetAllVisibleListBoxItems();
        foreach (var listBoxItem in allListBoxItems)
        {
            if (listBoxItem?.DataContext != null && _selectedItems.Contains(listBoxItem.DataContext))
            {
                _selectedListBoxItems.Add(listBoxItem);
            }
        }

        // Fallback: if no items selected, try to find item at click position
        if (_selectedItems.Count == 0)
        {
            var hitItem = GetListBoxItemAtPosition(_start);
            if (hitItem?.DataContext != null)
            {
                _selectedItems.Add(hitItem.DataContext);
                _selectedListBoxItems.Add(hitItem);
            }
        }
    }

    private List<ListBoxItem> GetAllVisibleListBoxItems()
    {
        var items = new List<ListBoxItem>();

        if (AssociatedObject == null)
            return items;

        // Get all ListBoxItem elements from the visual tree
        var visualDescendants = AssociatedObject.GetVisualDescendants().OfType<ListBoxItem>();
        items.AddRange(visualDescendants);

        return items;
    }

    private ListBoxItem? GetListBoxItemAtPosition(Point position)
    {
        if (AssociatedObject == null)
            return null;

        var hitTestResult = AssociatedObject.InputHitTest(position);
        if (hitTestResult is Visual visual)
        {
            return visual.FindAncestorOfType<ListBoxItem>();
        }
        return null;
    }

    private ListBoxItem? GetDropListBoxItem(Control sourceControl, Point sourcePosition)
    {
        if (AssociatedObject == null)
        {
            return null;
        }

        Point? listPosition = sourceControl.TranslatePoint(sourcePosition, AssociatedObject);
        if (listPosition == null || !AssociatedObject.Bounds.Contains(listPosition.Value))
        {
            return null;
        }

        return GetListBoxItemAtPosition(listPosition.Value);
    }

    private void RegisterDropTargetIfNeeded()
    {
        if (AssociatedObject == null || _dragDropService == null || string.IsNullOrWhiteSpace(DropAcceptedTypes))
        {
            return;
        }

        Type[] acceptedTypes = ParseAcceptedTypes(DropAcceptedTypes);
        if (acceptedTypes.Length > 0)
        {
            _dragDropService.RegisterDropTarget(AssociatedObject, ControlId, acceptedTypes);
        }
    }

    private void EnsureDropIndicator()
    {
        if (AssociatedObject == null)
        {
            return;
        }

        _adornerLayer ??= AdornerLayer.GetAdornerLayer(AssociatedObject);
        if (_adornerLayer == null || _dropIndicator != null)
        {
            return;
        }

        var brushes = ResolveDropIndicatorBrushes();
        _dropIndicatorTransform = new TranslateTransform();
        _dropIndicator = new Border
        {
            IsVisible = false,
            IsHitTestVisible = false,
            Background = brushes.Background,
            BorderBrush = brushes.Border,
            BorderThickness = new Thickness(0, 0, 0, 2),
            Opacity = 0.48,
            RenderTransform = _dropIndicatorTransform,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };

        _adornerLayer.Children.Add(_dropIndicator);
    }

    private void RemoveDropIndicator()
    {
        if (_dropIndicator != null)
        {
            _adornerLayer?.Children.Remove(_dropIndicator);
            _dropIndicator = null;
            _dropIndicatorTransform = null;
        }
    }

    private static Type[] ParseAcceptedTypes(string acceptedTypes)
    {
        var typeNames = acceptedTypes.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => !string.IsNullOrEmpty(t));

        var types = new List<Type>();
        foreach (var typeName in typeNames)
        {
            string[] candidateTypes =
            [
                $"B4U.ViewModels.Tools.Pending.{typeName}",
                $"B4U.ViewModels.{typeName}",
                typeName
            ];

            foreach (string candidate in candidateTypes)
            {
                Type? type = Type.GetType(candidate);
                if (type != null)
                {
                    types.Add(type);
                    break;
                }
            }
        }

        return types.ToArray();
    }

    private (IBrush Background, IBrush Border) ResolveDropIndicatorBrushes()
    {
        var theme = ThemeResourceResolver.ResolveThemeVariant(AssociatedObject);
        var background = ThemeResourceResolver.ResolveBrushWithOpacity(
            "AppBrush.Interaction.Secondary.PointerOver",
            0.18,
            new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2), 0.18),
            theme);
        var border = ThemeResourceResolver.ResolveBrush(
            "AppBrush.Accent.Primary",
            FallbackPreviewBorder,
            theme);

        return (background, border);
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
}
