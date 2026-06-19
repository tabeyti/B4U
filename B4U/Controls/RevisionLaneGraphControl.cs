using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using B4U.Common;
using B4U.Models.LaneGraph;
using B4U.ViewModels.Tools;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace B4U.Controls;

/// <summary>
/// Renders revision history lanes as a scrollable CL/time-slot graph with revision spans.
/// </summary>
public sealed class RevisionLaneGraphControl : Control
{
    public static readonly StyledProperty<LaneGraphModel?> ModelProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, LaneGraphModel?>(nameof(Model));

    public static readonly StyledProperty<IColumnAxis?> ColumnAxisProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, IColumnAxis?>(nameof(ColumnAxis));

    public static readonly StyledProperty<LaneNode?> SelectedNodeProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, LaneNode?>(
            nameof(SelectedNode),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> HeaderHeightProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, double>(nameof(HeaderHeight), 32d);

    public static readonly StyledProperty<double> LaneHeightProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, double>(nameof(LaneHeight), 34d);

    public static readonly StyledProperty<double> NodeHeightProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, double>(nameof(NodeHeight), 24d);

    public static readonly StyledProperty<double> LaneGutterWidthProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, double>(nameof(LaneGutterWidth), 240d);

    public static readonly StyledProperty<IBrush> BackgroundBrushProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, IBrush>(
            nameof(BackgroundBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.SurfaceSubtle, Brushes.White));

    public static readonly StyledProperty<IBrush> LaneGutterBackgroundProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, IBrush>(
            nameof(LaneGutterBackground),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.SurfaceBase, Brushes.White));

    public static readonly StyledProperty<IBrush> LaneAlternateBrushProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, IBrush>(
            nameof(LaneAlternateBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.FillSubtle, Brushes.LightGray));

    public static readonly StyledProperty<IBrush> GridLineBrushProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, IBrush>(
            nameof(GridLineBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.BorderSubtle, Brushes.LightGray));

    public static readonly StyledProperty<IBrush> TextBrushProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, IBrush>(
            nameof(TextBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextPrimary, Brushes.Black));

    public static readonly StyledProperty<IBrush> MutedTextBrushProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, IBrush>(
            nameof(MutedTextBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextSecondary, Brushes.Gray));

    public static readonly StyledProperty<IBrush> NodeTextBrushProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, IBrush>(
            nameof(NodeTextBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextInverse, Brushes.White));

    public static readonly StyledProperty<IBrush> EdgeBrushProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, IBrush>(
            nameof(EdgeBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.BorderEmphasis, Brushes.Gray));

    public static readonly StyledProperty<IBrush> SelectedNodeBorderBrushProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, IBrush>(
            nameof(SelectedNodeBorderBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.AccentPrimary, Brushes.DodgerBlue));

    public static readonly StyledProperty<double> SelectedNodeBorderThicknessProperty =
        AvaloniaProperty.Register<RevisionLaneGraphControl, double>(nameof(SelectedNodeBorderThickness), 3d);

    private readonly Dictionary<object, int> _laneIndexByKey = new();
    private readonly Dictionary<LaneNode, Rect> _nodeScreenRects = new();
    private readonly List<Lane> _visibleLanes = [];
    private readonly HashSet<Lane> _subscribedLanes = [];
    private readonly HashSet<LaneNode> _subscribedNodes = [];
    private readonly HashSet<LaneEdge> _subscribedEdges = [];
    private readonly DispatcherTimer _scrollAnimationTimer;
    private readonly Stopwatch _scrollAnimationWatch = new();
    private LaneGraphModel? _subscribedModel;
    private Point _lastPointerPosition;
    private Rect _minimapRect;
    private bool _isPanning;
    private bool _isDraggingMinimap;
    private double _scrollX;
    private double _scrollY;
    private double _scrollAnimationStartX;
    private double _scrollAnimationStartY;
    private double _scrollAnimationTargetX;
    private double _scrollAnimationTargetY;
    private double _zoom = 1d;
    private const double MinimapWidth = 220d;
    private const double MinimapHeight = 132d;
    private const double MinimapMargin = 14d;
    private const double ScrollAnimationMilliseconds = 800d;

    /// <summary>
    /// Raised when a rendered revision span is clicked.
    /// </summary>
    public event EventHandler<RevisionLaneGraphNodePointerReleasedEventArgs>? NodePointerReleased;

    /// <summary>
    /// Raised when a rendered revision span requests a context menu.
    /// </summary>
    public event EventHandler<RevisionLaneGraphNodeContextRequestedEventArgs>? NodeContextRequested;

