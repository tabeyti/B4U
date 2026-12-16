using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using B4U.Common;
using B4U.ViewModels.Tools.Streams;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace B4U.Controls;

/// <summary>
/// Renders Perforce stream relationships as a pan/zoom metro map.
/// </summary>
public sealed class StreamMetroGraphControl : Control
{
    public static readonly StyledProperty<IEnumerable?> NodesProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, IEnumerable?>(nameof(Nodes));

    public static readonly StyledProperty<IEnumerable?> EdgesProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, IEnumerable?>(nameof(Edges));

    public static readonly StyledProperty<StreamGraphNodeViewModel?> SelectedNodeProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, StreamGraphNodeViewModel?>(
            nameof(SelectedNode),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<IBrush> BackgroundBrushProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, IBrush>(
            nameof(BackgroundBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.SurfaceBase, Brushes.Black));

    public static readonly StyledProperty<IBrush> BandBrushProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, IBrush>(
            nameof(BandBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.FillSubtle, Brushes.DimGray));

    public static readonly StyledProperty<IBrush> BandTextBrushProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, IBrush>(
            nameof(BandTextBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextSecondary, Brushes.Gray));

    public static readonly StyledProperty<IBrush> NodeTextBrushProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, IBrush>(
            nameof(NodeTextBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextInverse, Brushes.White));

    public static readonly StyledProperty<IBrush> MutedNodeTextBrushProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, IBrush>(
            nameof(MutedNodeTextBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextSecondary, Brushes.Gray));

    public static readonly StyledProperty<IBrush> SelectedNodeBorderBrushProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, IBrush>(
            nameof(SelectedNodeBorderBrush),
            ThemeResourceResolver.ResolveBrush(AppBrushKeys.AccentPrimary, Brushes.DodgerBlue));

    public static readonly StyledProperty<double> NodeHeightProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, double>(nameof(NodeHeight), 46d);

    public static readonly StyledProperty<double> RouteThicknessProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, double>(nameof(RouteThickness), 6d);

    public static readonly StyledProperty<double> ArrowScaleProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, double>(nameof(ArrowScale), 1.35d);

    public static readonly StyledProperty<double> LaneHeightProperty =
        AvaloniaProperty.Register<StreamMetroGraphControl, double>(nameof(LaneHeight), 92d);

    private readonly List<StreamGraphNodeViewModel> _nodes = [];
    private readonly List<StreamGraphEdgeViewModel> _edges = [];
    private readonly Dictionary<StreamGraphNodeViewModel, Rect> _nodeWorldRects = new();
    private INotifyCollectionChanged? _nodeCollection;
    private INotifyCollectionChanged? _edgeCollection;
    private Point _panOffset = new(48, 48);
    private Point _lastPointerPosition;
    private Rect _minimapRect;
    private bool _isPanning;
    private bool _isDraggingMinimap;
    private bool _needsFit = true;
    private double _scale = 1d;
    private const double MinimapWidth = 220d;
    private const double MinimapHeight = 140d;
    private const double MinimapMargin = 14d;

    public event EventHandler<StreamMetroGraphNodeContextRequestedEventArgs>? NodeContextRequested;

    public IEnumerable? Nodes
    {
        get => GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    public IEnumerable? Edges
    {
        get => GetValue(EdgesProperty);
        set => SetValue(EdgesProperty, value);
    }

    public StreamGraphNodeViewModel? SelectedNode
    {
        get => GetValue(SelectedNodeProperty);
        set => SetValue(SelectedNodeProperty, value);
    }

    public IBrush BackgroundBrush
    {
        get => GetValue(BackgroundBrushProperty);
        set => SetValue(BackgroundBrushProperty, value);
    }

    public IBrush BandBrush
    {
        get => GetValue(BandBrushProperty);
        set => SetValue(BandBrushProperty, value);
    }

    public IBrush BandTextBrush
    {
        get => GetValue(BandTextBrushProperty);
        set => SetValue(BandTextBrushProperty, value);
    }

    public IBrush NodeTextBrush
    {
        get => GetValue(NodeTextBrushProperty);
        set => SetValue(NodeTextBrushProperty, value);
    }

    public IBrush MutedNodeTextBrush
    {
        get => GetValue(MutedNodeTextBrushProperty);
        set => SetValue(MutedNodeTextBrushProperty, value);
    }

    public IBrush SelectedNodeBorderBrush
    {
        get => GetValue(SelectedNodeBorderBrushProperty);
        set => SetValue(SelectedNodeBorderBrushProperty, value);
    }

    public double NodeHeight
    {
        get => GetValue(NodeHeightProperty);
        set => SetValue(NodeHeightProperty, value);
    }

    public double RouteThickness
    {
        get => GetValue(RouteThicknessProperty);
        set => SetValue(RouteThicknessProperty, value);
    }

    public double ArrowScale
    {
        get => GetValue(ArrowScaleProperty);
        set => SetValue(ArrowScaleProperty, value);
    }

    public double LaneHeight
    {
        get => GetValue(LaneHeightProperty);
        set => SetValue(LaneHeightProperty, value);
    }

    static StreamMetroGraphControl()
    {
        AffectsRender<StreamMetroGraphControl>(
            BackgroundBrushProperty,
            BandBrushProperty,
            BandTextBrushProperty,
            NodeTextBrushProperty,
            MutedNodeTextBrushProperty,
            SelectedNodeBorderBrushProperty,
            NodeHeightProperty,
            RouteThicknessProperty,
            ArrowScaleProperty,
            LaneHeightProperty,
            SelectedNodeProperty);
        NodesProperty.Changed.AddClassHandler<StreamMetroGraphControl>((control, _) => control.ReloadGraph());
        EdgesProperty.Changed.AddClassHandler<StreamMetroGraphControl>((control, _) => control.ReloadGraph());
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        _needsFit = true;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        PointerPoint point = e.GetCurrentPoint(this);
        _lastPointerPosition = point.Position;

        if (_minimapRect.Contains(point.Position))
        {
            _isDraggingMinimap = true;
            e.Pointer.Capture(this);
            PanToMinimapPoint(point.Position);
            e.Handled = true;
            return;
        }

        if (point.Properties.IsLeftButtonPressed)
        {
            StreamGraphNodeViewModel? node = HitTestNode(point.Position);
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
                PanToMinimapPoint(e.GetPosition(this));
                e.Handled = true;
            }

            return;
        }

        Point position = e.GetPosition(this);
        Vector delta = position - _lastPointerPosition;
        _lastPointerPosition = position;
        _panOffset += delta;
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        PointerPoint point = e.GetCurrentPoint(this);
        if (point.Properties.PointerUpdateKind == PointerUpdateKind.RightButtonReleased)
        {
            StreamGraphNodeViewModel? node = HitTestNode(point.Position);
            if (node is not null)
            {
                SelectedNode = node;
                var args = new StreamMetroGraphNodeContextRequestedEventArgs(node);
                NodeContextRequested?.Invoke(this, args);
                if (args.Flyout is not null)
                {
                    args.Flyout.Placement = PlacementMode.Pointer;
                    args.Flyout.ShowAt(this);
                }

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

        if (_isDraggingMinimap)
        {
            _isDraggingMinimap = false;
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        double factor = e.Delta.Y > 0 ? 1.12d : 0.88d;
        ZoomAt(e.GetPosition(this), factor);
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        Rect viewport = new(Bounds.Size);
        context.DrawRectangle(BackgroundBrush, null, viewport);
        if (_nodes.Count == 0)
        {
            DrawEmptyState(context, viewport);
            return;
        }

        RebuildWorldRects();
        if (_needsFit)
        {
            FitToScreenCore(invalidate: false);
            _needsFit = false;
        }

        DrawRoutes(context);
        DrawNodes(context);
        DrawMinimap(context);
    }

    /// <summary>
    /// Zooms in around the center of the control.
    /// </summary>
    public void ZoomIn()
    {
        ZoomAt(new Point(Bounds.Width / 2d, Bounds.Height / 2d), 1.18d);
    }

    /// <summary>
    /// Zooms out around the center of the control.
    /// </summary>
    public void ZoomOut()
    {
        ZoomAt(new Point(Bounds.Width / 2d, Bounds.Height / 2d), 0.84d);
    }

    /// <summary>
    /// Fits the graph bounds into the current viewport.
    /// </summary>
    public void FitToScreen()
    {
        FitToScreenCore(invalidate: true);
    }

    private void FitToScreenCore(bool invalidate)
    {
        Rect bounds = GetWorldBounds();
        if (bounds.Width <= 0 || bounds.Height <= 0 || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        const double padding = 56d;
        double availableWidth = Math.Max(1d, Bounds.Width - (padding * 2d));
        double availableHeight = Math.Max(1d, Bounds.Height - (padding * 2d));
        _scale = Math.Clamp(Math.Min(availableWidth / bounds.Width, availableHeight / bounds.Height), 0.45d, 1.4d);
        _panOffset = new Point(
            (Bounds.Width - (bounds.Width * _scale)) / 2d - (bounds.X * _scale),
            (Bounds.Height - (bounds.Height * _scale)) / 2d - (bounds.Y * _scale));
        if (invalidate)
        {
            InvalidateVisual();
        }
    }

    /// <summary>
    /// Centers the viewport on the supplied stream node.
    /// </summary>
    public void BringNodeIntoView(StreamGraphNodeViewModel? node)
    {
        if (node is null)
        {
            FitToScreen();
            return;
        }

        RebuildWorldRects();
        if (!_nodeWorldRects.TryGetValue(node, out Rect rect))
        {
            return;
        }

        Point center = rect.Center;
        _panOffset = new Point(
            (Bounds.Width / 2d) - (center.X * _scale),
            (Bounds.Height / 2d) - (center.Y * _scale));
        InvalidateVisual();
    }

    private void ReloadGraph()
    {
        UnsubscribeItems();
        _nodeCollection = Nodes as INotifyCollectionChanged;
        _edgeCollection = Edges as INotifyCollectionChanged;
        if (_nodeCollection is not null)
        {
            _nodeCollection.CollectionChanged += OnGraphCollectionChanged;
        }

        if (_edgeCollection is not null)
        {
            _edgeCollection.CollectionChanged += OnGraphCollectionChanged;
        }

        ReloadItems();
    }

    private void OnGraphCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        ReloadItems();
    }

    private void ReloadItems()
    {
        UnsubscribeItemProperties();
        _nodes.Clear();
        _edges.Clear();
        AddItems(Nodes, _nodes);
        AddItems(Edges, _edges);
        SubscribeItemProperties();
        _needsFit = true;
        InvalidateVisual();
    }

    private static void AddItems<T>(IEnumerable? source, List<T> target)
    {
        if (source is null)
        {
            return;
        }

        foreach (object? item in source)
        {
            if (item is T typed)
            {
                target.Add(typed);
            }
        }
    }

    private void SubscribeItemProperties()
    {
        for (int i = 0; i < _nodes.Count; i++)
        {
            _nodes[i].PropertyChanged += OnGraphItemPropertyChanged;
        }

        for (int i = 0; i < _edges.Count; i++)
        {
            _edges[i].PropertyChanged += OnGraphItemPropertyChanged;
        }
    }

    private void UnsubscribeItems()
    {
        if (_nodeCollection is not null)
        {
            _nodeCollection.CollectionChanged -= OnGraphCollectionChanged;
            _nodeCollection = null;
        }

        if (_edgeCollection is not null)
        {
            _edgeCollection.CollectionChanged -= OnGraphCollectionChanged;
            _edgeCollection = null;
        }

        UnsubscribeItemProperties();
    }

    private void UnsubscribeItemProperties()
    {
        for (int i = 0; i < _nodes.Count; i++)
        {
            _nodes[i].PropertyChanged -= OnGraphItemPropertyChanged;
        }

        for (int i = 0; i < _edges.Count; i++)
        {
            _edges[i].PropertyChanged -= OnGraphItemPropertyChanged;
        }
    }

    private void OnGraphItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        InvalidateVisual();
    }

    private void RebuildWorldRects()
    {
        _nodeWorldRects.Clear();
        for (int i = 0; i < _nodes.Count; i++)
        {
            StreamGraphNodeViewModel node = _nodes[i];
            _nodeWorldRects[node] = new Rect(
                node.Location.X,
                node.Location.Y,
                Math.Max(180d, node.Width),
                NodeHeight);
        }
    }

    private void DrawRoutes(DrawingContext context)
    {
        for (int i = 0; i < _edges.Count; i++)
        {
            StreamGraphEdgeViewModel edge = _edges[i];
            if (!_nodeWorldRects.TryGetValue(edge.ParentNode, out Rect parent)
                || !_nodeWorldRects.TryGetValue(edge.ChildNode, out Rect child))
            {
                continue;
            }

            double directionValue = child.Center.X >= parent.Center.X ? 1d : -1d;
            Vector direction = new(directionValue, 0d);
            Point start = directionValue > 0d
                ? ToScreen(new Point(parent.Right, parent.Center.Y))
                : ToScreen(new Point(parent.Left, parent.Center.Y));
            Point targetEdge = directionValue > 0d
                ? ToScreen(new Point(child.Left, child.Center.Y))
                : ToScreen(new Point(child.Right, child.Center.Y));
            double zoom = Math.Clamp(_scale, 0.25d, 2.5d);
            double thickness = Math.Max(0.75d, (RouteThickness + edge.StrokeThickness - 2d) * zoom);
            double arrowLength = Math.Clamp(thickness * 2.4d * ArrowScale, 4d, 48d);
            double arrowWidth = Math.Clamp(thickness * 1.7d * ArrowScale, 3d, 38d);
            double arrowClearance = Math.Clamp(3d * ArrowScale * zoom, 1d, 14d);
            Point arrowTip = targetEdge - (direction * arrowClearance);
            Point routeEnd = arrowTip - (direction * arrowLength);
            var brush = new SolidColorBrush(Color.Parse(edge.Stroke), edge.Opacity);
            var pen = new Pen(brush, thickness)
            {
                LineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            Geometry route = BuildRouteGeometry(start, routeEnd);
            context.DrawGeometry(null, pen, route);
            DrawArrow(context, arrowTip, routeEnd, brush, arrowWidth);
        }
    }

    private void DrawNodes(DrawingContext context)
    {
        for (int i = 0; i < _nodes.Count; i++)
        {
            StreamGraphNodeViewModel node = _nodes[i];
            Rect rect = ToScreen(_nodeWorldRects[node]);
            var fill = GetNodeBrush(node);
            var border = node == SelectedNode
                ? new Pen(SelectedNodeBorderBrush, Math.Max(2d, 3d * _scale))
                : new Pen(new SolidColorBrush(Colors.Transparent), 0d);
            double radius = Math.Clamp(7d * _scale, 3d, 9d);
            context.DrawRectangle(fill, border, rect, radius, radius);

            if (node.IsCurrentWorkspaceStream)
            {
                Rect marker = new(rect.X, rect.Y, Math.Min(7d, rect.Width), rect.Height);
                context.DrawRectangle(ThemeResourceResolver.ResolveBrush(AppBrushKeys.Warning, Brushes.Goldenrod), null, marker, radius, radius);
            }

            IBrush textBrush = node.Opacity < 0.5d ? MutedNodeTextBrush : NodeTextBrush;
            double titleSize = Math.Clamp(14d * _scale, 8d, 16d);
            double metaSize = Math.Clamp(11d * _scale, 7d, 13d);
            double textInset = Math.Clamp(12d * _scale, 6d, 12d);
            double titleY = rect.Y + Math.Clamp(7d * _scale, 3d, 8d);
            double metaY = titleY + Math.Clamp(20d * _scale, 10d, 22d);
            DrawText(context, node.Name, new Point(rect.X + textInset, titleY), textBrush, titleSize, FontWeight.SemiBold, rect.Width - (textInset * 2d));
            DrawText(context, node.Type, new Point(rect.X + textInset, metaY), textBrush, metaSize, FontWeight.Regular, rect.Width - (textInset * 2d));

            if (node.IsContextOnly)
            {
                double contextWidth = Math.Clamp(48d * _scale, 32d, 48d);
                DrawText(context, "context", new Point(rect.Right - contextWidth - textInset, metaY), textBrush, Math.Clamp(10d * _scale, 7d, 12d), FontWeight.Regular, contextWidth);
            }
        }
    }

    private void DrawMinimap(DrawingContext context)
    {
        Rect worldBounds = GetWorldBounds();
        if (!TryGetMinimapLayout(worldBounds, out Rect map, out Rect inner, out double minimapScale))
        {
            _minimapRect = default;
            return;
        }

        _minimapRect = map;
        using (context.PushOpacity(0.92d))
        {
            context.DrawRectangle(BackgroundBrush, new Pen(BandTextBrush, 1d), map, 5d, 5d);
        }

        using (context.PushClip(inner))
        {
            for (int i = 0; i < _edges.Count; i++)
            {
                StreamGraphEdgeViewModel edge = _edges[i];
                if (!_nodeWorldRects.TryGetValue(edge.ParentNode, out Rect parent)
                    || !_nodeWorldRects.TryGetValue(edge.ChildNode, out Rect child))
                {
                    continue;
                }

                Point start = ToMinimap(parent.Center, worldBounds, inner, minimapScale);
                Point end = ToMinimap(child.Center, worldBounds, inner, minimapScale);
                var brush = new SolidColorBrush(Color.Parse(edge.Stroke), Math.Clamp(edge.Opacity, 0.18d, 0.75d));
                context.DrawLine(new Pen(brush, Math.Max(1d, edge.StrokeThickness * 0.45d)), start, end);
            }

            for (int i = 0; i < _nodes.Count; i++)
            {
                StreamGraphNodeViewModel node = _nodes[i];
                Rect worldRect = _nodeWorldRects[node];
                Rect miniRect = ToMinimap(worldRect, worldBounds, inner, minimapScale);
                IBrush fill = GetNodeBrush(node);
                context.DrawRectangle(fill, null, miniRect, 1d, 1d);
            }

            Rect viewport = GetMinimapViewportRect(worldBounds, inner, minimapScale);
            context.DrawRectangle(null, new Pen(SelectedNodeBorderBrush, 2d), viewport, 2d, 2d);
        }
    }

    private void DrawEmptyState(DrawingContext context, Rect viewport)
    {
        DrawText(
            context,
            "No stream graph data",
            new Point(Math.Max(16d, viewport.Center.X - 90d), Math.Max(16d, viewport.Center.Y - 12d)),
            BandTextBrush,
            14d,
            FontWeight.SemiBold,
            220d);
    }

    private static Geometry BuildRouteGeometry(Point start, Point end)
    {
        var geometry = new StreamGeometry();
        using StreamGeometryContext ctx = geometry.Open();
        ctx.BeginFigure(start, false);
        double direction = end.X >= start.X ? 1d : -1d;
        double dx = Math.Max(48d, Math.Abs(end.X - start.X) * 0.5d);
        Point control1 = new(start.X + (dx * direction), start.Y);
        Point control2 = new(end.X - (dx * direction), end.Y);
        ctx.CubicBezierTo(control1, control2, end);
        return geometry;
    }

    private static void DrawArrow(DrawingContext context, Point tip, Point baseCenter, IBrush brush, double width)
    {
        Vector direction = tip - baseCenter;
        if (direction.Length < 0.1d)
        {
            return;
        }

        direction = direction.Normalize();
        Vector normal = new(-direction.Y, direction.X);
        var geometry = new StreamGeometry();
        using StreamGeometryContext ctx = geometry.Open();
        ctx.BeginFigure(tip, true);
        ctx.LineTo(baseCenter + (normal * width * 0.5d));
        ctx.LineTo(baseCenter - (normal * width * 0.5d));
        ctx.EndFigure(true);
        context.DrawGeometry(brush, null, geometry);
    }

    private void DrawText(
        DrawingContext context,
        string text,
        Point origin,
        IBrush brush,
        double fontSize,
        FontWeight weight,
        double maxWidth)
    {
        if (string.IsNullOrWhiteSpace(text))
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
            MaxTextWidth = Math.Max(20d, maxWidth),
            Trimming = TextTrimming.CharacterEllipsis
        };
        context.DrawText(formatted, origin);
    }

    private IBrush GetNodeBrush(StreamGraphNodeViewModel node)
    {
        IBrush baseBrush;
        if (node.IsCurrentWorkspaceStream)
        {
            baseBrush = ThemeResourceResolver.ResolveBrush(AppBrushKeys.Warning, Brushes.Goldenrod);
        }
        else if (node.IsRelease)
        {
            baseBrush = ThemeResourceResolver.ResolveBrush(AppBrushKeys.Warning, Brushes.Orange);
        }
        else if (node.IsDevelopment)
        {
            baseBrush = ThemeResourceResolver.ResolveBrush(AppBrushKeys.Info, Brushes.SteelBlue);
        }
        else if (node.IsTask)
        {
            baseBrush = ThemeResourceResolver.ResolveBrush(AppBrushKeys.Success, Brushes.SeaGreen);
        }
        else if (node.IsVirtual)
        {
            baseBrush = ThemeResourceResolver.ResolveBrush(AppBrushKeys.TextSubtle, Brushes.Gray);
        }
        else
        {
            baseBrush = ThemeResourceResolver.ResolveBrush(AppBrushKeys.AccentPrimary, Brushes.DodgerBlue);
        }

        if (baseBrush is ISolidColorBrush solid)
        {
            return new SolidColorBrush(solid.Color, Math.Clamp(node.Opacity, 0.12d, 1d));
        }

        return baseBrush;
    }

    private StreamGraphNodeViewModel? HitTestNode(Point screenPoint)
    {
        RebuildWorldRects();
        for (int i = _nodes.Count - 1; i >= 0; i--)
        {
            StreamGraphNodeViewModel node = _nodes[i];
            if (ToScreen(_nodeWorldRects[node]).Contains(screenPoint))
            {
                return node;
            }
        }

        return null;
    }

    private void ZoomAt(Point screenPoint, double factor)
    {
        double oldScale = _scale;
        _scale = Math.Clamp(_scale * factor, 0.25d, 2.5d);
        Point world = new(
            (screenPoint.X - _panOffset.X) / oldScale,
            (screenPoint.Y - _panOffset.Y) / oldScale);
        _panOffset = new Point(
            screenPoint.X - (world.X * _scale),
            screenPoint.Y - (world.Y * _scale));
        InvalidateVisual();
    }

    private Rect GetWorldBounds()
    {
        RebuildWorldRects();
        if (_nodeWorldRects.Count == 0)
        {
            return default;
        }

        Rect bounds = _nodeWorldRects.Values.First();
        foreach (Rect rect in _nodeWorldRects.Values)
        {
            bounds = bounds.Union(rect);
        }

        return bounds.Inflate(new Thickness(80d, 80d, 120d, 80d));
    }

    private bool TryGetMinimapLayout(Rect worldBounds, out Rect map, out Rect inner, out double minimapScale)
    {
        map = default;
        inner = default;
        minimapScale = 1d;
        if (worldBounds.Width <= 0d || worldBounds.Height <= 0d || Bounds.Width < 160d || Bounds.Height < 120d)
        {
            return false;
        }

        double width = Math.Min(MinimapWidth, Math.Max(110d, Bounds.Width - MinimapMargin * 2d));
        double height = Math.Min(MinimapHeight, Math.Max(80d, Bounds.Height - MinimapMargin * 2d));
        if (width <= 110d || height <= 80d)
        {
            return false;
        }

        map = new Rect(Bounds.Width - width - MinimapMargin, Bounds.Height - height - MinimapMargin, width, height);
        Rect available = map.Deflate(new Thickness(8d));
        minimapScale = Math.Min(available.Width / worldBounds.Width, available.Height / worldBounds.Height);
        double scaledWidth = worldBounds.Width * minimapScale;
        double scaledHeight = worldBounds.Height * minimapScale;
        inner = new Rect(
            available.X + (available.Width - scaledWidth) / 2d,
            available.Y + (available.Height - scaledHeight) / 2d,
            scaledWidth,
            scaledHeight);
        return true;
    }

    private Rect GetMinimapViewportRect(Rect worldBounds, Rect inner, double minimapScale)
    {
        double scale = Math.Max(0.01d, _scale);
        Rect viewportWorld = new(
            -_panOffset.X / scale,
            -_panOffset.Y / scale,
            Bounds.Width / scale,
            Bounds.Height / scale);
        return ToMinimap(viewportWorld, worldBounds, inner, minimapScale);
    }

    private void PanToMinimapPoint(Point point)
    {
        Rect worldBounds = GetWorldBounds();
        if (!TryGetMinimapLayout(worldBounds, out _, out Rect inner, out double minimapScale))
        {
            return;
        }

        double worldX = worldBounds.X + (point.X - inner.X) / minimapScale;
        double worldY = worldBounds.Y + (point.Y - inner.Y) / minimapScale;
        _panOffset = new Point(
            Bounds.Width / 2d - worldX * _scale,
            Bounds.Height / 2d - worldY * _scale);
        InvalidateVisual();
    }

    private static Point ToMinimap(Point world, Rect worldBounds, Rect inner, double minimapScale)
    {
        return new Point(
            inner.X + (world.X - worldBounds.X) * minimapScale,
            inner.Y + (world.Y - worldBounds.Y) * minimapScale);
    }

    private static Rect ToMinimap(Rect world, Rect worldBounds, Rect inner, double minimapScale)
    {
        Point topLeft = ToMinimap(world.TopLeft, worldBounds, inner, minimapScale);
        return new Rect(
            topLeft.X,
            topLeft.Y,
            Math.Max(2d, world.Width * minimapScale),
            Math.Max(2d, world.Height * minimapScale));
    }

    private Point ToScreen(Point world)
    {
        return new Point((world.X * _scale) + _panOffset.X, (world.Y * _scale) + _panOffset.Y);
    }

    private Rect ToScreen(Rect world)
    {
        Point topLeft = ToScreen(world.TopLeft);
        return new Rect(topLeft.X, topLeft.Y, world.Width * _scale, world.Height * _scale);
    }

}

/// <summary>
/// Provides context for stream metro graph node context menus.
/// </summary>
public sealed class StreamMetroGraphNodeContextRequestedEventArgs : EventArgs
{
    public StreamMetroGraphNodeContextRequestedEventArgs(StreamGraphNodeViewModel node)
    {
        Node = node;
    }

    public StreamGraphNodeViewModel Node { get; }
    public MenuFlyout? Flyout { get; set; }
}
