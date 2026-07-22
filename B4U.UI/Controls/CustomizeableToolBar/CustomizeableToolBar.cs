using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace B4U.UI.Controls;

/// <summary>
/// Toolbar whose items can be reordered and hidden in an explicit customization mode.
/// </summary>
[PseudoClasses(
    EditingPseudoClass,
    ExpandedPseudoClass,
    HorizontalPseudoClass,
    VerticalPseudoClass,
    ExpandLeftPseudoClass)]
[TemplatePart(EditButtonPartName, typeof(ToggleButton))]
[TemplatePart(ScrollViewerPartName, typeof(ScrollViewer))]
[TemplatePart(ExpansionHostPartName, typeof(CustomizeableToolBarExpansionHost))]
[TemplatePart(HoverIndicatorPartName, typeof(CustomizeableToolBarHoverIndicator))]
public sealed class CustomizeableToolBar : HeaderedItemsControl
{
    /// <summary>
    /// Pseudo-class applied while customization is active.
    /// </summary>
    public const string EditingPseudoClass = ":editing";

    /// <summary>
    /// Pseudo-class applied while the detail overlay is revealed.
    /// </summary>
    public const string ExpandedPseudoClass = ":expanded";

    /// <summary>
    /// Pseudo-class applied for horizontal layout.
    /// </summary>
    public const string HorizontalPseudoClass = ":horizontal";

    /// <summary>
    /// Pseudo-class applied for vertical layout.
    /// </summary>
    public const string VerticalPseudoClass = ":vertical";

    /// <summary>
    /// Pseudo-class applied when the detail surface reveals toward the left.
    /// </summary>
    public const string ExpandLeftPseudoClass = ":expand-left";

    /// <summary>
    /// Gets the required template part name for the edit toggle.
    /// </summary>
    public const string EditButtonPartName = "PART_EditButton";

    /// <summary>
    /// Gets the required template part name for the item scroll viewer.
    /// </summary>
    public const string ScrollViewerPartName = "PART_ScrollViewer";

    /// <summary>
    /// Gets the required template part name for the expanded detail host.
    /// </summary>
    public const string ExpansionHostPartName = "PART_ExpansionHost";

    /// <summary>
    /// Gets the optional template part name for the shared item-hover indicator.
    /// </summary>
    public const string HoverIndicatorPartName = "PART_HoverIndicator";

    private const double DragThreshold = 4;
    private const double AutoScrollEdgeDistance = 28;
    private const double AutoScrollStep = 12;
    private const double DefaultExpandedExtent = 320;
    private static readonly TimeSpan DefaultExpansionDelay = TimeSpan.FromMilliseconds(850);
    private static readonly TimeSpan DefaultExpansionDuration = TimeSpan.FromMilliseconds(160);
    private static readonly TimeSpan DefaultCollapseDelay = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan ReorderAnimationDuration = TimeSpan.FromMilliseconds(160);
    private static readonly ITemplate<Panel?> DefaultItemsPanel =
        new FuncTemplate<Panel?>(() => new CustomizeableToolBarPanel());

    private readonly Dictionary<CustomizeableToolBarItemContainer, double> _dragOrigins = [];
    private readonly Dictionary<object, bool> _visibilitySnapshot = new(ReferenceEqualityComparer.Instance);
    private readonly List<object> _orderSnapshot = [];
    private CustomizeableToolBarItemContainer? _draggedContainer;
    private object? _draggedItem;
    private IPointer? _dragPointer;
    private Point _dragStartPoint;
    private Point _latestPointerPoint;
    private int _draggedIndex = -1;
    private int _targetIndex = -1;
    private bool _hasExceededDragThreshold;
    private bool _isCancelingEdit;
    private bool _isPointerOverCompactSurface;
    private bool _isPointerOverExpansionHost;
    private ScrollViewer? _scrollViewer;
    private CustomizeableToolBarExpansionHost? _expansionHost;
    private CustomizeableToolBarHoverIndicator? _hoverIndicator;
    private CustomizeableToolBarItemContainer? _hoveredContainer;
    private Window? _hostWindow;
    private IDisposable? _pendingExpansion;
    private IDisposable? _pendingCollapse;
    private IDisposable? _pendingPopupClose;
    private bool _isExpansionPopupOpen;

    /// <summary>
    /// Defines the <see cref="Orientation"/> property.
    /// </summary>
    public static readonly StyledProperty<Orientation> OrientationProperty =
        StackPanel.OrientationProperty.AddOwner<CustomizeableToolBar>();

    /// <summary>
    /// Defines the <see cref="ExpansionDirection"/> property.
    /// </summary>
    public static readonly StyledProperty<CustomizeableToolBarExpansionDirection> ExpansionDirectionProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, CustomizeableToolBarExpansionDirection>(
            nameof(ExpansionDirection),
            CustomizeableToolBarExpansionDirection.Right);

    /// <summary>
    /// Defines the <see cref="IsEditing"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsEditingProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, bool>(nameof(IsEditing));

    /// <summary>
    /// Defines the <see cref="CanCustomize"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> CanCustomizeProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, bool>(nameof(CanCustomize), true);

    /// <summary>
    /// Defines the <see cref="ExpansionMode"/> property.
    /// </summary>
    public static readonly StyledProperty<CustomizeableToolBarExpansionMode> ExpansionModeProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, CustomizeableToolBarExpansionMode>(nameof(ExpansionMode));