    public LaneGraphModel? Model
    {
        get => GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    public IColumnAxis? ColumnAxis
    {
        get => GetValue(ColumnAxisProperty);
        set => SetValue(ColumnAxisProperty, value);
    }

    public LaneNode? SelectedNode
    {
        get => GetValue(SelectedNodeProperty);
        set => SetValue(SelectedNodeProperty, value);
    }

    public double HeaderHeight
    {
        get => GetValue(HeaderHeightProperty);
        set => SetValue(HeaderHeightProperty, value);
    }

    public double LaneHeight
    {
        get => GetValue(LaneHeightProperty);
        set => SetValue(LaneHeightProperty, value);
    }

    public double NodeHeight
    {
        get => GetValue(NodeHeightProperty);
        set => SetValue(NodeHeightProperty, value);
    }

    public double LaneGutterWidth
    {
        get => GetValue(LaneGutterWidthProperty);
        set => SetValue(LaneGutterWidthProperty, value);
    }

    public IBrush BackgroundBrush
    {
        get => GetValue(BackgroundBrushProperty);
        set => SetValue(BackgroundBrushProperty, value);
    }

    public IBrush LaneGutterBackground
    {
        get => GetValue(LaneGutterBackgroundProperty);
        set => SetValue(LaneGutterBackgroundProperty, value);
    }

    public IBrush LaneAlternateBrush
    {
        get => GetValue(LaneAlternateBrushProperty);
        set => SetValue(LaneAlternateBrushProperty, value);
    }

    public IBrush GridLineBrush
    {
        get => GetValue(GridLineBrushProperty);
        set => SetValue(GridLineBrushProperty, value);
    }

    public IBrush TextBrush
    {
        get => GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public IBrush MutedTextBrush
    {
        get => GetValue(MutedTextBrushProperty);
        set => SetValue(MutedTextBrushProperty, value);
    }

    public IBrush NodeTextBrush
    {
        get => GetValue(NodeTextBrushProperty);
        set => SetValue(NodeTextBrushProperty, value);
    }

    public IBrush EdgeBrush
    {
        get => GetValue(EdgeBrushProperty);
        set => SetValue(EdgeBrushProperty, value);
    }

    public IBrush SelectedNodeBorderBrush
    {
        get => GetValue(SelectedNodeBorderBrushProperty);
        set => SetValue(SelectedNodeBorderBrushProperty, value);
    }

    public double SelectedNodeBorderThickness
    {
        get => GetValue(SelectedNodeBorderThicknessProperty);
        set => SetValue(SelectedNodeBorderThicknessProperty, value);
    }

    static RevisionLaneGraphControl()
    {
        AffectsRender<RevisionLaneGraphControl>(
            ModelProperty,
            ColumnAxisProperty,
            SelectedNodeProperty,
            HeaderHeightProperty,
            LaneHeightProperty,
            NodeHeightProperty,
            LaneGutterWidthProperty,
            BackgroundBrushProperty,
            LaneGutterBackgroundProperty,
            LaneAlternateBrushProperty,
            GridLineBrushProperty,
            TextBrushProperty,
            MutedTextBrushProperty,
            NodeTextBrushProperty,
            EdgeBrushProperty,
            SelectedNodeBorderBrushProperty,
            SelectedNodeBorderThicknessProperty);

        ModelProperty.Changed.AddClassHandler<RevisionLaneGraphControl>((control, e) => control.OnModelChanged(e));
        ColumnAxisProperty.Changed.AddClassHandler<RevisionLaneGraphControl>((control, _) => control.InvalidateVisual());
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RevisionLaneGraphControl"/> class.
    /// </summary>
    public RevisionLaneGraphControl()
    {
        _scrollAnimationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(16d)
        };
        _scrollAnimationTimer.Tick += OnScrollAnimationTick;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _scrollAnimationTimer.Stop();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ClampScroll();
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        PointerPoint point = e.GetCurrentPoint(this);
        _lastPointerPosition = point.Position;

        if (_minimapRect.Contains(point.Position))
        {
            CancelScrollAnimation();
            _isDraggingMinimap = true;
            e.Pointer.Capture(this);
            ScrollToMinimapPoint(point.Position);
            e.Handled = true;
            return;
        }

        if (point.Properties.IsLeftButtonPressed)
        {
            LaneNode? node = HitTestNode(point.Position);
            if (node is not null)
            {
                SelectedNode = node;
                e.Handled = true;
                return;
            }
        }

        if (point.Properties.IsMiddleButtonPressed || point.Properties.IsLeftButtonPressed)
        {
            _isPanning = true;
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_isPanning)
        {
            if (_isDraggingMinimap)
            {
                ScrollToMinimapPoint(e.GetPosition(this));
                e.Handled = true;
            }

            return;
        }

        CancelScrollAnimation();
        Point position = e.GetPosition(this);
        Vector delta = position - _lastPointerPosition;
        _lastPointerPosition = position;
        _scrollX -= delta.X;
        _scrollY -= delta.Y;
        ClampScroll();
        _nodeScreenRects.Clear();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        PointerPoint point = e.GetCurrentPoint(this);
        if (point.Properties.PointerUpdateKind == PointerUpdateKind.RightButtonReleased)
        {
            LaneNode? node = HitTestNode(point.Position);
            if (node is not null)
            {
                SelectedNode = node;
                var args = new RevisionLaneGraphNodeContextRequestedEventArgs(node);
                NodeContextRequested?.Invoke(this, args);
                if (args.ContextMenu is not null)
                {
                    args.ContextMenu.Open(this);
                }

                e.Handled = true;
                return;
            }
        }

        if (_isDraggingMinimap)
        {
            _isDraggingMinimap = false;
            e.Pointer.Capture(null);
            e.Handled = true;
            return;
        }

        if (!_isPanning && point.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonReleased)
        {
            LaneNode? node = HitTestNode(point.Position);
            if (node is not null)
            {
                SelectedNode = node;
                NodePointerReleased?.Invoke(this, new RevisionLaneGraphNodePointerReleasedEventArgs(node));
                e.Handled = true;
                return;
            }
        }

        if (_isPanning)
        {
            _isPanning = false;
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if ((e.KeyModifiers & KeyModifiers.Control) == KeyModifiers.Control)
        {
            CancelScrollAnimation();
            ZoomAt(e.GetPosition(this), e.Delta.Y > 0 ? 1.12d : 0.88d);
        }
        else if ((e.KeyModifiers & KeyModifiers.Shift) == KeyModifiers.Shift)
        {
            CancelScrollAnimation();
            _scrollX -= e.Delta.Y * 54d;
            ClampScroll();
            _nodeScreenRects.Clear();
            InvalidateVisual();
        }
        else
        {
            CancelScrollAnimation();
            _scrollY -= e.Delta.Y * 42d;
            ClampScroll();
            _nodeScreenRects.Clear();
            InvalidateVisual();
        }

        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        Rect bounds = new(Bounds.Size);
        context.DrawRectangle(BackgroundBrush, null, bounds);
        RebuildLaneIndexes();
        ClampScroll();
        if (Model is null || ResolveAxis() is not { } axis || _visibleLanes.Count == 0 || axis.ColumnCount == 0)
        {
            DrawEmptyState(context, bounds);
            return;
        }

        _nodeScreenRects.Clear();
        DrawHeader(context, axis);
        DrawLaneBackgrounds(context, axis);
        DrawLaneGutter(context);
        DrawEdges(context, axis);
        DrawRevisionSpans(context, axis);
        DrawSeparators(context);
        DrawMinimap(context, axis);
    }

    /// <summary>
    /// Zooms in around the center of the body viewport.
    /// </summary>
    public void ZoomIn()
    {
        ZoomAt(new Point(LaneGutterWidth + Math.Max(1d, Bounds.Width - LaneGutterWidth) / 2d, HeaderHeight + Math.Max(1d, Bounds.Height - HeaderHeight) / 2d), 1.18d);
    }

    /// <summary>
    /// Zooms out around the center of the body viewport.
    /// </summary>
    public void ZoomOut()
    {
        ZoomAt(new Point(LaneGutterWidth + Math.Max(1d, Bounds.Width - LaneGutterWidth) / 2d, HeaderHeight + Math.Max(1d, Bounds.Height - HeaderHeight) / 2d), 0.84d);
    }

    /// <summary>
    /// Scrolls the viewport so the supplied node is centered when possible.
    /// </summary>
    public void BringNodeIntoView(LaneNode? node)
    {
        RebuildLaneIndexes();
        if (node is null || ResolveAxis() is not { } axis || !_laneIndexByKey.TryGetValue(node.LaneKey, out int laneIndex))
        {
            return;
        }

        double bodyWidth = Math.Max(1d, Bounds.Width - LaneGutterWidth);
        double bodyHeight = Math.Max(1d, Bounds.Height - HeaderHeight);
        double targetX = axis.GetCenter(Math.Clamp(node.FirstColumn, 0, axis.ColumnCount - 1)) * _zoom - bodyWidth / 2d;
        double targetY = laneIndex * LaneHeight + LaneHeight / 2d - bodyHeight / 2d;
        AnimateScrollTo(targetX, targetY);
    }

    private void OnModelChanged(AvaloniaPropertyChangedEventArgs e)
    {
        UnsubscribeModel();
        _subscribedModel = e.NewValue as LaneGraphModel;
        if (_subscribedModel is not null)
        {
            _subscribedModel.Lanes.CollectionChanged += OnModelCollectionChanged;
            _subscribedModel.Nodes.CollectionChanged += OnModelCollectionChanged;
            _subscribedModel.Edges.CollectionChanged += OnModelCollectionChanged;
            _subscribedModel.PropertyChanged += OnModelPropertyChanged;
            SubscribeLanes(_subscribedModel.Lanes);
            SubscribeNodes(_subscribedModel.Nodes);
            SubscribeEdges(_subscribedModel.Edges);
            if (ColumnAxis is null && _subscribedModel.ColumnAxis is not null)
            {
                ColumnAxis = _subscribedModel.ColumnAxis;
            }
        }

        _scrollX = 0d;
        _scrollY = 0d;
        InvalidateVisual();
    }

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LaneGraphModel.ColumnAxis) && ColumnAxis is null && _subscribedModel?.ColumnAxis is not null)
        {
            ColumnAxis = _subscribedModel.ColumnAxis;
        }

        InvalidateVisual();
    }

