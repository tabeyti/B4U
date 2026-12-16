using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using B4U.Core.Extensions;
using B4U.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.Behaviors;

/// <summary>
/// Generic smooth vertical wheel scrolling behavior for any <see cref="Control"/>
/// that contains or is a <see cref="ScrollViewer"/>.
///
/// Derive concrete behaviors as <c>SmoothScrollBehaviorBase&lt;ListBox&gt;</c>,
/// <c>SmoothScrollBehaviorBase&lt;TreeDataGrid&gt;</c>, or
/// <c>SmoothScrollBehaviorBase&lt;ScrollViewer&gt;</c> to reuse logic.
/// </summary>
public abstract class SmoothScrollBehaviorBase<TControl> : Behavior<TControl>
    where TControl : Control
{
    // Config
#pragma warning disable AVP1002
    public static readonly DirectProperty<SmoothScrollBehaviorBase<TControl>, double> ScrollStepSizeProperty =
        AvaloniaProperty.RegisterDirect<SmoothScrollBehaviorBase<TControl>, double>(
            nameof(ScrollStepSize), o => o.ScrollStepSize, (o, v) => o.ScrollStepSize = v);

    private double _scrollStepSize = 100;
    public double ScrollStepSize
    {
        get => _scrollStepSize;
        set => SetAndRaise(ScrollStepSizeProperty, ref _scrollStepSize, value);
    }

    public enum ChangeSize
    {
        Line,
        Page
    }

    public static readonly StyledProperty<ChangeSize> ScrollChangeSizeProperty =
        AvaloniaProperty.Register<SmoothScrollBehaviorBase<TControl>, ChangeSize>(nameof(ScrollChangeSize), ChangeSize.Line);
#pragma warning restore AVP1002

    public ChangeSize ScrollChangeSize
    {
        get => GetValue(ScrollChangeSizeProperty);
        set => SetValue(ScrollChangeSizeProperty, value);
    }

    private const double AnimationDuration = 170; // ms

    // State
    private bool _isAnimating;
    private double _targetOffset;
    private double _startOffset;
    private DateTime _animationStartTime;

    protected ScrollViewer? ScrollViewer;
    protected ScrollContentPresenter? Presenter;

    protected override void OnAttached()
    {
        base.OnAttached();
        if (AssociatedObject is null)
            return;

        AssociatedObject.AddHandler(InputElement.PointerWheelChangedEvent, OnPointerWheelChanged, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);
        AssociatedObject.Loaded += OnAssociatedLoaded;
    }

    protected override void OnDetaching()
    {
        if (AssociatedObject is not null)
        {
            AssociatedObject.RemoveHandler(InputElement.PointerWheelChangedEvent, OnPointerWheelChanged);
            AssociatedObject.Loaded -= OnAssociatedLoaded;
        }

        base.OnDetaching();
    }

    private void OnAssociatedLoaded(object? sender, RoutedEventArgs e)
    {
        TryCaptureScrollParts();
        if (AssociatedObject is not null)
            AssociatedObject.Loaded -= OnAssociatedLoaded;
    }

    protected virtual void TryCaptureScrollParts()
    {
        if (AssociatedObject is null)
            return;

        if (AssociatedObject is ScrollViewer sv)
        {
            ScrollViewer = sv;
        }
        else
        {
            // Prefer named part where available (e.g., TreeDataGrid)
            ScrollViewer = AssociatedObject.FindRecursive<ScrollViewer>("PART_ScrollViewer");
        }

        Presenter = ScrollViewer?.Presenter as ScrollContentPresenter;
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (Presenter == null || ScrollViewer == null)
        {
            TryCaptureScrollParts();
        }

        if (Presenter == null || ScrollViewer == null)
        {
            e.Handled = !Presenter?.IsScrollChainingEnabled ?? false;
            return;
        }

        // Allow nested scrollers to consume if applicable
        var src = e.Source;
        while (src != null && src != Presenter)
        {
            if (src is ScrollContentPresenter scp2)
            {
                if (scp2 == Presenter)
                    break;

                if (e.Delta.Y > 0 && scp2.Offset.Y == 0 ||
                    e.Delta.Y < 0 && scp2.Offset.Y == scp2.Extent.Height - scp2.Viewport.Height)
                {
                    src = scp2.GetVisualParent();
                }
                else
                {
                    return;
                }
            }
            else if (src is Visual visual)
            {
                src = visual.GetVisualParent();
            }
        }

        if (src != Presenter)
        {
            e.Handled = !(src as ScrollContentPresenter)?.IsScrollChainingEnabled ?? false;
        }

        var delta = e.Delta;
        var x = Presenter.Offset.X;
        var y = Presenter.Offset.Y;
        var maxOffsetY = Presenter.Extent.Height - Presenter.Viewport.Height;

        var logical = Presenter.Child as ILogicalScrollable;
        var isLogical = logical?.IsLogicalScrollEnabled == true;
        if (Presenter.Extent.Height > Presenter.Viewport.Height)
        {
            double height = isLogical ? logical!.ScrollSize.Height : ScrollStepSize;
            y += -delta.Y * height;
            y = Math.Max(y, 0);
            y = Math.Min(y, maxOffsetY);
        }

        Vector newOffset = SnapOffset(new Vector(x, y), delta, true);
        var step = Math.Abs(newOffset.Y - Presenter.Offset.Y);

        if (delta.Y > 0) // up
        {
            AnimateScroll(ScrollChangeSize == ChangeSize.Line ? -step : -ScrollViewer.Bounds.Height);
        }
        else // down
        {
            AnimateScroll(ScrollChangeSize == ChangeSize.Line ? step : ScrollViewer.Bounds.Height);
        }

        bool offsetChanged = newOffset != Presenter.Offset;
        e.Handled = !Presenter.IsScrollChainingEnabled || offsetChanged;
    }

    private void AnimateScroll(double delta)
    {
        if (ScrollViewer is null)
            return;

        var currentTime = DateTime.Now;
        var maxOffset = ScrollViewer.Extent.Height - ScrollViewer.Viewport.Height;
        if (maxOffset < 0)
            maxOffset = 0;

        if (_isAnimating)
        {
            var elapsedTime = (currentTime - _animationStartTime).TotalMilliseconds;
            double progress = Math.Min(elapsedTime / AnimationDuration, 1.0);

            var easing = new SineEaseOut();
            double easedProgress = easing.Ease(progress);

            _startOffset += easedProgress * (_targetOffset - _startOffset);

            _targetOffset += delta;
            _targetOffset = Math.Clamp(_targetOffset, 0, maxOffset);

            _animationStartTime = currentTime;
        }
        else
        {
            _isAnimating = true;
            _startOffset = ScrollViewer.Offset.Y;
            _targetOffset = _startOffset + delta;

            _targetOffset = Math.Clamp(_targetOffset, 0, maxOffset);

            _animationStartTime = currentTime;
            _ = Animate();
        }
    }

    private async Task Animate()
    {
        if (ScrollViewer is null)
            return;

        while (_isAnimating)
        {
            var elapsedTime = (DateTime.Now - _animationStartTime).TotalMilliseconds;

            if (elapsedTime >= AnimationDuration)
            {
                ScrollViewer.Offset = new Vector(ScrollViewer.Offset.X, _targetOffset);
                _isAnimating = false;
                break;
            }

            double progress = elapsedTime / AnimationDuration;
            var easing = new SineEaseOut();
            double easedProgress = easing.Ease(progress);

            double currentOffset = _startOffset + (easedProgress * (_targetOffset - _startOffset));

            ScrollViewer.Offset = new Vector(ScrollViewer.Offset.X, currentOffset);

            await Task.Delay(10);
        }
    }

    // Snap points helpers
    private static (double previous, double next) FindNearestSnapPoint(IReadOnlyList<double> snapPoints, double value)
    {
        var point = snapPoints.BinarySearch(value, Comparer<double>.Default);

        double previousSnapPoint, nextSnapPoint;

        if (point < 0)
        {
            point = ~point;

            previousSnapPoint = snapPoints[Math.Max(0, point - 1)];
            nextSnapPoint = point >= snapPoints.Count ? snapPoints.Last() : snapPoints[Math.Max(0, point)];
        }
        else
        {
            previousSnapPoint = nextSnapPoint = snapPoints[Math.Max(0, point)];
        }

        return (previousSnapPoint, nextSnapPoint);
    }

    private IScrollSnapPointsInfo? GetScrollSnapPointsInfo(object? content)
    {
        var scrollable = content;

        if (Presenter?.Content is ItemsControl itemsControl)
            scrollable = itemsControl.Presenter?.Panel;

        if (Presenter?.Content is ItemsPresenter itemsPresenter)
            scrollable = itemsPresenter.Panel;

        return scrollable as IScrollSnapPointsInfo;
    }

    private Vector SnapOffset(Vector offset, Vector direction = default, bool snapToNext = false)
    {
        if (Presenter is null)
            return offset;

        var scrollable = GetScrollSnapPointsInfo(Presenter.Content);

        if (scrollable is null || Presenter.VerticalSnapPointsType == SnapPointsType.None)
            return offset;

        var diff = GetAlignmentDiff();

        bool areVerticalSnapPointsRegular = false;
        IReadOnlyList<double>? verticalSnapPoints = new List<double>();
        double verticalSnapPoint = 0;
        double verticalSnapPointOffset = 0;

        if (scrollable is IScrollSnapPointsInfo scrollSnapPointsInfo)
        {
            _ = scrollSnapPointsInfo.AreHorizontalSnapPointsRegular; // parity with existing behavior

            if (!scrollSnapPointsInfo.AreVerticalSnapPointsRegular)
            {
                verticalSnapPoints = scrollSnapPointsInfo.GetIrregularSnapPoints(Orientation.Vertical, Presenter.VerticalSnapPointsAlignment);
            }
            else
            {
                verticalSnapPoints = new List<double>();
                verticalSnapPoint = scrollSnapPointsInfo.GetRegularSnapPoints(Orientation.Vertical, Presenter.VerticalSnapPointsAlignment, out verticalSnapPointOffset);
                areVerticalSnapPointsRegular = true;
            }
        }

        if (Presenter.VerticalSnapPointsType != SnapPointsType.None && (areVerticalSnapPointsRegular || verticalSnapPoints?.Count > 0) && (!snapToNext || snapToNext && direction.Y != 0))
        {
            var estimatedOffset = new Vector(offset.X, offset.Y + diff.Y);
            double previousSnapPoint = 0, nextSnapPoint = 0, midPoint = 0;

            if (areVerticalSnapPointsRegular)
            {
                previousSnapPoint = (int)(estimatedOffset.Y / verticalSnapPoint) * verticalSnapPoint + verticalSnapPointOffset;
                nextSnapPoint = previousSnapPoint + verticalSnapPoint;
                midPoint = (previousSnapPoint + nextSnapPoint) / 2;
            }
            else if (verticalSnapPoints?.Count > 0)
            {
                (previousSnapPoint, nextSnapPoint) = FindNearestSnapPoint(verticalSnapPoints, estimatedOffset.Y);
                midPoint = (previousSnapPoint + nextSnapPoint) / 2;
            }

            var nearestSnapPoint = snapToNext
                ? (direction.Y > 0 ? previousSnapPoint : nextSnapPoint)
                : estimatedOffset.Y < midPoint ? previousSnapPoint : nextSnapPoint;

            offset = new Vector(offset.X, nearestSnapPoint - diff.Y);
        }

        Vector GetAlignmentDiff()
        {
            var vector = default(Vector);

            switch (Presenter.VerticalSnapPointsAlignment)
            {
                case SnapPointsAlignment.Center:
                    vector += new Vector(0, Presenter.Viewport.Height / 2);
                    break;
                case SnapPointsAlignment.Far:
                    vector += new Vector(0, Presenter.Viewport.Height);
                    break;
            }

            switch (Presenter.HorizontalSnapPointsAlignment)
            {
                case SnapPointsAlignment.Center:
                    vector += new Vector(Presenter.Viewport.Width / 2, 0);
                    break;
                case SnapPointsAlignment.Far:
                    vector += new Vector(Presenter.Viewport.Width, 0);
                    break;
            }

            return vector;
        }

        return offset;
    }
}