    /// <summary>
    /// Defines the <see cref="ExpandedItemTemplate"/> property.
    /// </summary>
    public static readonly StyledProperty<IDataTemplate?> ExpandedItemTemplateProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, IDataTemplate?>(nameof(ExpandedItemTemplate));

    /// <summary>
    /// Defines the <see cref="ExpansionDelay"/> property.
    /// </summary>
    public static readonly StyledProperty<TimeSpan> ExpansionDelayProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, TimeSpan>(nameof(ExpansionDelay), DefaultExpansionDelay);

    /// <summary>
    /// Defines the <see cref="CollapseDelay"/> property.
    /// </summary>
    public static readonly StyledProperty<TimeSpan> CollapseDelayProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, TimeSpan>(nameof(CollapseDelay), DefaultCollapseDelay);

    /// <summary>
    /// Defines the <see cref="ExpansionDuration"/> property.
    /// </summary>
    public static readonly StyledProperty<TimeSpan> ExpansionDurationProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, TimeSpan>(nameof(ExpansionDuration), DefaultExpansionDuration);

    /// <summary>
    /// Defines the <see cref="ExpandedExtent"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ExpandedExtentProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, double>(nameof(ExpandedExtent), DefaultExpandedExtent);

    /// <summary>
    /// Defines the <see cref="IsHoverIndicatorEnabled"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsHoverIndicatorEnabledProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, bool>(nameof(IsHoverIndicatorEnabled), true);

    /// <summary>
    /// Defines the <see cref="HoverIndicatorDuration"/> property.
    /// </summary>
    public static readonly StyledProperty<TimeSpan> HoverIndicatorDurationProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, TimeSpan>(
            nameof(HoverIndicatorDuration),
            TimeSpan.FromMilliseconds(140));

    /// <summary>
    /// Defines the <see cref="IsExpanded"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsExpandedProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, bool>(nameof(IsExpanded));

    /// <summary>
    /// Defines the read-only <see cref="IsExpansionPopupOpen"/> property.
    /// </summary>
    public static readonly DirectProperty<CustomizeableToolBar, bool> IsExpansionPopupOpenProperty =
        AvaloniaProperty.RegisterDirect<CustomizeableToolBar, bool>(
            nameof(IsExpansionPopupOpen),
            toolbar => toolbar.IsExpansionPopupOpen);

    /// <summary>
    /// Defines the <see cref="ReorderCommand"/> property.
    /// </summary>
    public static readonly StyledProperty<ICommand?> ReorderCommandProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, ICommand?>(nameof(ReorderCommand));

    /// <summary>
    /// Defines the <see cref="VisibilityChangedCommand"/> property.
    /// </summary>
    public static readonly StyledProperty<ICommand?> VisibilityChangedCommandProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, ICommand?>(nameof(VisibilityChangedCommand));

    /// <summary>
    /// Defines the <see cref="CustomizationCompletedCommand"/> property.
    /// </summary>
    public static readonly StyledProperty<ICommand?> CustomizationCompletedCommandProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, ICommand?>(nameof(CustomizationCompletedCommand));

    /// <summary>
    /// Defines the <see cref="CustomizationCanceledCommand"/> property.
    /// </summary>
    public static readonly StyledProperty<ICommand?> CustomizationCanceledCommandProperty =
        AvaloniaProperty.Register<CustomizeableToolBar, ICommand?>(nameof(CustomizationCanceledCommand));

    /// <summary>
    /// Raised after an item has been moved in the source collection.
    /// </summary>
    public event EventHandler<CustomizeableToolBarItemReorderedEventArgs>? ItemReordered;

    /// <summary>
    /// Raised after an item's toolbar visibility has changed.
    /// </summary>
    public event EventHandler<CustomizeableToolBarItemVisibilityChangedEventArgs>? ItemVisibilityChanged;

    /// <summary>
    /// Raised when an edit session is committed.
    /// </summary>
    public event EventHandler? CustomizationCompleted;

    /// <summary>
    /// Raised when an edit session is canceled and its snapshot restored.
    /// </summary>
    public event EventHandler? CustomizationCanceled;

