using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using B4U.Common;
using B4U.Models;
using B4U.Services.Base;
using Splat;

namespace B4U.Behaviors;

/// <summary>
/// Generic behavior that allows any control to act as a drop target for drag and drop operations.
/// Can be attached to any control type (ListBox, Panel, Canvas, Button, etc.) to participate in
/// the centralized drag/drop system via IDragDropService.
/// </summary>
public class DropTargetBehavior : Behavior<Control>, IDropTargetVisualBehavior
{
    #region Dependency Properties

    public static readonly StyledProperty<string> AcceptedTypesProperty =
        AvaloniaProperty.Register<DropTargetBehavior, string>(nameof(AcceptedTypes), "");

    public static readonly StyledProperty<bool> ShowDropZoneIndicatorProperty =
        AvaloniaProperty.Register<DropTargetBehavior, bool>(nameof(ShowDropZoneIndicator), true);

    public static readonly StyledProperty<IBrush?> DropZoneBackgroundProperty =
        AvaloniaProperty.Register<DropTargetBehavior, IBrush?>(
            nameof(DropZoneBackground),
            null);

    public static readonly StyledProperty<IBrush?> DropZoneBorderBrushProperty =
        AvaloniaProperty.Register<DropTargetBehavior, IBrush?>(
            nameof(DropZoneBorderBrush),
            null);

    public static readonly StyledProperty<double> DropZoneOpacityProperty =
        AvaloniaProperty.Register<DropTargetBehavior, double>(
            nameof(DropZoneOpacity), 1.0);

    /// <summary>
    /// Comma-separated list of ViewModel type names this drop target accepts (e.g., "PendingChangeViewModel,PendingFileViewModel")
    /// </summary>
    public string AcceptedTypes
    {
        get => GetValue(AcceptedTypesProperty);
        set => SetValue(AcceptedTypesProperty, value);
    }

    /// <summary>
    /// Whether to show visual drop zone indicators when dragging over this control
    /// </summary>
    public bool ShowDropZoneIndicator
    {
        get => GetValue(ShowDropZoneIndicatorProperty);
        set => SetValue(ShowDropZoneIndicatorProperty, value);
    }

    /// <summary>
    /// Brush used to fill the drop zone overlay. Bind from XAML for theming.
    /// </summary>
    public IBrush? DropZoneBackground
    {
        get => GetValue(DropZoneBackgroundProperty);
        set => SetValue(DropZoneBackgroundProperty, value);
    }

    /// <summary>
    /// Brush used to draw the border of the drop zone overlay. Bind from XAML for theming.
    /// </summary>
    public IBrush? DropZoneBorderBrush
    {
        get => GetValue(DropZoneBorderBrushProperty);
        set => SetValue(DropZoneBorderBrushProperty, value);
    }

    /// <summary>
    /// Opacity applied to the entire drop zone overlay (0.0 - 1.0). Multiplies brush alpha.
    /// </summary>
    public double DropZoneOpacity
    {
        get => GetValue(DropZoneOpacityProperty);
        set => SetValue(DropZoneOpacityProperty, value);
    }

    #endregion

    #region Fields

