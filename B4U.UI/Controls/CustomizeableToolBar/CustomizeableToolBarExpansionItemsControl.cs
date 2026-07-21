using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System;

namespace B4U.UI.Controls;

/// <summary>
/// Presents the visible toolbar entries in the shared expanded detail surface.
/// </summary>
[TemplatePart(HoverIndicatorPartName, typeof(CustomizeableToolBarHoverIndicator))]
public sealed class CustomizeableToolBarExpansionItemsControl : ItemsControl
{
    /// <summary>
    /// Gets the optional template part name for the expansion item-hover indicator.
    /// </summary>
    public const string HoverIndicatorPartName = "PART_HoverIndicator";

    private CustomizeableToolBarHoverIndicator? _hoverIndicator;
    private CustomizeableToolBarExpansionItemContainer? _hoveredContainer;
    private IDisposable? _pendingHoverReconciliation;
    private bool _showNextHoverImmediately = true;

    internal CustomizeableToolBarHoverIndicator? HoverIndicator => _hoverIndicator;

    /// <summary>
    /// Defines the <see cref="IsHoverIndicatorEnabled"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsHoverIndicatorEnabledProperty =
        CustomizeableToolBar.IsHoverIndicatorEnabledProperty
            .AddOwner<CustomizeableToolBarExpansionItemsControl>();

    /// <summary>
    /// Defines the <see cref="HoverIndicatorDuration"/> property.
    /// </summary>
    public static readonly StyledProperty<TimeSpan> HoverIndicatorDurationProperty =
        CustomizeableToolBar.HoverIndicatorDurationProperty
            .AddOwner<CustomizeableToolBarExpansionItemsControl>();

    static CustomizeableToolBarExpansionItemsControl()
    {
        IsHoverIndicatorEnabledProperty.Changed.AddClassHandler<CustomizeableToolBarExpansionItemsControl, bool>(
            static (itemsControl, args) => itemsControl.OnHoverIndicatorEnabledChanged(args.NewValue.Value));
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
    /// Gets or sets whether the shared expansion-item hover indicator is enabled.
    /// </summary>
    public bool IsHoverIndicatorEnabled
    {
        get => GetValue(IsHoverIndicatorEnabledProperty);
        set => SetValue(IsHoverIndicatorEnabledProperty, value);
    }

    /// <inheritdoc/>
    protected override bool NeedsContainerOverride(object? item, int index, out object? recycleKey)
    {
        return NeedsContainer<CustomizeableToolBarExpansionItemContainer>(item, out recycleKey);
    }

    /// <inheritdoc/>
    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey)
    {
        return new CustomizeableToolBarExpansionItemContainer();
    }

    /// <inheritdoc/>
    protected override void PrepareContainerForItemOverride(Control element, object? item, int index)
    {
        base.PrepareContainerForItemOverride(element, item, index);
        if (element is CustomizeableToolBarExpansionItemContainer container)
        {
            container.Owner = this;
            ScheduleHoverReconciliation();
        }

        element.IsVisible = item is not ICustomizeableToolBarItem toolbarItem || toolbarItem.IsToolbarVisible;
    }

    /// <inheritdoc/>
    protected override void ClearContainerForItemOverride(Control element)
    {
        if (element is CustomizeableToolBarExpansionItemContainer container)
        {
            ClearHoverTarget(container);
            container.Owner = null;
        }

        base.ClearContainerForItemOverride(element);
    }

    /// <inheritdoc/>
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        _hoverIndicator?.Hide();
        base.OnApplyTemplate(e);
        _hoverIndicator = e.NameScope.Find<CustomizeableToolBarHoverIndicator>(HoverIndicatorPartName);
        ScheduleHoverReconciliation();
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _showNextHoverImmediately = true;
        LayoutUpdated += OnLayoutUpdated;
        ScheduleHoverReconciliation();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LayoutUpdated -= OnLayoutUpdated;
        CancelHoverReconciliation();
        _hoverIndicator?.Hide();
        _hoveredContainer = null;
        _showNextHoverImmediately = true;
        base.OnDetachedFromVisualTree(e);
    }

    internal void SetItemPointerOver(CustomizeableToolBarExpansionItemContainer container, bool isPointerOver)
    {
        if (isPointerOver)
        {
            _hoveredContainer = container;
            UpdateHoverIndicator();
            ScheduleHoverReconciliation();
        }
        else
        {
            ScheduleHoverReconciliation();
        }
    }

    private void OnHoverIndicatorEnabledChanged(bool isEnabled)
    {
        if (!isEnabled)
        {
            _hoverIndicator?.Hide();
            return;
        }

        UpdateHoverIndicator();
    }

    private void ClearHoverTarget(CustomizeableToolBarExpansionItemContainer container)
    {
        if (!ReferenceEquals(_hoveredContainer, container))
        {
            return;
        }

        _hoveredContainer = null;
        _hoverIndicator?.Hide();
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (_hoveredContainer is not null)
        {
            UpdateHoverIndicator();
        }
    }

    private void ScheduleHoverReconciliation()
    {
        CancelHoverReconciliation();
        _pendingHoverReconciliation = DispatcherTimer.RunOnce(
            ReconcileHoveredContainer,
            TimeSpan.Zero,
            DispatcherPriority.Render);
    }

    private void CancelHoverReconciliation()
    {
        _pendingHoverReconciliation?.Dispose();
        _pendingHoverReconciliation = null;
    }

    private void ReconcileHoveredContainer()
    {
        _pendingHoverReconciliation = null;
        CustomizeableToolBarExpansionItemContainer? pointerTarget = null;
        for (int i = 0; i < Items.Count; i++)
        {
            if (ContainerFromIndex(i) is CustomizeableToolBarExpansionItemContainer container
                && container.IsVisible
                && container.IsPointerOver)
            {
                pointerTarget = container;
                break;
            }
        }

        if (pointerTarget is null)
        {
            _hoveredContainer = null;
            _hoverIndicator?.Hide();
            return;
        }

        _hoveredContainer = pointerTarget;
        UpdateHoverIndicator();
    }

    private void UpdateHoverIndicator()
    {
        CustomizeableToolBarHoverIndicator? indicator = _hoverIndicator;
        CustomizeableToolBarExpansionItemContainer? container = _hoveredContainer;
        Visual? coordinateSpace = indicator?.GetVisualParent();
        if (!IsHoverIndicatorEnabled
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

        Rect bounds = new(origin.Value, container.Bounds.Size);
        if (_showNextHoverImmediately)
        {
            indicator.ShowImmediately(bounds);
            _showNextHoverImmediately = false;
        }
        else
        {
            indicator.MoveTo(bounds);
        }
    }
}