    /// <summary>
    /// Gets or sets the toolbar layout orientation.
    /// </summary>
    public Orientation Orientation
    {
        get => GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    /// <summary>
    /// Gets or sets the direction in which vertical toolbar detail is revealed.
    /// </summary>
    public CustomizeableToolBarExpansionDirection ExpansionDirection
    {
        get => GetValue(ExpansionDirectionProperty);
        set => SetValue(ExpansionDirectionProperty, value);
    }

    /// <summary>
    /// Gets or sets whether item customization is active.
    /// </summary>
    public bool IsEditing
    {
        get => GetValue(IsEditingProperty);
        set => SetValue(IsEditingProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the edit affordance is available.
    /// </summary>
    public bool CanCustomize
    {
        get => GetValue(CanCustomizeProperty);
        set => SetValue(CanCustomizeProperty, value);
    }

    /// <summary>
    /// Gets or sets how the expanded detail surface is activated.
    /// </summary>
    public CustomizeableToolBarExpansionMode ExpansionMode
    {
        get => GetValue(ExpansionModeProperty);
        set => SetValue(ExpansionModeProperty, value);
    }

    /// <summary>
    /// Gets or sets the template used by entries in the expanded detail surface.
    /// </summary>
    public IDataTemplate? ExpandedItemTemplate
    {
        get => GetValue(ExpandedItemTemplateProperty);
        set => SetValue(ExpandedItemTemplateProperty, value);
    }

    /// <summary>
    /// Gets or sets the hover duration required before expansion.
    /// </summary>
    public TimeSpan ExpansionDelay
    {
        get => GetValue(ExpansionDelayProperty);
        set => SetValue(ExpansionDelayProperty, value);
    }

    /// <summary>
    /// Gets or sets the pointer-exit grace period before collapse.
    /// </summary>
    public TimeSpan CollapseDelay
    {
        get => GetValue(CollapseDelayProperty);
        set => SetValue(CollapseDelayProperty, value);
    }

    /// <summary>
    /// Gets or sets the expansion animation duration. Set to zero to disable motion.
    /// </summary>
    public TimeSpan ExpansionDuration
    {
        get => GetValue(ExpansionDurationProperty);
        set => SetValue(ExpansionDurationProperty, value);
    }

    /// <summary>
    /// Gets or sets the width of the vertical expanded overlay.
    /// </summary>
    public double ExpandedExtent
    {
        get => GetValue(ExpandedExtentProperty);
        set => SetValue(ExpandedExtentProperty, value);
    }

    /// <summary>
    /// Gets or sets whether one shared outline follows the compact item under the pointer.
    /// </summary>
    public bool IsHoverIndicatorEnabled
    {
        get => GetValue(IsHoverIndicatorEnabledProperty);
        set => SetValue(IsHoverIndicatorEnabledProperty, value);
    }

    /// <summary>
    /// Gets or sets how quickly the shared hover outline fades in and out.
    /// </summary>
    public TimeSpan HoverIndicatorDuration
    {
        get => GetValue(HoverIndicatorDurationProperty);
        set => SetValue(HoverIndicatorDurationProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the expanded detail surface is revealed.
    /// </summary>
    public bool IsExpanded
    {
        get => GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    /// <summary>
    /// Gets whether the expansion popup is retained for reveal or exit animation.
    /// </summary>
    public bool IsExpansionPopupOpen
    {
        get => _isExpansionPopupOpen;
        private set => SetAndRaise(IsExpansionPopupOpenProperty, ref _isExpansionPopupOpen, value);
    }

    /// <summary>
    /// Gets or sets the command notified after an item reorder.
    /// </summary>
    public ICommand? ReorderCommand
    {
        get => GetValue(ReorderCommandProperty);
        set => SetValue(ReorderCommandProperty, value);
    }

    /// <summary>
    /// Gets or sets the command notified after an item visibility change.
    /// </summary>
    public ICommand? VisibilityChangedCommand
    {
        get => GetValue(VisibilityChangedCommandProperty);
        set => SetValue(VisibilityChangedCommandProperty, value);
    }

    /// <summary>
    /// Gets or sets the command invoked when customization is committed.
    /// </summary>
    public ICommand? CustomizationCompletedCommand
    {
        get => GetValue(CustomizationCompletedCommandProperty);
        set => SetValue(CustomizationCompletedCommandProperty, value);
    }

    /// <summary>
    /// Gets or sets the command invoked when customization is canceled.
    /// </summary>
    public ICommand? CustomizationCanceledCommand
    {
        get => GetValue(CustomizationCanceledCommandProperty);
        set => SetValue(CustomizationCanceledCommandProperty, value);
    }

    static CustomizeableToolBar()
    {
        IsTabStopProperty.OverrideDefaultValue<CustomizeableToolBar>(false);
        ItemsPanelProperty.OverrideDefaultValue<CustomizeableToolBar>(DefaultItemsPanel);
        OrientationProperty.OverrideDefaultValue<CustomizeableToolBar>(Orientation.Horizontal);
        OrientationProperty.Changed.AddClassHandler<CustomizeableToolBar, Orientation>(
            static (toolbar, _) => toolbar.UpdateOrientationPseudoClasses());
        ExpansionDirectionProperty.Changed.AddClassHandler<CustomizeableToolBar, CustomizeableToolBarExpansionDirection>(
            static (toolbar, _) => toolbar.UpdateExpansionDirectionPseudoClass());
        IsEditingProperty.Changed.AddClassHandler<CustomizeableToolBar, bool>(
            static (toolbar, args) => toolbar.OnIsEditingChanged(args.OldValue.Value, args.NewValue.Value));
        IsExpandedProperty.Changed.AddClassHandler<CustomizeableToolBar, bool>(
            static (toolbar, args) => toolbar.OnIsExpandedChanged(args.NewValue.Value));
        ExpansionModeProperty.Changed.AddClassHandler<CustomizeableToolBar, CustomizeableToolBarExpansionMode>(
            static (toolbar, _) => toolbar.CoerceExpansionState());
        IsHoverIndicatorEnabledProperty.Changed.AddClassHandler<CustomizeableToolBar, bool>(
            static (toolbar, args) => toolbar.OnHoverIndicatorEnabledChanged(args.NewValue.Value));
        IsPointerOverProperty.Changed.AddClassHandler<CustomizeableToolBar, bool>(
            static (toolbar, args) => toolbar.OnCompactPointerOverChanged(args.NewValue.Value));
    }

    /// <summary>
    /// Moves an item in a mutable <see cref="IList"/> source and notifies customization listeners.
    /// </summary>
    /// <returns>True when the item was moved; otherwise false.</returns>
    public bool MoveItem(int oldIndex, int newIndex)
    {
        return MoveItemCore(oldIndex, newIndex, animate: true);
    }

    private bool MoveItemCore(int oldIndex, int newIndex, bool animate)
    {
        IList? source = GetMutableItems();
        if (source is null
            || oldIndex < 0
            || newIndex < 0
            || oldIndex >= source.Count
            || newIndex >= source.Count
            || oldIndex == newIndex)
        {
            return false;
        }

        object? item = source[oldIndex];
        if (item is null || item is ICustomizeableToolBarItem { CanReorder: false })
        {
            return false;
        }

        Dictionary<CustomizeableToolBarItemContainer, Point>? previousPositions =
            animate ? CaptureContainerPositions() : null;
        source.RemoveAt(oldIndex);
        source.Insert(newIndex, item);

        CustomizeableToolBarItemReorderedEventArgs args = new(item, oldIndex, newIndex);
        ItemReordered?.Invoke(this, args);
        ExecuteIfPossible(ReorderCommand, args);

        if (previousPositions is not null)
        {
            Dispatcher.UIThread.Post(
                () => AnimateReorderedContainers(previousPositions),
                DispatcherPriority.Loaded);
        }

        return true;
    }

    /// <summary>
    /// Changes an item's toolbar visibility and notifies customization listeners.
    /// </summary>
    /// <returns>True when the visibility changed; otherwise false.</returns>
    public bool SetItemVisibility(object? item, bool isVisible)
    {
        if (item is not ICustomizeableToolBarItem toolbarItem
            || !toolbarItem.CanHide
            || toolbarItem.IsToolbarVisible == isVisible)
        {
            return false;
        }

        toolbarItem.IsToolbarVisible = isVisible;
        RefreshItemContainers();

        CustomizeableToolBarItemVisibilityChangedEventArgs args = new(item, isVisible);
        ItemVisibilityChanged?.Invoke(this, args);
        ExecuteIfPossible(VisibilityChangedCommand, args);
        return true;
    }

    /// <summary>
    /// Cancels customization, restores the entry snapshot, and exits edit mode.
    /// </summary>
    public void CancelCustomization()
    {
        if (!IsEditing)
        {
            return;
        }

        _isCancelingEdit = true;
        try
        {
            RestoreSnapshot();
            IsEditing = false;
        }
        finally
        {
            _isCancelingEdit = false;
        }

        CustomizationCanceled?.Invoke(this, EventArgs.Empty);
        ExecuteIfPossible(CustomizationCanceledCommand, null);
    }

    /// <inheritdoc/>
    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey)
    {
        return NeedsContainer<CustomizeableToolBarItemContainer>(item, out recycleKey);
    }

    /// <inheritdoc/>
    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey)
    {
        return new CustomizeableToolBarItemContainer();
    }

    /// <inheritdoc/>
    protected override void PrepareContainerForItemOverride(Control element, object? item, int index)
    {
        base.PrepareContainerForItemOverride(element, item, index);
        if (element is CustomizeableToolBarItemContainer container)
        {
            container.Owner = this;
            container.ObserveItem(item);
        }
    }

    /// <inheritdoc/>
    protected override void ClearContainerForItemOverride(Control element)
    {
        if (element is CustomizeableToolBarItemContainer container)
        {
            ClearHoverTarget(container);
            container.StopObservingItem();
            container.Owner = null;
        }

        base.ClearContainerForItemOverride(element);
    }

    /// <inheritdoc/>
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        DetachExpansionHostHandlers();
        base.OnApplyTemplate(e);
        _scrollViewer = e.NameScope.Find<ScrollViewer>(ScrollViewerPartName);
        _expansionHost = e.NameScope.Find<CustomizeableToolBarExpansionHost>(ExpansionHostPartName);
        _hoverIndicator = e.NameScope.Find<CustomizeableToolBarHoverIndicator>(HoverIndicatorPartName);
        if (_expansionHost is not null)
        {
            _expansionHost.PointerEntered += OnExpansionHostPointerEntered;
            _expansionHost.PointerExited += OnExpansionHostPointerExited;
        }
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Key == Key.Escape && IsEditing)
        {
            CancelCustomization();
            e.Handled = true;
            return;
        }

        if (!IsEditing || e.KeyModifiers != KeyModifiers.Control)
        {
            return;
        }

        bool previous = Orientation == Orientation.Horizontal ? e.Key == Key.Left : e.Key == Key.Up;
        bool next = Orientation == Orientation.Horizontal ? e.Key == Key.Right : e.Key == Key.Down;
        if (!previous && !next)
        {
            return;
        }

        CustomizeableToolBarItemContainer? container = e.Source as CustomizeableToolBarItemContainer
            ?? (e.Source as Control)?.FindAncestorOfType<CustomizeableToolBarItemContainer>();
        if (container is null)
        {
            return;
        }

        int oldIndex = IndexFromContainer(container);
        int newIndex = oldIndex + (previous ? -1 : 1);
        e.Handled = MoveItem(oldIndex, newIndex);
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        SubscribeToHostWindow();
        UpdateOrientationPseudoClasses();
        UpdateExpansionDirectionPseudoClass();
        RefreshItemContainers();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnsubscribeFromHostWindow();
        DetachExpansionHostHandlers();
        CancelExpansionTimers();
        IsExpansionPopupOpen = false;
        _hoveredContainer = null;
        _hoverIndicator = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void SubscribeToHostWindow()
    {
        if (TopLevel.GetTopLevel(this) is not Window window || ReferenceEquals(window, _hostWindow))
        {
            return;
        }

        UnsubscribeFromHostWindow();
        _hostWindow = window;
        window.Deactivated += OnHostWindowDeactivated;
    }

    private void UnsubscribeFromHostWindow()
    {
        if (_hostWindow is null)
        {
            return;
        }

        _hostWindow.Deactivated -= OnHostWindowDeactivated;
        _hostWindow = null;
    }

    private void OnHostWindowDeactivated(object? sender, EventArgs e)
    {
        _hoverIndicator?.Hide();
        CollapseExpansion(immediate: true);
    }

    internal void ToggleItemVisibility(object? item)
    {
        if (item is ICustomizeableToolBarItem toolbarItem)
        {
            SetItemVisibility(item, !toolbarItem.IsToolbarVisible);
        }
    }

    internal void SetItemPointerOver(CustomizeableToolBarItemContainer container, bool isPointerOver)
    {
        if (isPointerOver)
        {
            _hoveredContainer = container;
            UpdateHoverIndicator();
        }
        else
        {
            ClearHoverTarget(container);
        }
    }

    internal bool BeginItemDrag(CustomizeableToolBarItemContainer container, PointerPressedEventArgs e)
    {
        if (!IsEditing
            || container.Content is ICustomizeableToolBarItem { CanReorder: false }
            || !e.GetCurrentPoint(container).Properties.IsLeftButtonPressed)
        {
            return false;
        }

        _draggedContainer = container;
        _draggedItem = container.Content;
        _dragPointer = e.Pointer;
        _dragStartPoint = e.GetPosition(this);
        _latestPointerPoint = _dragStartPoint;
        _draggedIndex = IndexFromContainer(container);
        _targetIndex = _draggedIndex;
        _hasExceededDragThreshold = false;
        PrepareDragTransforms();
        return true;
    }

    internal bool ContinueItemDrag(CustomizeableToolBarItemContainer container, PointerEventArgs e)
    {
        if (_draggedContainer != container || _dragPointer != e.Pointer)
        {
            return false;
        }

        _latestPointerPoint = e.GetPosition(this);
        double distance = Orientation == Orientation.Horizontal
            ? Math.Abs(_latestPointerPoint.X - _dragStartPoint.X)
            : Math.Abs(_latestPointerPoint.Y - _dragStartPoint.Y);

        if (!_hasExceededDragThreshold)
        {
            if (distance < DragThreshold)
            {
                return true;
            }

            _hasExceededDragThreshold = true;
            container.IsDragging = true;
        }

        AutoScrollDuringDrag();
        UpdateDraggedTransform();
        UpdateDragTargets();

        return true;
    }

    internal bool EndItemDrag(CustomizeableToolBarItemContainer container, bool cancel)
    {
        if (_draggedContainer != container)
        {
            return false;
        }

        int oldIndex = _draggedIndex;
        int newIndex = _targetIndex;
        object? draggedItem = _draggedItem;

        ResetDragVisuals();
        container.IsDragging = false;
        _draggedContainer = null;
        _draggedItem = null;
        _dragPointer = null;
        _draggedIndex = -1;
        _targetIndex = -1;
        _hasExceededDragThreshold = false;

        if (!cancel
            && draggedItem is not null
            && oldIndex >= 0
            && newIndex >= 0
            && oldIndex != newIndex)
        {
            MoveItemCore(oldIndex, newIndex, animate: false);
        }

        return true;
    }

    private void OnIsEditingChanged(bool oldValue, bool newValue)
    {
        PseudoClasses.Set(EditingPseudoClass, newValue);
        if (!oldValue && newValue)
        {
            CaptureSnapshot();
        }
        else if (oldValue && !newValue && !_isCancelingEdit)
        {
            _orderSnapshot.Clear();
            _visibilitySnapshot.Clear();
            CustomizationCompleted?.Invoke(this, EventArgs.Empty);
            ExecuteIfPossible(CustomizationCompletedCommand, null);
        }

        RefreshItemContainers();
        if (newValue)
        {
            _hoverIndicator?.Hide();
            CollapseExpansion(immediate: true);
        }
        else if (_hoveredContainer is not null)
        {
            UpdateHoverIndicator();
        }
    }

    private void UpdateOrientationPseudoClasses()
    {
        bool horizontal = Orientation == Orientation.Horizontal;
        PseudoClasses.Set(HorizontalPseudoClass, horizontal);
        PseudoClasses.Set(VerticalPseudoClass, !horizontal);
        CoerceExpansionState();
    }

    private void UpdateExpansionDirectionPseudoClass()
    {
        PseudoClasses.Set(
            ExpandLeftPseudoClass,
            ExpansionDirection == CustomizeableToolBarExpansionDirection.Left);
    }

    private bool CanHoverExpand =>
        ExpansionMode == CustomizeableToolBarExpansionMode.OverlayOnHover
        && Orientation == Orientation.Vertical
        && !IsEditing
        && ExpandedItemTemplate is not null;

    private void OnHoverIndicatorEnabledChanged(bool isEnabled)
    {
        if (!isEnabled)
        {
            _hoverIndicator?.Hide();
            return;
        }

        UpdateHoverIndicator();
    }

    private void ClearHoverTarget(CustomizeableToolBarItemContainer container)
    {
        if (!ReferenceEquals(_hoveredContainer, container))
        {
            return;
        }

        _hoveredContainer = null;
        _hoverIndicator?.Hide();
    }

    private void UpdateHoverIndicator()
    {
        CustomizeableToolBarHoverIndicator? indicator = _hoverIndicator;
        CustomizeableToolBarItemContainer? container = _hoveredContainer;
        Visual? coordinateSpace = indicator?.GetVisualParent();
        if (!IsHoverIndicatorEnabled
            || IsEditing
            || indicator is null
            || container is null
            || coordinateSpace is null
            || !container.IsVisible)
        {
            indicator?.Hide();
            return;
        }

        Point? origin = container.TranslatePoint(default, coordinateSpace);
        if (origin is null)
        {
            indicator.Hide();
            return;
        }

        indicator.MoveTo(new Rect(origin.Value, container.Bounds.Size));
    }

    private void OnCompactPointerOverChanged(bool isPointerOver)
    {
        _isPointerOverCompactSurface = isPointerOver;
        if (!isPointerOver)
        {
            CancelPendingExpansion();
            ScheduleCollapse();
            return;
        }

        CancelPendingCollapse();
        if (!CanHoverExpand || IsExpanded)
        {
            return;
        }

        _pendingExpansion?.Dispose();
        _pendingExpansion = DispatcherTimer.RunOnce(
            () =>
            {
                _pendingExpansion = null;
                if (_isPointerOverCompactSurface && CanHoverExpand)
                {
                    IsExpanded = true;
                }
            },
            ExpansionDelay,
            DispatcherPriority.Input);
    }

    private void OnExpansionHostPointerEntered(object? sender, PointerEventArgs e)
    {
        _isPointerOverExpansionHost = true;
        CancelPendingCollapse();
    }

    private void OnExpansionHostPointerExited(object? sender, PointerEventArgs e)
    {
        _isPointerOverExpansionHost = false;
        ScheduleCollapse();
    }

    private void ScheduleCollapse()
    {
        if (!IsExpanded || _isPointerOverCompactSurface || _isPointerOverExpansionHost)
        {
            return;
        }

        CancelPendingCollapse();
        _pendingCollapse = DispatcherTimer.RunOnce(
            () =>
            {
                _pendingCollapse = null;
                if (!_isPointerOverCompactSurface && !_isPointerOverExpansionHost)
                {
                    IsExpanded = false;
                }
            },
            CollapseDelay,
            DispatcherPriority.Input);
    }

    private void OnIsExpandedChanged(bool isExpanded)
    {
        PseudoClasses.Set(ExpandedPseudoClass, isExpanded);
        _pendingPopupClose?.Dispose();
        _pendingPopupClose = null;
        if (isExpanded)
        {
            if (!CanHoverExpand)
            {
                SetCurrentValue(IsExpandedProperty, false);
                return;
            }

            IsExpansionPopupOpen = true;
            return;
        }

        if (!IsExpansionPopupOpen)
        {
            return;
        }

        _pendingPopupClose = DispatcherTimer.RunOnce(
            () =>
            {
                _pendingPopupClose = null;
                if (!IsExpanded)
                {
                    IsExpansionPopupOpen = false;
                }
            },
            ExpansionDuration,
            DispatcherPriority.Render);
    }

    private void CoerceExpansionState()
    {
        if (!CanHoverExpand)
        {
            CollapseExpansion(immediate: true);
        }
    }

    private void CollapseExpansion(bool immediate)
    {
        CancelExpansionTimers();
        SetCurrentValue(IsExpandedProperty, false);
        if (immediate)
        {
            IsExpansionPopupOpen = false;
        }
    }

    private void CancelPendingExpansion()
    {
        _pendingExpansion?.Dispose();
        _pendingExpansion = null;
    }

    private void CancelPendingCollapse()
    {
        _pendingCollapse?.Dispose();
        _pendingCollapse = null;
    }

    private void CancelExpansionTimers()
    {
        CancelPendingExpansion();
        CancelPendingCollapse();
        _pendingPopupClose?.Dispose();
        _pendingPopupClose = null;
    }

    private void DetachExpansionHostHandlers()
    {
        if (_expansionHost is null)
        {
            return;
        }

        _expansionHost.PointerEntered -= OnExpansionHostPointerEntered;
        _expansionHost.PointerExited -= OnExpansionHostPointerExited;
        _expansionHost = null;
    }

    private void CaptureSnapshot()
    {
        _orderSnapshot.Clear();
        _visibilitySnapshot.Clear();

        IList? source = GetMutableItems();
        if (source is null)
        {
            return;
        }

        foreach (object? item in source)
        {
            if (item is null)
            {
                continue;
            }

            _orderSnapshot.Add(item);
            if (item is ICustomizeableToolBarItem toolbarItem)
            {
                _visibilitySnapshot[item] = toolbarItem.IsToolbarVisible;
            }
        }
    }

    private void RestoreSnapshot()
    {
        IList? source = GetMutableItems();
        if (source is not null)
        {
            List<object> currentItems = source.Cast<object>().ToList();
            List<object> restoredItems = [];
            foreach (object snapshotItem in _orderSnapshot)
            {
                if (currentItems.Any(item => ReferenceEquals(item, snapshotItem)))
                {
                    restoredItems.Add(snapshotItem);
                }
            }

            foreach (object currentItem in currentItems)
            {
                if (!restoredItems.Any(item => ReferenceEquals(item, currentItem)))
                {
                    restoredItems.Add(currentItem);
                }
            }

            source.Clear();
            foreach (object item in restoredItems)
            {
                source.Add(item);
            }
        }

        foreach ((object item, bool isVisible) in _visibilitySnapshot)
        {
            if (item is ICustomizeableToolBarItem toolbarItem)
            {
                toolbarItem.IsToolbarVisible = isVisible;
            }
        }

        _orderSnapshot.Clear();
        _visibilitySnapshot.Clear();
        RefreshItemContainers();
    }

    private IList? GetMutableItems()
    {
        IList? source = ItemsSource as IList;
        if (source is not null && !source.IsReadOnly && !source.IsFixedSize)
        {
            return source;
        }

        return null;
    }

    private void UpdateDragTargets()
    {
        if (_draggedContainer is null
            || _draggedIndex < 0)
        {
            return;
        }

        double delta = Orientation == Orientation.Horizontal
            ? _latestPointerPoint.X - _dragStartPoint.X
            : _latestPointerPoint.Y - _dragStartPoint.Y;
        if (!_dragOrigins.TryGetValue(_draggedContainer, out double draggedStart))
        {
            return;
        }
        double draggedExtent = Orientation == Orientation.Horizontal
            ? _draggedContainer.Bounds.Width
            : _draggedContainer.Bounds.Height;
        double draggedDeltaStart = draggedStart + delta;
        double draggedDeltaEnd = draggedDeltaStart + draggedExtent;
        int targetIndex = _draggedIndex;

        for (int i = 0; i < Items.Count; i++)
        {
            if (ContainerFromIndex(i) is not CustomizeableToolBarItemContainer container
                || ReferenceEquals(container, _draggedContainer)
                || !container.IsVisible
                || !_dragOrigins.TryGetValue(container, out double targetStart))
            {
                continue;
            }

            double targetExtent = Orientation == Orientation.Horizontal
                ? container.Bounds.Width
                : container.Bounds.Height;
            double targetMiddle = targetStart + targetExtent / 2;

            if (i > _draggedIndex && draggedDeltaEnd >= targetMiddle)
            {
                targetIndex = i;
            }
            else if (i < _draggedIndex && draggedDeltaStart <= targetMiddle)
            {
                targetIndex = Math.Min(targetIndex, i);
            }
        }

        _targetIndex = targetIndex;
        ApplyNeighborDisplacement();
        UpdateDropIndicator();
    }

    private Dictionary<CustomizeableToolBarItemContainer, Point> CaptureContainerPositions()
    {
        Dictionary<CustomizeableToolBarItemContainer, Point> positions = [];
        for (int i = 0; i < Items.Count; i++)
        {
            if (ContainerFromIndex(i) is CustomizeableToolBarItemContainer container
                && container.TranslatePoint(default, this) is Point point)
            {
                positions[container] = point;
            }
        }

        return positions;
    }

    private void AnimateReorderedContainers(
        IReadOnlyDictionary<CustomizeableToolBarItemContainer, Point> previousPositions)
    {
        foreach ((CustomizeableToolBarItemContainer container, Point previousPosition) in previousPositions)
        {
            if (ReferenceEquals(container.Content, _draggedItem)
                || container.TranslatePoint(default, this) is not Point currentPosition)
            {
                continue;
            }

            double deltaX = previousPosition.X - currentPosition.X;
            double deltaY = previousPosition.Y - currentPosition.Y;
            if (Math.Abs(deltaX) < 0.5 && Math.Abs(deltaY) < 0.5)
            {
                continue;
            }

            TranslateTransform transform = EnsureTranslateTransform(container);
            transform.Transitions = null;
            transform.X = deltaX;
            transform.Y = deltaY;

            Dispatcher.UIThread.Post(
                () =>
                {
                    transform.Transitions =
                    [
                        new DoubleTransition
                        {
                            Property = TranslateTransform.XProperty,
                            Duration = ReorderAnimationDuration
                        },
                        new DoubleTransition
                        {
                            Property = TranslateTransform.YProperty,
                            Duration = ReorderAnimationDuration
                        }
                    ];
                    transform.X = 0;
                    transform.Y = 0;
                },
                DispatcherPriority.Render);
        }
    }

    private void PrepareDragTransforms()
    {
        _dragOrigins.Clear();
        for (int i = 0; i < Items.Count; i++)
        {
            if (ContainerFromIndex(i) is CustomizeableToolBarItemContainer container)
            {
                if (container.TranslatePoint(default, this) is Point origin)
                {
                    _dragOrigins[container] = Orientation == Orientation.Horizontal ? origin.X : origin.Y;
                }

                TranslateTransform transform = EnsureTranslateTransform(container);
                transform.Transitions =
                [
                    new DoubleTransition
                    {
                        Property = TranslateTransform.XProperty,
                        Duration = ReorderAnimationDuration
                    },
                    new DoubleTransition
                    {
                        Property = TranslateTransform.YProperty,
                        Duration = ReorderAnimationDuration
                    }
                ];
            }
        }
    }

    private void UpdateDraggedTransform()
    {
        if (_draggedContainer is null)
        {
            return;
        }

        TranslateTransform transform = EnsureTranslateTransform(_draggedContainer);
        transform.Transitions = null;
        if (Orientation == Orientation.Horizontal)
        {
            transform.X = _latestPointerPoint.X - _dragStartPoint.X;
            transform.Y = 0;
        }
        else
        {
            transform.X = 0;
            transform.Y = _latestPointerPoint.Y - _dragStartPoint.Y;
        }
    }

    private void ApplyNeighborDisplacement()
    {
        if (_draggedContainer is null)
        {
            return;
        }

        double displacement = GetDraggedOccupiedExtent();
        for (int i = 0; i < Items.Count; i++)
        {
            if (ContainerFromIndex(i) is not CustomizeableToolBarItemContainer container
                || ReferenceEquals(container, _draggedContainer))
            {
                continue;
            }

            bool shiftBackward = _targetIndex > _draggedIndex && i > _draggedIndex && i <= _targetIndex;
            bool shiftForward = _targetIndex < _draggedIndex && i >= _targetIndex && i < _draggedIndex;
            TranslateTransform transform = EnsureTranslateTransform(container);
            if (Orientation == Orientation.Horizontal)
            {
                transform.X = shiftBackward ? -displacement : shiftForward ? displacement : 0;
                transform.Y = 0;
            }
            else
            {
                transform.X = 0;
                transform.Y = shiftBackward ? -displacement : shiftForward ? displacement : 0;
            }
        }
    }

    private double GetDraggedOccupiedExtent()
    {
        if (_draggedContainer is null)
        {
            return 0;
        }

        double extent = Orientation == Orientation.Horizontal
            ? _draggedContainer.Bounds.Width
            : _draggedContainer.Bounds.Height;
        if (_draggedContainer.Parent is CustomizeableToolBarPanel panel)
        {
            extent += panel.Spacing;
        }

        return extent;
    }

    private void UpdateDropIndicator()
    {
        ClearDropIndicators();
        if (_targetIndex == _draggedIndex)
        {
            return;
        }

        if (ContainerFromIndex(_targetIndex) is CustomizeableToolBarItemContainer target)
        {
            target.SetDropIndicator(
                before: _targetIndex < _draggedIndex,
                after: _targetIndex > _draggedIndex);
        }
    }

    private void ClearDropIndicators()
    {
        for (int i = 0; i < Items.Count; i++)
        {
            if (ContainerFromIndex(i) is CustomizeableToolBarItemContainer container)
            {
                container.SetDropIndicator(before: false, after: false);
            }
        }
    }

    private void AutoScrollDuringDrag()
    {
        if (_scrollViewer is null)
        {
            return;
        }

        Point? scrollPoint = this.TranslatePoint(_latestPointerPoint, _scrollViewer);
        if (scrollPoint is null)
        {
            return;
        }

        Vector offset = _scrollViewer.Offset;
        if (Orientation == Orientation.Horizontal)
        {
            double maximumOffset = Math.Max(0, _scrollViewer.Extent.Width - _scrollViewer.Viewport.Width);
            if (scrollPoint.Value.X < AutoScrollEdgeDistance)
            {
                offset = offset.WithX(Math.Max(0, offset.X - AutoScrollStep));
            }
            else if (scrollPoint.Value.X > _scrollViewer.Viewport.Width - AutoScrollEdgeDistance)
            {
                offset = offset.WithX(Math.Min(maximumOffset, offset.X + AutoScrollStep));
            }
        }
        else
        {
            double maximumOffset = Math.Max(0, _scrollViewer.Extent.Height - _scrollViewer.Viewport.Height);
            if (scrollPoint.Value.Y < AutoScrollEdgeDistance)
            {
                offset = offset.WithY(Math.Max(0, offset.Y - AutoScrollStep));
            }
            else if (scrollPoint.Value.Y > _scrollViewer.Viewport.Height - AutoScrollEdgeDistance)
            {
                offset = offset.WithY(Math.Min(maximumOffset, offset.Y + AutoScrollStep));
            }
        }

        _scrollViewer.Offset = offset;
    }

    private static TranslateTransform EnsureTranslateTransform(Control container)
    {
        if (container.RenderTransform is TranslateTransform transform)
        {
            return transform;
        }

        transform = new TranslateTransform();
        container.RenderTransform = transform;
        return transform;
    }

    private void ResetDragVisuals()
    {
        ClearDropIndicators();
        for (int i = 0; i < Items.Count; i++)
        {
            if (ContainerFromIndex(i) is not CustomizeableToolBarItemContainer container)
            {
                continue;
            }

            if (container.RenderTransform is TranslateTransform transform)
            {
                transform.Transitions = null;
                transform.X = 0;
                transform.Y = 0;
            }
        }

        _dragOrigins.Clear();
    }

    private void RefreshItemContainers()
    {
        for (int i = 0; i < Items.Count; i++)
        {
            if (ContainerFromIndex(i) is CustomizeableToolBarItemContainer container)
            {
                container.RefreshState();
            }
        }
    }

    private static void ExecuteIfPossible(ICommand? command, object? parameter)
    {
        if (command?.CanExecute(parameter) == true)
        {
            command.Execute(parameter);
        }
    }
}