    private void OnModelCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (ReferenceEquals(sender, _subscribedModel?.Lanes))
        {
            SyncCollectionSubscriptions<Lane>(e, SubscribeLane, UnsubscribeLane);
        }
        else if (ReferenceEquals(sender, _subscribedModel?.Nodes))
        {
            SyncCollectionSubscriptions<LaneNode>(e, SubscribeNode, UnsubscribeNode);
        }
        else if (ReferenceEquals(sender, _subscribedModel?.Edges))
        {
            SyncCollectionSubscriptions<LaneEdge>(e, SubscribeEdge, UnsubscribeEdge);
        }

        InvalidateVisual();
    }

    private static void SyncCollectionSubscriptions<T>(
        NotifyCollectionChangedEventArgs e,
        Action<T> subscribe,
        Action<T> unsubscribe)
    {
        if (e.OldItems is not null)
        {
            foreach (T item in e.OldItems)
            {
                unsubscribe(item);
            }
        }

        if (e.NewItems is not null)
        {
            foreach (T item in e.NewItems)
            {
                subscribe(item);
            }
        }
    }

    private void SubscribeLanes(IEnumerable<Lane> lanes)
    {
        foreach (Lane lane in lanes)
        {
            SubscribeLane(lane);
        }
    }

    private void SubscribeLane(Lane lane)
    {
        if (_subscribedLanes.Add(lane))
        {
            lane.PropertyChanged += OnGraphItemPropertyChanged;
        }
    }

    private void UnsubscribeLane(Lane lane)
    {
        if (_subscribedLanes.Remove(lane))
        {
            lane.PropertyChanged -= OnGraphItemPropertyChanged;
        }
    }

    private void SubscribeNodes(IEnumerable<LaneNode> nodes)
    {
        foreach (LaneNode node in nodes)
        {
            SubscribeNode(node);
        }
    }

    private void SubscribeNode(LaneNode node)
    {
        if (_subscribedNodes.Add(node))
        {
            node.PropertyChanged += OnGraphItemPropertyChanged;
        }
    }

    private void UnsubscribeNode(LaneNode node)
    {
        if (_subscribedNodes.Remove(node))
        {
            node.PropertyChanged -= OnGraphItemPropertyChanged;
        }
    }

    private void SubscribeEdges(IEnumerable<LaneEdge> edges)
    {
        foreach (LaneEdge edge in edges)
        {
            SubscribeEdge(edge);
        }
    }

    private void SubscribeEdge(LaneEdge edge)
    {
        if (_subscribedEdges.Add(edge))
        {
            edge.PropertyChanged += OnGraphItemPropertyChanged;
        }
    }

    private void UnsubscribeEdge(LaneEdge edge)
    {
        if (_subscribedEdges.Remove(edge))
        {
            edge.PropertyChanged -= OnGraphItemPropertyChanged;
        }
    }

    private void UnsubscribeModel()
    {
        if (_subscribedModel is not null)
        {
            _subscribedModel.Lanes.CollectionChanged -= OnModelCollectionChanged;
            _subscribedModel.Nodes.CollectionChanged -= OnModelCollectionChanged;
            _subscribedModel.Edges.CollectionChanged -= OnModelCollectionChanged;
            _subscribedModel.PropertyChanged -= OnModelPropertyChanged;
        }

        foreach (Lane lane in _subscribedLanes)
        {
            lane.PropertyChanged -= OnGraphItemPropertyChanged;
        }

        foreach (LaneNode node in _subscribedNodes)
        {
            node.PropertyChanged -= OnGraphItemPropertyChanged;
        }

        foreach (LaneEdge edge in _subscribedEdges)
        {
            edge.PropertyChanged -= OnGraphItemPropertyChanged;
        }

        _subscribedLanes.Clear();
        _subscribedNodes.Clear();
        _subscribedEdges.Clear();
        _subscribedModel = null;
    }

    private void OnGraphItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        InvalidateVisual();
    }

    private void RebuildLaneIndexes()
    {
        _laneIndexByKey.Clear();
        _visibleLanes.Clear();
        if (Model is null)
        {
            return;
        }

        for (int i = 0; i < Model.Lanes.Count; i++)
        {
            Lane lane = Model.Lanes[i];
            if (!lane.IsVisible)
            {
                continue;
            }

            _laneIndexByKey[lane.Key] = _visibleLanes.Count;
            _visibleLanes.Add(lane);
        }
    }

    private void DrawHeader(DrawingContext context, IColumnAxis axis)
    {
        Rect header = new(LaneGutterWidth, 0d, Math.Max(0d, Bounds.Width - LaneGutterWidth), HeaderHeight);
        using (context.PushClip(header))
        {
            for (int i = 0; i < axis.Headers.Count; i++)
            {
                ColumnHeaderSpan span = axis.Headers[i];
                double x = BodyX(axis.GetStart(span.FirstColumn));
                double width = GetHeaderSpanWidth(axis, span);
                Rect rect = new(x, 0d, width, HeaderHeight);
                context.DrawRectangle(null, new Pen(GridLineBrush, 1d), rect);
                DrawText(context, span.Label?.ToString() ?? string.Empty, rect.Deflate(new Thickness(4d, 7d)), MutedTextBrush, 11d, FontWeight.Regular, TextAlignment.Center);
            }
        }
    }

    private void DrawLaneBackgrounds(DrawingContext context, IColumnAxis axis)
    {
        Rect body = new(LaneGutterWidth, HeaderHeight, Math.Max(0d, Bounds.Width - LaneGutterWidth), Math.Max(0d, Bounds.Height - HeaderHeight));
        using (context.PushClip(body))
        {
            for (int laneIndex = 0; laneIndex < _visibleLanes.Count; laneIndex++)
            {
                double y = LaneY(laneIndex);
                Rect laneRect = new(LaneGutterWidth, y, body.Width, LaneHeight);
                if (laneIndex % 2 == 1)
                {
                    context.DrawRectangle(LaneAlternateBrush, null, laneRect);
                }

                context.DrawLine(new Pen(GridLineBrush, 1d), new Point(LaneGutterWidth, y), new Point(Bounds.Width, y));
            }

            for (int column = 0; column < axis.ColumnCount; column++)
            {
                double x = BodyX(axis.GetStart(column));
                context.DrawLine(new Pen(GridLineBrush, 0.5d), new Point(x, HeaderHeight), new Point(x, Bounds.Height));
            }
        }
    }

    private void DrawLaneGutter(DrawingContext context)
    {
        Rect gutter = new(0d, HeaderHeight, LaneGutterWidth, Math.Max(0d, Bounds.Height - HeaderHeight));
        context.DrawRectangle(LaneGutterBackground, null, new Rect(0d, 0d, LaneGutterWidth, Bounds.Height));
        using (context.PushClip(gutter))
        {
            for (int laneIndex = 0; laneIndex < _visibleLanes.Count; laneIndex++)
            {
                Lane lane = _visibleLanes[laneIndex];
                double y = LaneY(laneIndex);
                Rect rect = new(0d, y, LaneGutterWidth, LaneHeight);
                if (laneIndex % 2 == 1)
                {
                    context.DrawRectangle(LaneAlternateBrush, null, rect);
                }

                if (lane.Content is RevisionGraphLaneContent content)
                {
                    context.DrawRectangle(content.Brush, null, new Rect(8d, y + LaneHeight / 2d - 5d, 10d, 10d), 2d, 2d);
                    DrawText(context, content.Title, new Rect(26d, y + 7d, LaneGutterWidth - 34d, LaneHeight - 10d), TextBrush, 12d, FontWeight.Regular, TextAlignment.Left);
                }
                else
                {
                    DrawText(context, lane.Key.ToString() ?? string.Empty, new Rect(10d, y + 7d, LaneGutterWidth - 18d, LaneHeight - 10d), TextBrush, 12d, FontWeight.Regular, TextAlignment.Left);
                }
            }
        }
    }

    private void DrawRevisionSpans(DrawingContext context, IColumnAxis axis)
    {
        if (Model is null)
        {
            return;
        }

        Rect body = new(LaneGutterWidth, HeaderHeight, Math.Max(0d, Bounds.Width - LaneGutterWidth), Math.Max(0d, Bounds.Height - HeaderHeight));
        using (context.PushClip(body))
        {
            foreach (IGrouping<object, LaneNode> laneNodes in Model.Nodes.Where(node => node.IsVisible).GroupBy(node => node.LaneKey))
            {
                if (!_laneIndexByKey.TryGetValue(laneNodes.Key, out int laneIndex))
                {
                    continue;
                }

                List<LaneNode> ordered = [.. laneNodes.OrderBy(node => node.FirstColumn)];
                for (int i = 0; i < ordered.Count; i++)
                {
                    LaneNode node = ordered[i];
                    int firstColumn = Math.Clamp(node.FirstColumn, 0, axis.ColumnCount - 1);
                    int nextColumn = i + 1 < ordered.Count
                        ? Math.Clamp(ordered[i + 1].FirstColumn, firstColumn + 1, axis.ColumnCount)
                        : axis.ColumnCount;
                    double left = BodyX(axis.GetStart(firstColumn)) + 3d;
                    double right = nextColumn < axis.ColumnCount
                        ? BodyX(axis.GetStart(nextColumn)) - 3d
                        : BodyX(axis.TotalWidth) - 3d;
                    double width = Math.Max(18d, right - left);
                    double top = LaneY(laneIndex) + (LaneHeight - NodeHeight) / 2d;
                    Rect rect = new(left, top, width, NodeHeight);
                    _nodeScreenRects[node] = rect;
                    DrawNode(context, node, rect);
                }
            }
        }
    }

    private void DrawNode(DrawingContext context, LaneNode node, Rect rect)
    {
        RevisionGraphNodeContent? content = node.Content as RevisionGraphNodeContent;
        IBrush fill = content?.Brush ?? ThemeResourceResolver.ResolveBrush(AppBrushKeys.AccentPrimary, Brushes.DodgerBlue);
        var border = ReferenceEquals(node, SelectedNode)
            ? new Pen(SelectedNodeBorderBrush, SelectedNodeBorderThickness)
            : new Pen(Brushes.Transparent, 0d);
        context.DrawRectangle(fill, border, rect, 4d, 4d);

        string label = content is null ? string.Empty : $"#{content.Label}";
        DrawText(context, label, rect.Deflate(new Thickness(7d, 4d)), NodeTextBrush, 12d, FontWeight.SemiBold, TextAlignment.Left);
    }

    private void DrawEdges(DrawingContext context, IColumnAxis axis)
    {
        if (Model is null)
        {
            return;
        }

        Rect body = new(LaneGutterWidth, HeaderHeight, Math.Max(0d, Bounds.Width - LaneGutterWidth), Math.Max(0d, Bounds.Height - HeaderHeight));
        using (context.PushClip(body))
        {
            for (int i = 0; i < Model.Edges.Count; i++)
            {
                LaneEdge edge = Model.Edges[i];
                if (!edge.From.IsVisible || !edge.To.IsVisible)
                {
                    continue;
                }

                if (!_laneIndexByKey.TryGetValue(edge.From.LaneKey, out int fromLane)
                    || !_laneIndexByKey.TryGetValue(edge.To.LaneKey, out int toLane))
                {
                    continue;
                }

                double fromX = BodyX(axis.GetCenter(Math.Clamp(edge.From.FirstColumn, 0, axis.ColumnCount - 1)));
                double toX = BodyX(axis.GetCenter(Math.Clamp(edge.To.FirstColumn, 0, axis.ColumnCount - 1)));
                double fromY = LaneY(fromLane) + LaneHeight / 2d;
                double toY = LaneY(toLane) + LaneHeight / 2d;
                IBrush brush = edge.Brush ?? EdgeBrush;
                double thickness = edge.Thickness ?? 1.5d;
                var pen = new Pen(brush, thickness)
                {
                    LineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
                Geometry geometry = BuildEdgeGeometry(fromX, fromY, toX, toY);
                using (context.PushOpacity(edge.Opacity ?? 1d))
                {
                    context.DrawGeometry(null, pen, geometry);
                    DrawArrow(context, new Point(toX, toY), new Point(fromX, fromY), brush);
                }
            }
        }
    }

    private void DrawSeparators(DrawingContext context)
    {
        var pen = new Pen(GridLineBrush, 1d);
        context.DrawLine(pen, new Point(0d, HeaderHeight), new Point(Bounds.Width, HeaderHeight));
        context.DrawLine(pen, new Point(LaneGutterWidth, 0d), new Point(LaneGutterWidth, Bounds.Height));
    }

    private void DrawMinimap(DrawingContext context, IColumnAxis axis)
    {
        if (Model is null || !TryGetMinimapLayout(axis, out Rect map, out Point origin, out double scale))
        {
            _minimapRect = default;
            return;
        }

        _minimapRect = map;
        using (context.PushOpacity(0.92d))
        {
            context.DrawRectangle(LaneGutterBackground, new Pen(GridLineBrush, 1d), map, 5d, 5d);
        }

        Rect contentRect = new(origin.X, origin.Y, axis.TotalWidth * scale, _visibleLanes.Count * LaneHeight * scale);
        using (context.PushClip(map.Deflate(new Thickness(6d))))
        {
            for (int laneIndex = 0; laneIndex < _visibleLanes.Count; laneIndex++)
            {
                double y = origin.Y + laneIndex * LaneHeight * scale;
                if (laneIndex % 2 == 1)
                {
                    context.DrawRectangle(LaneAlternateBrush, null, new Rect(contentRect.X, y, contentRect.Width, Math.Max(1d, LaneHeight * scale)));
                }
            }

            foreach (IGrouping<object, LaneNode> laneNodes in Model.Nodes.Where(node => node.IsVisible).GroupBy(node => node.LaneKey))
            {
                if (!_laneIndexByKey.TryGetValue(laneNodes.Key, out int laneIndex))
                {
                    continue;
                }

                List<LaneNode> ordered = [.. laneNodes.OrderBy(node => node.FirstColumn)];
                for (int i = 0; i < ordered.Count; i++)
                {
                    LaneNode node = ordered[i];
                    int firstColumn = Math.Clamp(node.FirstColumn, 0, axis.ColumnCount - 1);
                    int nextColumn = i + 1 < ordered.Count
                        ? Math.Clamp(ordered[i + 1].FirstColumn, firstColumn + 1, axis.ColumnCount)
                        : axis.ColumnCount;
                    double left = origin.X + axis.GetStart(firstColumn) * scale;
                    double right = nextColumn < axis.ColumnCount
                        ? origin.X + axis.GetStart(nextColumn) * scale
                        : origin.X + axis.TotalWidth * scale;
                    double top = origin.Y + laneIndex * LaneHeight * scale + Math.Max(1d, LaneHeight * scale * 0.28d);
                    double height = Math.Max(2d, LaneHeight * scale * 0.44d);
                    IBrush fill = node.Content is RevisionGraphNodeContent content
                        ? content.Brush
                        : ThemeResourceResolver.ResolveBrush(AppBrushKeys.AccentPrimary, Brushes.DodgerBlue);
                    context.DrawRectangle(fill, null, new Rect(left, top, Math.Max(2d, right - left), height), 1d, 1d);
                }
            }

            Rect viewport = GetMinimapViewportRect(axis, origin, scale);
            context.DrawRectangle(null, new Pen(SelectedNodeBorderBrush, 2d), viewport, 2d, 2d);
        }
    }

    private void DrawEmptyState(DrawingContext context, Rect viewport)
    {
        DrawText(
            context,
            "No revision graph data",
            new Rect(Math.Max(16d, viewport.Center.X - 90d), Math.Max(16d, viewport.Center.Y - 12d), 220d, 28d),
            MutedTextBrush,
            14d,
            FontWeight.SemiBold,
            TextAlignment.Center);
    }

    private static Geometry BuildEdgeGeometry(double fromX, double fromY, double toX, double toY)
    {
        var geometry = new StreamGeometry();
        using StreamGeometryContext ctx = geometry.Open();
        ctx.BeginFigure(new Point(fromX, fromY), false);
        if (Math.Abs(fromY - toY) < 0.5d)
        {
            ctx.LineTo(new Point(toX, toY));
        }
        else
        {
            double midX = fromX + (toX - fromX) * 0.5d;
            ctx.LineTo(new Point(midX, fromY));
            ctx.LineTo(new Point(midX, toY));
            ctx.LineTo(new Point(toX, toY));
        }

        ctx.EndFigure(false);
        return geometry;
    }

    private static void DrawArrow(DrawingContext context, Point tip, Point source, IBrush brush)
    {
        Vector direction = tip - source;
        if (direction.Length < 0.1d)
        {
            return;
        }

        direction = direction.Normalize();
        Vector normal = new(-direction.Y, direction.X);
        const double length = 6d;
        const double width = 4d;
        Point baseCenter = tip - direction * length;
        var geometry = new StreamGeometry();
        using StreamGeometryContext ctx = geometry.Open();
        ctx.BeginFigure(tip, true);
        ctx.LineTo(baseCenter + normal * width);
        ctx.LineTo(baseCenter - normal * width);
        ctx.EndFigure(true);
        context.DrawGeometry(brush, null, geometry);
    }

    private void DrawText(
        DrawingContext context,
        string text,
        Rect rect,
        IBrush brush,
        double fontSize,
        FontWeight weight,
        TextAlignment alignment)
    {
        if (string.IsNullOrWhiteSpace(text) || rect.Width <= 2d || rect.Height <= 2d)
        {
            return;
        }

        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, weight),
            fontSize,
            brush)
        {
            MaxTextWidth = Math.Max(4d, rect.Width),
            MaxTextHeight = Math.Max(4d, rect.Height),
            TextAlignment = alignment,
            Trimming = TextTrimming.CharacterEllipsis
        };
        context.DrawText(formatted, rect.TopLeft);
    }

    private LaneNode? HitTestNode(Point point)
    {
        if (_nodeScreenRects.Count == 0)
        {
            RebuildLaneIndexes();
            if (ResolveAxis() is { } axis)
            {
                RebuildHitTestRects(axis);
            }
        }

        foreach ((LaneNode node, Rect rect) in _nodeScreenRects)
        {
            if (rect.Contains(point))
            {
                return node;
            }
        }

        return null;
    }

    private void RebuildHitTestRects(IColumnAxis axis)
    {
        _nodeScreenRects.Clear();
        if (Model is null)
        {
            return;
        }

        foreach (IGrouping<object, LaneNode> laneNodes in Model.Nodes.Where(node => node.IsVisible).GroupBy(node => node.LaneKey))
        {
            if (!_laneIndexByKey.TryGetValue(laneNodes.Key, out int laneIndex))
            {
                continue;
            }

            List<LaneNode> ordered = [.. laneNodes.OrderBy(node => node.FirstColumn)];
            for (int i = 0; i < ordered.Count; i++)
            {
                LaneNode node = ordered[i];
                int firstColumn = Math.Clamp(node.FirstColumn, 0, axis.ColumnCount - 1);
                int nextColumn = i + 1 < ordered.Count ? Math.Clamp(ordered[i + 1].FirstColumn, firstColumn + 1, axis.ColumnCount) : axis.ColumnCount;
                double left = BodyX(axis.GetStart(firstColumn)) + 3d;
                double right = nextColumn < axis.ColumnCount ? BodyX(axis.GetStart(nextColumn)) - 3d : BodyX(axis.TotalWidth) - 3d;
                double top = LaneY(laneIndex) + (LaneHeight - NodeHeight) / 2d;
                _nodeScreenRects[node] = new Rect(left, top, Math.Max(18d, right - left), NodeHeight);
            }
        }
    }

    private IColumnAxis? ResolveAxis()
    {
        return ColumnAxis ?? Model?.ColumnAxis;
    }

    private double BodyX(double worldX)
    {
        return LaneGutterWidth + worldX * _zoom - _scrollX;
    }

    private double LaneY(int laneIndex)
    {
        return HeaderHeight + laneIndex * LaneHeight - _scrollY;
    }

    private double GetHeaderSpanWidth(IColumnAxis axis, ColumnHeaderSpan span)
    {
        int lastColumn = Math.Clamp(span.FirstColumn + span.Span - 1, span.FirstColumn, axis.ColumnCount - 1);
        return (axis.GetStart(lastColumn) + axis.GetWidth(lastColumn) - axis.GetStart(span.FirstColumn)) * _zoom;
    }

    private void ZoomAt(Point screenPoint, double factor)
    {
        double oldZoom = _zoom;
        _zoom = Math.Clamp(_zoom * factor, 0.35d, 3.5d);
        double bodyX = Math.Max(0d, screenPoint.X - LaneGutterWidth);
        double worldX = (_scrollX + bodyX) / oldZoom;
        _scrollX = worldX * _zoom - bodyX;
        ClampScroll();
        _nodeScreenRects.Clear();
        InvalidateVisual();
    }

    private void AnimateScrollTo(double targetX, double targetY)
    {
        RebuildLaneIndexes();
        (targetX, targetY) = ClampScrollValues(targetX, targetY);
        if (Math.Abs(targetX - _scrollX) < 0.5d && Math.Abs(targetY - _scrollY) < 0.5d)
        {
            _scrollX = targetX;
            _scrollY = targetY;
            _nodeScreenRects.Clear();
            InvalidateVisual();
            return;
        }

        _scrollAnimationStartX = _scrollX;
        _scrollAnimationStartY = _scrollY;
        _scrollAnimationTargetX = targetX;
        _scrollAnimationTargetY = targetY;
        _scrollAnimationWatch.Restart();
        _scrollAnimationTimer.Start();
    }

    private void OnScrollAnimationTick(object? sender, EventArgs e)
    {
        double progress = Math.Clamp(_scrollAnimationWatch.Elapsed.TotalMilliseconds / ScrollAnimationMilliseconds, 0d, 1d);
        double eased = EaseInOutQuart(progress);
        _scrollX = Lerp(_scrollAnimationStartX, _scrollAnimationTargetX, eased);
        _scrollY = Lerp(_scrollAnimationStartY, _scrollAnimationTargetY, eased);
        ClampScroll();
        _nodeScreenRects.Clear();
        InvalidateVisual();

        if (progress >= 1d)
        {
            _scrollAnimationTimer.Stop();
            _scrollAnimationWatch.Reset();
        }
    }

    private void CancelScrollAnimation()
    {
        if (!_scrollAnimationTimer.IsEnabled)
        {
            return;
        }

        _scrollAnimationTimer.Stop();
        _scrollAnimationWatch.Reset();
    }

    private void ScrollToMinimapPoint(Point point)
    {
        if (ResolveAxis() is not { } axis || !TryGetMinimapLayout(axis, out _, out Point origin, out double scale))
        {
            return;
        }

        double worldX = Math.Max(0d, (point.X - origin.X) / scale);
        double worldY = Math.Max(0d, (point.Y - origin.Y) / scale);
        double viewportWorldWidth = Math.Max(1d, Bounds.Width - LaneGutterWidth) / _zoom;
        double viewportWorldHeight = Math.Max(1d, Bounds.Height - HeaderHeight);
        _scrollX = (worldX - viewportWorldWidth / 2d) * _zoom;
        _scrollY = worldY - viewportWorldHeight / 2d;
        ClampScroll();
        _nodeScreenRects.Clear();
        InvalidateVisual();
    }

    private Rect GetMinimapViewportRect(IColumnAxis axis, Point origin, double scale)
    {
        double worldX = _scrollX / Math.Max(0.01d, _zoom);
        double worldWidth = Math.Max(1d, Bounds.Width - LaneGutterWidth) / Math.Max(0.01d, _zoom);
        double worldY = _scrollY;
        double worldHeight = Math.Max(1d, Bounds.Height - HeaderHeight);
        Rect viewport = new(
            origin.X + worldX * scale,
            origin.Y + worldY * scale,
            Math.Min(axis.TotalWidth, worldWidth) * scale,
            Math.Min(_visibleLanes.Count * LaneHeight, worldHeight) * scale);
        return viewport;
    }

    private bool TryGetMinimapLayout(IColumnAxis axis, out Rect map, out Point origin, out double scale)
    {
        map = default;
        origin = default;
        scale = 1d;
        double contentWidth = axis.TotalWidth;
        double contentHeight = _visibleLanes.Count * LaneHeight;
        if (contentWidth <= 0d || contentHeight <= 0d || Bounds.Width < 120d || Bounds.Height < 100d)
        {
            return false;
        }

        double width = Math.Min(MinimapWidth, Math.Max(96d, Bounds.Width - MinimapMargin * 2d));
        double height = Math.Min(MinimapHeight, Math.Max(72d, Bounds.Height - HeaderHeight - MinimapMargin * 2d));
        if (width <= 96d || height <= 72d)
        {
            return false;
        }

        map = new Rect(Bounds.Width - width - MinimapMargin, Bounds.Height - height - MinimapMargin, width, height);
        Rect inner = map.Deflate(new Thickness(8d));
        scale = Math.Min(inner.Width / contentWidth, inner.Height / contentHeight);
        double scaledWidth = contentWidth * scale;
        double scaledHeight = contentHeight * scale;
        origin = new Point(inner.X + (inner.Width - scaledWidth) / 2d, inner.Y + (inner.Height - scaledHeight) / 2d);
        return true;
    }

    private void ClampScroll()
    {
        (_scrollX, _scrollY) = ClampScrollValues(_scrollX, _scrollY);
    }

    private (double X, double Y) ClampScrollValues(double x, double y)
    {
        double contentWidth = (ResolveAxis()?.TotalWidth ?? 0d) * _zoom;
        double contentHeight = _visibleLanes.Count * LaneHeight;
        double viewportWidth = Math.Max(0d, Bounds.Width - LaneGutterWidth);
        double viewportHeight = Math.Max(0d, Bounds.Height - HeaderHeight);
        return (
            Math.Clamp(x, 0d, Math.Max(0d, contentWidth - viewportWidth)),
            Math.Clamp(y, 0d, Math.Max(0d, contentHeight - viewportHeight)));
    }

    private static double EaseInOutQuart(double value)
    {
        return value < 0.5d
            ? 8d * value * value * value * value
            : 1d - Math.Pow(-2d * value + 2d, 4d) / 2d;
    }

    private static double Lerp(double start, double end, double progress)
    {
        return start + (end - start) * progress;
    }
}

/// <summary>
/// Provides context for revision lane graph node clicks.
/// </summary>
public sealed class RevisionLaneGraphNodePointerReleasedEventArgs : EventArgs
{
    public RevisionLaneGraphNodePointerReleasedEventArgs(LaneNode node)
    {
        Node = node;
    }

    public LaneNode Node { get; }
}

/// <summary>
/// Provides context for revision lane graph context-menu requests.
/// </summary>
public sealed class RevisionLaneGraphNodeContextRequestedEventArgs : EventArgs
{
    public RevisionLaneGraphNodeContextRequestedEventArgs(LaneNode node)
    {
        Node = node;
    }

    public LaneNode Node { get; }
    public ContextMenu? ContextMenu { get; set; }
}
