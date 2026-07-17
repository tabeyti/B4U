using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Input;

namespace B4U.UI.Controls;

/// <summary>
/// Hosts one item in a <see cref="CustomizeableToolBar"/>.
/// </summary>
[PseudoClasses(
    EditingPseudoClass,
    HiddenPseudoClass,
    DraggingPseudoClass,
    FixedPseudoClass,
    VerticalPseudoClass,
    DropBeforePseudoClass,
    DropAfterPseudoClass)]
[TemplatePart(DragHandlePartName, typeof(Control))]
[TemplatePart(VisibilityButtonPartName, typeof(Button))]
public sealed class CustomizeableToolBarItemContainer : ContentControl
{
    /// <summary>
    /// Pseudo-class applied while the owning toolbar is being edited.
    /// </summary>
    internal const string EditingPseudoClass = ":editing";

    /// <summary>
    /// Pseudo-class applied when the item is hidden outside edit mode.
    /// </summary>
    internal const string HiddenPseudoClass = ":hidden";

    /// <summary>
    /// Pseudo-class applied while the item is being dragged.
    /// </summary>
    internal const string DraggingPseudoClass = ":dragging";

    /// <summary>
    /// Pseudo-class applied when the item cannot be reordered.
    /// </summary>
    internal const string FixedPseudoClass = ":fixed";

    /// <summary>
    /// Pseudo-class applied when the owning toolbar is vertical.
    /// </summary>
    internal const string VerticalPseudoClass = ":vertical";

    /// <summary>
    /// Pseudo-class applied to the insertion target before which the dragged item will be placed.
    /// </summary>
    internal const string DropBeforePseudoClass = ":drop-before";

    /// <summary>
    /// Pseudo-class applied to the insertion target after which the dragged item will be placed.
    /// </summary>
    internal const string DropAfterPseudoClass = ":drop-after";

    /// <summary>
    /// Gets the required template part name for the drag handle.
    /// </summary>
    public const string DragHandlePartName = "PART_DragHandle";

    /// <summary>
    /// Gets the required template part name for the visibility button.
    /// </summary>
    public const string VisibilityButtonPartName = "PART_VisibilityButton";

    private Control? _dragHandle;
    private Button? _visibilityButton;
    private INotifyPropertyChanged? _observableItem;

    static CustomizeableToolBarItemContainer()
    {
        IsPointerOverProperty.Changed.AddClassHandler<CustomizeableToolBarItemContainer, bool>(
            static (container, args) =>
                container.Owner?.SetItemPointerOver(container, args.NewValue.Value));
    }

    internal CustomizeableToolBar? Owner { get; set; }

    internal bool IsDragging
    {
        set => PseudoClasses.Set(DraggingPseudoClass, value);
    }

    internal void SetDropIndicator(bool before, bool after)
    {
        PseudoClasses.Set(DropBeforePseudoClass, before);
        PseudoClasses.Set(DropAfterPseudoClass, after);
    }

    /// <inheritdoc/>
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        DetachTemplateHandlers();
        base.OnApplyTemplate(e);

        _dragHandle = e.NameScope.Find<Control>(DragHandlePartName);
        _visibilityButton = e.NameScope.Find<Button>(VisibilityButtonPartName);

        if (_dragHandle is not null)
        {
            _dragHandle.PointerPressed += OnDragHandlePointerPressed;
            _dragHandle.PointerMoved += OnDragHandlePointerMoved;
            _dragHandle.PointerReleased += OnDragHandlePointerReleased;
            _dragHandle.PointerCaptureLost += OnDragHandlePointerCaptureLost;
        }

        if (_visibilityButton is not null)
        {
            _visibilityButton.Click += OnVisibilityButtonClick;
        }

        RefreshState();
    }

    internal void ObserveItem(object? item)
    {
        if (_observableItem is not null)
        {
            _observableItem.PropertyChanged -= OnItemPropertyChanged;
        }

        _observableItem = item as INotifyPropertyChanged;
        if (_observableItem is not null)
        {
            _observableItem.PropertyChanged += OnItemPropertyChanged;
        }

        RefreshState();
    }

    internal void RefreshState()
    {
        bool isEditing = Owner?.IsEditing == true;
        bool isVisible = Content is not ICustomizeableToolBarItem item || item.IsToolbarVisible;
        bool canHide = Content is ICustomizeableToolBarItem hideable && hideable.CanHide;
        bool canReorder = Content is not ICustomizeableToolBarItem reorderable || reorderable.CanReorder;

        IsVisible = isEditing || isVisible;
        PseudoClasses.Set(EditingPseudoClass, isEditing);
        PseudoClasses.Set(HiddenPseudoClass, !isVisible);
        PseudoClasses.Set(FixedPseudoClass, !canReorder);
        PseudoClasses.Set(VerticalPseudoClass, Owner?.Orientation == Avalonia.Layout.Orientation.Vertical);

        if (_visibilityButton is not null)
        {
            _visibilityButton.IsVisible = isEditing && canHide;
        }

        if (_dragHandle is not null)
        {
            _dragHandle.IsVisible = isEditing && canReorder;
        }
    }

    internal void StopObservingItem()
    {
        if (_observableItem is not null)
        {
            _observableItem.PropertyChanged -= OnItemPropertyChanged;
            _observableItem = null;
        }
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName)
            || e.PropertyName == nameof(ICustomizeableToolBarItem.IsToolbarVisible)
            || e.PropertyName == nameof(ICustomizeableToolBarItem.CanHide)
            || e.PropertyName == nameof(ICustomizeableToolBarItem.CanReorder))
        {
            RefreshState();
        }
    }

    private void OnVisibilityButtonClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Owner?.ToggleItemVisibility(Content);
        e.Handled = true;
    }

    private void OnDragHandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Owner?.BeginItemDrag(this, e) == true)
        {
            e.Pointer.Capture(_dragHandle);
            e.Handled = true;
        }
    }

    private void OnDragHandlePointerMoved(object? sender, PointerEventArgs e)
    {
        if (Owner?.ContinueItemDrag(this, e) == true)
        {
            e.Handled = true;
        }
    }

    private void OnDragHandlePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (Owner?.EndItemDrag(this, cancel: false) == true)
        {
            e.Handled = true;
        }
    }

    private void OnDragHandlePointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        Owner?.EndItemDrag(this, cancel: false);
    }

    private void DetachTemplateHandlers()
    {
        if (_dragHandle is not null)
        {
            _dragHandle.PointerPressed -= OnDragHandlePointerPressed;
            _dragHandle.PointerMoved -= OnDragHandlePointerMoved;
            _dragHandle.PointerReleased -= OnDragHandlePointerReleased;
            _dragHandle.PointerCaptureLost -= OnDragHandlePointerCaptureLost;
            _dragHandle = null;
        }

        if (_visibilityButton is not null)
        {
            _visibilityButton.Click -= OnVisibilityButtonClick;
            _visibilityButton = null;
        }
    }
}