    private IDragDropService? _dragDropService;
    private AdornerLayer? _adornerLayer;
    private Border? _dropZoneIndicator;
    private bool _isDropTargetActive;
    private static readonly IBrush FallbackDropZoneBackground = new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2), 0.14);
    private static readonly IBrush FallbackDropZoneBorderBrush = new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2), 0.6);
    private static readonly IBrush FallbackDropZoneBackgroundHighlight = new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2), 0.24);
    private static readonly IBrush FallbackDropZoneBorderBrushHighlight = new SolidColorBrush(Color.FromRgb(0x2E, 0x5C, 0x8A), 0.95);

    #endregion

    #region Behavior Lifecycle

    protected override void OnAttached()
    {
        base.OnAttached();

        if (AssociatedObject == null)
            return;

        // Get drag/drop service from DI container
        _dragDropService = Locator.Current.GetService<IDragDropService>();

        if (_dragDropService != null)
        {
            // Parse accepted types from the AcceptedTypes property
            var acceptedTypes = ParseAcceptedTypes();
            var targetId = $"DropTarget_{AssociatedObject.GetHashCode()}";
            
            // Register this control as a drop target with the service
            _dragDropService.RegisterDropTarget(AssociatedObject, targetId, acceptedTypes);

            // Listen for drag operations
            _dragDropService.DragStarted += OnExternalDragStarted;
            _dragDropService.DragEnded += OnExternalDragEnded;
        }

        // Defer resolving the AdornerLayer until the control is attached to the visual tree
        AssociatedObject.AttachedToVisualTree += OnAssociatedObjectAttachedToVisualTree;
        AssociatedObject.DetachedFromVisualTree += OnAssociatedObjectDetachedFromVisualTree;
    }

    protected override void OnDetaching()
    {
        if (_dragDropService != null && AssociatedObject != null)
        {
            // Unregister from service
            _dragDropService.UnregisterDropTarget(AssociatedObject);
            _dragDropService.DragStarted -= OnExternalDragStarted;
            _dragDropService.DragEnded -= OnExternalDragEnded;
        }

        // Unsubscribe visual tree events
        if (AssociatedObject != null)
        {
            AssociatedObject.AttachedToVisualTree -= OnAssociatedObjectAttachedToVisualTree;
            AssociatedObject.DetachedFromVisualTree -= OnAssociatedObjectDetachedFromVisualTree;
        }

        // Clean up visual indicators and adorner references
        HideDropZoneIndicator();
        _adornerLayer = null;

        base.OnDetaching();
    }

    #endregion

    #region Drag Operation Event Handlers

    private void OnExternalDragStarted(object? sender, DragStartedEventArgs e)
    {
        if (e.SourceControl == AssociatedObject)
            return;

        // Check if we can accept this drag operation
        if (AssociatedObject == null) return;
        var targetId = $"DropTarget_{AssociatedObject.GetHashCode()}";
        if (_dragDropService?.IsValidDropTarget(e.SourceId, targetId, e.DraggedItems) == true)
        {
            _isDropTargetActive = true;
            
            if (ShowDropZoneIndicator)
            {
                ShowDropZoneIndicatorVisual();
            }
        }
    }

    private void OnExternalDragEnded(object? sender, DragEndedEventArgs e)
    {
        _isDropTargetActive = false;
        HideDropZoneIndicator();
    }

    #endregion

    #region Visual Feedback

    private void ShowDropZoneIndicatorVisual()
    {
        if (AssociatedObject == null || !IsActuallyVisible(AssociatedObject))
        {
            return;
        }

        // Lazily resolve adorner layer in case OnAttached ran before visual tree attachment
        if (_adornerLayer == null)
            TryResolveAdornerLayer();

        if (_adornerLayer == null || _dropZoneIndicator != null || AssociatedObject == null)
            return;

        _dropZoneIndicator = new Border
        {
            CornerRadius = new CornerRadius(4),
            IsHitTestVisible = false,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch
        };

        ApplyDropZoneStyle(isHighlighted: false);

        AdornerLayer.SetAdornedElement(_dropZoneIndicator, AssociatedObject);
        _adornerLayer.Children.Add(_dropZoneIndicator);
    }

    /// <summary>
    /// Public method to show drop zone indicator (called by DragDropService)
    /// </summary>
    public void ShowDropZone()
    {
        ShowDropZoneIndicatorVisual();
        ApplyDropZoneStyle(isHighlighted: false);
    }

    /// <summary>
    /// Public method to hide drop zone indicator (called by DragDropService)
    /// </summary>
    public void HideDropZone()
    {
        HideDropZoneIndicator();
    }

    /// <summary>
    /// Highlight the drop zone when dragged item is directly over this target
    /// </summary>
    public void HighlightDropZone()
    {
        ApplyDropZoneStyle(isHighlighted: true);
    }

    /// <summary>
    /// Reset drop zone to normal appearance when no longer hovering
    /// </summary>
    public void UnhighlightDropZone()
    {
        ApplyDropZoneStyle(isHighlighted: false);
    }

    /// <inheritdoc />
    public void UpdateDropPosition(Control sourceControl, Point sourcePosition)
    {
    }

    /// <inheritdoc />
    public object? ResolveDropDataContext(Control sourceControl, Point sourcePosition)
    {
        return AssociatedObject?.DataContext;
    }

    private void HideDropZoneIndicator()
    {
        if (_dropZoneIndicator != null && _adornerLayer != null)
        {
            _adornerLayer.Children.Remove(_dropZoneIndicator);
            _dropZoneIndicator = null;
        }
    }

    #endregion

    #region Public Methods

    /// <summary>
    /// Checks if this control is currently an active drop target
    /// </summary>
    public bool IsActiveDropTarget => _isDropTargetActive;

    /// <summary>
    /// Manually trigger drop zone indicator visibility (useful for testing)
    /// </summary>
    public void SetDropZoneVisible(bool visible)
    {
        if (visible && ShowDropZoneIndicator)
        {
            ShowDropZoneIndicatorVisual();
        }
        else
        {
            HideDropZoneIndicator();
        }
    }

    #endregion

    #region Helpers

    private void OnAssociatedObjectAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        TryResolveAdornerLayer();
        // If a drag is already active when we attach, show the indicator now
        if (_isDropTargetActive && ShowDropZoneIndicator)
        {
            ShowDropZoneIndicatorVisual();
        }
    }

    private void OnAssociatedObjectDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        HideDropZoneIndicator();
        _adornerLayer = null;
    }

    private void TryResolveAdornerLayer()
    {
        if (AssociatedObject == null)
            return;

        // First try to find a local adorner layer up the visual tree
        _adornerLayer ??= AdornerLayer.GetAdornerLayer(AssociatedObject);
    }

    #endregion

    #region Type Parsing

    private Type[] ParseAcceptedTypes()
    {
        if (string.IsNullOrWhiteSpace(AcceptedTypes))
            return Array.Empty<Type>();

        var typeNames = AcceptedTypes.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => !string.IsNullOrEmpty(t));

        var types = new List<Type>();
        
        foreach (var typeName in typeNames)
        {
            // Try to resolve type from common namespaces
            var candidateTypes = new[]
            {
                $"B4U.ViewModels.Tools.Pending.{typeName}",
                $"B4U.ViewModels.{typeName}",
                typeName // Fully qualified name
            };

            foreach (var candidate in candidateTypes)
            {
                var type = Type.GetType(candidate);
                if (type != null)
                {
                    types.Add(type);
                    break;
                }
            }
        }

        return types.ToArray();
    }

    #endregion

    private void ApplyDropZoneStyle(bool isHighlighted)
    {
        if (_dropZoneIndicator == null)
        {
            return;
        }

        _dropZoneIndicator.Background = ResolveDropZoneBackground(isHighlighted);
        _dropZoneIndicator.BorderBrush = ResolveDropZoneBorderBrush(isHighlighted);
        _dropZoneIndicator.BorderThickness = isHighlighted ? new Thickness(3) : new Thickness(2);
        _dropZoneIndicator.Opacity = isHighlighted
            ? Math.Clamp(DropZoneOpacity * 1.4, 0.0, 1.0)
            : DropZoneOpacity;
    }

    private IBrush ResolveDropZoneBackground(bool isHighlighted)
    {
        if (DropZoneBackground is IBrush configuredBrush)
        {
            return isHighlighted ? AmplifyOpacity(configuredBrush, 1.8) : configuredBrush;
        }

        var theme = ThemeResourceResolver.ResolveThemeVariant(AssociatedObject);
        return isHighlighted
            ? ThemeResourceResolver.ResolveBrushWithOpacity(
                "AppBrush.Interaction.Secondary.PointerOver",
                0.24,
                FallbackDropZoneBackgroundHighlight,
                theme)
            : ThemeResourceResolver.ResolveBrushWithOpacity(
                "AppBrush.Success.Subtle",
                0.14,
                FallbackDropZoneBackground,
                theme);
    }

    private IBrush ResolveDropZoneBorderBrush(bool isHighlighted)
    {
        if (DropZoneBorderBrush is IBrush configuredBrush)
        {
            return isHighlighted ? AmplifyOpacity(configuredBrush, 2.0) : configuredBrush;
        }

        var theme = ThemeResourceResolver.ResolveThemeVariant(AssociatedObject);
        return isHighlighted
            ? ThemeResourceResolver.ResolveBrushWithOpacity(
                "AppBrush.Interaction.Secondary",
                0.95,
                FallbackDropZoneBorderBrushHighlight,
                theme)
            : ThemeResourceResolver.ResolveBrushWithOpacity(
                "AppBrush.Interaction.Secondary",
                0.6,
                FallbackDropZoneBorderBrush,
                theme);
    }

    private static IBrush AmplifyOpacity(IBrush brush, double factor)
    {
        if (brush is ISolidColorBrush solid)
        {
            return new SolidColorBrush(solid.Color, Math.Clamp(solid.Opacity * factor, 0.0, 1.0));
        }

        return brush;
    }

    private static bool IsActuallyVisible(Control control)
    {
        if (!control.IsVisible)
        {
            return false;
        }

        Visual? current = control;
        while (current != null)
        {
            if (current is Visual v && !v.IsVisible)
            {
                return false;
            }

            current = current.GetVisualParent();
        }

        return true;
    }
}
