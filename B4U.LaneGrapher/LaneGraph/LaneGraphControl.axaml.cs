using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Path = Avalonia.Controls.Shapes.Path;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace B4U.LaneGrapher.LaneGraph;

[TemplatePart("PART_HeaderCanvas",   typeof(Canvas))]
[TemplatePart("PART_LaneCanvas",     typeof(Canvas))]
[TemplatePart("PART_NodeCanvas",     typeof(Canvas))]
[TemplatePart("PART_LaneGutter",     typeof(Canvas))]
[TemplatePart("PART_BodyPanel",      typeof(Panel))]
[TemplatePart("PART_HScrollBar",     typeof(ScrollBar))]
[TemplatePart("PART_VScrollBar",     typeof(ScrollBar))]
public class LaneGraphControl : TemplatedControl
{
    private Canvas?    _headerCanvas;
    private Canvas?    _laneCanvas;
    private Canvas?    _nodeCanvas;
    private Canvas?    _laneGutter;
    private Panel?     _bodyPanel;
    public  ScrollBar? HScrollBar { get; private set; }
    public  ScrollBar? VScrollBar { get; private set; }

    private LaneGraphModel?                 _model;
    private readonly Dictionary<object, int>          _laneIndexByKey = new();
    private readonly Dictionary<LaneNode, Control> _nodePresenters = new();
    private readonly Dictionary<LaneNode, Border> _selectionBorders = new();
    private readonly List<Path>                            _edgePaths     = new();
    private readonly HashSet<Lane> _subscribedLanes = new();
    private readonly HashSet<LaneNode> _subscribedNodes = new();
    private CancellationTokenSource? _hScrollAnimationCts;
    private CancellationTokenSource? _vScrollAnimationCts;

    public event EventHandler<LaneGraphReloadDiagnosticsEventArgs>? ReloadDiagnostics;

    static LaneGraphControl()
    {
        ModelProperty.Changed.AddClassHandler<LaneGraphControl>((s,           e) => s.OnModelChanged(e));
        LaneHeightProperty.Changed.AddClassHandler<LaneGraphControl>((s,      _) => s.Reload());
        NodeHeightProperty.Changed.AddClassHandler<LaneGraphControl>((s,      _) => s.Reload());
        HeaderHeightProperty.Changed.AddClassHandler<LaneGraphControl>((s,    _) => s.Reload());
        ColumnAxisProperty.Changed.AddClassHandler<LaneGraphControl>((s,      _) => s.Reload());
        NodeTemplateProperty.Changed.AddClassHandler<LaneGraphControl>((s,    _) => s.Reload());
        LaneTemplateProperty.Changed.AddClassHandler<LaneGraphControl>((s,    _) => s.Reload());
        ColumnHeaderTemplateProperty.Changed.AddClassHandler<LaneGraphControl>((s, _) => s.Reload());
        LaneGutterWidthProperty.Changed.AddClassHandler<LaneGraphControl>((s,    _) => s.Reload());
        SelectedNodeProperty.Changed.AddClassHandler<LaneGraphControl>((s, e) => s.OnSelectedNodeChanged(e));
    }

    #region Properties

    public static readonly StyledProperty<LaneGraphModel?> ModelProperty =
        AvaloniaProperty.Register<LaneGraphControl, LaneGraphModel?>(nameof(Model));

    public LaneGraphModel? Model
    {
        get => GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    public static readonly StyledProperty<IColumnAxis?> ColumnAxisProperty =
        AvaloniaProperty.Register<LaneGraphControl, IColumnAxis?>(nameof(ColumnAxis));

    public IColumnAxis? ColumnAxis
    {
        get => GetValue(ColumnAxisProperty);
        set => SetValue(ColumnAxisProperty, value);
    }

    public static readonly StyledProperty<double> LaneHeightProperty =
        AvaloniaProperty.Register<LaneGraphControl, double>(nameof(LaneHeight), 32d);

    public double LaneHeight
    {
        get => GetValue(LaneHeightProperty);
        set => SetValue(LaneHeightProperty, value);
    }

    public static readonly StyledProperty<double> NodeHeightProperty =
        AvaloniaProperty.Register<LaneGraphControl, double>(nameof(NodeHeight), 22d);

    public double NodeHeight
    {
        get => GetValue(NodeHeightProperty);
        set => SetValue(NodeHeightProperty, value);
    }

    public static readonly StyledProperty<double> HeaderHeightProperty =
        AvaloniaProperty.Register<LaneGraphControl, double>(nameof(HeaderHeight), 44d);

    public double HeaderHeight
    {
        get => GetValue(HeaderHeightProperty);
        set => SetValue(HeaderHeightProperty, value);
    }

    public static readonly StyledProperty<IDataTemplate?> NodeTemplateProperty =
        AvaloniaProperty.Register<LaneGraphControl, IDataTemplate?>(nameof(NodeTemplate));

    public IDataTemplate? NodeTemplate
    {
        get => GetValue(NodeTemplateProperty);
        set => SetValue(NodeTemplateProperty, value);
    }

    public static readonly StyledProperty<IDataTemplate?> LaneTemplateProperty =
        AvaloniaProperty.Register<LaneGraphControl, IDataTemplate?>(nameof(LaneTemplate));

    public IDataTemplate? LaneTemplate
    {
        get => GetValue(LaneTemplateProperty);
        set => SetValue(LaneTemplateProperty, value);
    }

    public static readonly StyledProperty<IDataTemplate?> ColumnHeaderTemplateProperty =
        AvaloniaProperty.Register<LaneGraphControl, IDataTemplate?>(nameof(ColumnHeaderTemplate));

    public IDataTemplate? ColumnHeaderTemplate
    {
        get => GetValue(ColumnHeaderTemplateProperty);
        set => SetValue(ColumnHeaderTemplateProperty, value);
    }

    public static readonly StyledProperty<IBrush?> LaneAlternateBrushProperty =
        AvaloniaProperty.Register<LaneGraphControl, IBrush?>(nameof(LaneAlternateBrush));

    public IBrush? LaneAlternateBrush
    {
        get => GetValue(LaneAlternateBrushProperty);
        set => SetValue(LaneAlternateBrushProperty, value);
    }

    public static readonly StyledProperty<IBrush?> EdgeBrushProperty =
        AvaloniaProperty.Register<LaneGraphControl, IBrush?>(nameof(EdgeBrush), Brushes.Gray);

    public IBrush? EdgeBrush
    {
        get => GetValue(EdgeBrushProperty);
        set => SetValue(EdgeBrushProperty, value);
    }

    public static readonly StyledProperty<double> EdgeThicknessProperty =
        AvaloniaProperty.Register<LaneGraphControl, double>(nameof(EdgeThickness), 1.5d);

    public double EdgeThickness
    {
        get => GetValue(EdgeThicknessProperty);
        set => SetValue(EdgeThicknessProperty, value);
    }

    public static readonly StyledProperty<double> LaneGutterWidthProperty =
        AvaloniaProperty.Register<LaneGraphControl, double>(nameof(LaneGutterWidth), 180d);

    /// <summary>Width of the left-hand lane label gutter. Set to 0 to hide it.</summary>
    public double LaneGutterWidth
    {
        get => GetValue(LaneGutterWidthProperty);
        set => SetValue(LaneGutterWidthProperty, value);
    }

    public static readonly StyledProperty<IBrush?> LaneGutterBackgroundProperty =
        AvaloniaProperty.Register<LaneGraphControl, IBrush?>(nameof(LaneGutterBackground));

    public IBrush? LaneGutterBackground
    {
        get => GetValue(LaneGutterBackgroundProperty);
        set => SetValue(LaneGutterBackgroundProperty, value);
    }

    public static readonly StyledProperty<double> PanWheelStepProperty =
        AvaloniaProperty.Register<LaneGraphControl, double>(nameof(PanWheelStep), 30d);

    /// <summary>Pixels scrolled per wheel notch.</summary>
    public double PanWheelStep
    {
        get => GetValue(PanWheelStepProperty);
        set => SetValue(PanWheelStepProperty, value);
    }

    public static readonly StyledProperty<LaneNode?> SelectedNodeProperty =
        AvaloniaProperty.Register<LaneGraphControl, LaneNode?>(nameof(SelectedNode), defaultBindingMode: global::Avalonia.Data.BindingMode.TwoWay);

    public LaneNode? SelectedNode
    {
        get => GetValue(SelectedNodeProperty);
        set => SetValue(SelectedNodeProperty, value);
    }

    public static readonly StyledProperty<IBrush?> SelectedNodeBorderBrushProperty =
        AvaloniaProperty.Register<LaneGraphControl, IBrush?>(nameof(SelectedNodeBorderBrush), Brushes.DodgerBlue);

    public IBrush? SelectedNodeBorderBrush
    {
        get => GetValue(SelectedNodeBorderBrushProperty);
        set => SetValue(SelectedNodeBorderBrushProperty, value);
    }

    public static readonly StyledProperty<double> SelectedNodeBorderThicknessProperty =
        AvaloniaProperty.Register<LaneGraphControl, double>(nameof(SelectedNodeBorderThickness), 2d);

    public double SelectedNodeBorderThickness
    {
        get => GetValue(SelectedNodeBorderThicknessProperty);
        set => SetValue(SelectedNodeBorderThicknessProperty, value);
    }

    public static readonly StyledProperty<double> ZoomFactorProperty =
        AvaloniaProperty.Register<LaneGraphControl, double>(nameof(ZoomFactor), 1.2d);

    public double ZoomFactor
    {
        get => GetValue(ZoomFactorProperty);
        set => SetValue(ZoomFactorProperty, value);
    }

    public static readonly RoutedEvent<LaneNodePointerReleasedEventArgs> NodePointerReleasedEvent =
        RoutedEvent.Register<LaneGraphControl, LaneNodePointerReleasedEventArgs>(nameof(NodePointerReleased), RoutingStrategies.Bubble);

    public event EventHandler<LaneNodePointerReleasedEventArgs> NodePointerReleased
    {
        add => AddHandler(NodePointerReleasedEvent, value);
        remove => RemoveHandler(NodePointerReleasedEvent, value);
    }

    public static readonly RoutedEvent<LaneNodeContextRequestedEventArgs> NodeContextRequestedEvent =
        RoutedEvent.Register<LaneGraphControl, LaneNodeContextRequestedEventArgs>(nameof(NodeContextRequested), RoutingStrategies.Bubble);

    public event EventHandler<LaneNodeContextRequestedEventArgs> NodeContextRequested
    {
        add => AddHandler(NodeContextRequestedEvent, value);
        remove => RemoveHandler(NodeContextRequestedEvent, value);
    }

    #endregion

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        if (_bodyPanel is not null)
        {
            _bodyPanel.PointerPressed      -= OnBodyPointerPressed;
            _bodyPanel.PointerReleased     -= OnBodyPointerReleased;
            _bodyPanel.PointerMoved        -= OnBodyPointerMoved;
            _bodyPanel.PointerWheelChanged -= OnBodyPointerWheel;
        }

        _headerCanvas = e.NameScope.Find<Canvas>("PART_HeaderCanvas");
        _laneCanvas   = e.NameScope.Find<Canvas>("PART_LaneCanvas");
        _nodeCanvas   = e.NameScope.Find<Canvas>("PART_NodeCanvas");
        _laneGutter   = e.NameScope.Find<Canvas>("PART_LaneGutter");
        _bodyPanel    = e.NameScope.Find<Panel>("PART_BodyPanel");
        HScrollBar    = e.NameScope.Find<ScrollBar>("PART_HScrollBar");
        VScrollBar    = e.NameScope.Find<ScrollBar>("PART_VScrollBar");

        if (_bodyPanel is not null)
        {
            _bodyPanel.PointerPressed      += OnBodyPointerPressed;
            _bodyPanel.PointerReleased     += OnBodyPointerReleased;
            _bodyPanel.PointerMoved        += OnBodyPointerMoved;
            _bodyPanel.PointerWheelChanged += OnBodyPointerWheel;
        }

        Reload();
    }

    private void OnModelChanged(AvaloniaPropertyChangedEventArgs e)
    {
        if (e.OldValue is LaneGraphModel oldModel)
        {
            oldModel.Lanes.CollectionChanged -= OnCollectionChanged;
            oldModel.Nodes.CollectionChanged -= OnCollectionChanged;
            oldModel.Edges.CollectionChanged -= OnCollectionChanged;
            oldModel.PropertyChanged         -= OnModelPropertyChanged;
            UnsubscribeLanes();
            UnsubscribeNodes();
        }

        _model = e.NewValue as LaneGraphModel;

        if (_model is not null)
        {
            _model.Lanes.CollectionChanged += OnCollectionChanged;
            _model.Nodes.CollectionChanged += OnCollectionChanged;
            _model.Edges.CollectionChanged += OnCollectionChanged;
            _model.PropertyChanged         += OnModelPropertyChanged;
            SubscribeLanes(_model.Lanes);
            SubscribeNodes(_model.Nodes);

            // ColumnAxis on the model is a convenience; the bindable property wins if both set.
            if (ColumnAxis is null && _model.ColumnAxis is not null)
                ColumnAxis = _model.ColumnAxis;
        }

        Reload();
    }

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LaneGraphModel.ColumnAxis) && _model is not null && ColumnAxis is null)
            ColumnAxis = _model.ColumnAxis;
        Reload();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (ReferenceEquals(sender, _model?.Lanes))
        {
            if (e.OldItems is not null)
            {
                foreach (Lane lane in e.OldItems)
                {
                    UnsubscribeLane(lane);
                }
            }

            if (e.NewItems is not null)
            {
                foreach (Lane lane in e.NewItems)
                {
                    SubscribeLane(lane);
                }
            }
        }
        else if (ReferenceEquals(sender, _model?.Nodes))
        {
            if (e.OldItems is not null)
            {
                foreach (LaneNode node in e.OldItems)
                {
                    UnsubscribeNode(node);
                }
            }

            if (e.NewItems is not null)
            {
                foreach (LaneNode node in e.NewItems)
                {
                    SubscribeNode(node);
                }
            }
        }

        Reload();
    }

    public void Reload()
    {
        Stopwatch reloadWatch = Stopwatch.StartNew();
        if (_headerCanvas is null || _laneCanvas is null || _nodeCanvas is null) return;

        long stageStart = Stopwatch.GetTimestamp();
        _headerCanvas.Children.Clear();
        _laneCanvas.Children.Clear();
        _nodeCanvas.Children.Clear();
        _laneGutter?.Children.Clear();
        _nodePresenters.Clear();
        _selectionBorders.Clear();
        _edgePaths.Clear();
        _laneIndexByKey.Clear();
        long clearTicks = Stopwatch.GetTimestamp() - stageStart;

        var axis  = ColumnAxis;
        var model = _model;

        var width  = axis?.TotalWidth                         ?? 0;
        var height = (model?.Lanes.Count(lane => lane.IsVisible) ?? 0) * LaneHeight;

        _headerCanvas.Width = width;
        _headerCanvas.Height = HeaderHeight;
        _laneCanvas.Width    = width;
        _laneCanvas.Height   = height;
        _nodeCanvas.Width    = width;
        _nodeCanvas.Height   = height;

        if (_laneGutter is not null)
        {
            _laneGutter.Width  = LaneGutterWidth;
            _laneGutter.Height = height;
        }

        if (model is null || axis is null) return;

        stageStart = Stopwatch.GetTimestamp();
        BuildLaneIndex(model);
        long laneIndexTicks = Stopwatch.GetTimestamp() - stageStart;
        stageStart = Stopwatch.GetTimestamp();
        RenderHeader(axis);
        long headerTicks = Stopwatch.GetTimestamp() - stageStart;
        stageStart = Stopwatch.GetTimestamp();
        RenderLaneBackgrounds(model, width);
        long backgroundTicks = Stopwatch.GetTimestamp() - stageStart;
        stageStart = Stopwatch.GetTimestamp();
        RenderLaneGutter(model);
        long gutterTicks = Stopwatch.GetTimestamp() - stageStart;
        stageStart = Stopwatch.GetTimestamp();
        RenderEdges(model, axis);
        long edgeTicks = Stopwatch.GetTimestamp() - stageStart;
        stageStart = Stopwatch.GetTimestamp();
        RenderNodes(model, axis);
        long nodeTicks = Stopwatch.GetTimestamp() - stageStart;
        reloadWatch.Stop();
        ReloadDiagnostics?.Invoke(this, new LaneGraphReloadDiagnosticsEventArgs(
            model.Lanes.Count,
            model.Nodes.Count,
            model.Edges.Count,
            axis.ColumnCount,
            _laneIndexByKey.Count,
            _headerCanvas.Children.Count,
            _laneCanvas.Children.Count,
            _laneGutter?.Children.Count ?? 0,
            _nodeCanvas.Children.Count,
            _nodePresenters.Count,
            _edgePaths.Count,
            TicksToMilliseconds(clearTicks),
            TicksToMilliseconds(laneIndexTicks),
            TicksToMilliseconds(headerTicks),
            TicksToMilliseconds(backgroundTicks),
            TicksToMilliseconds(gutterTicks),
            TicksToMilliseconds(edgeTicks),
            TicksToMilliseconds(nodeTicks),
            reloadWatch.Elapsed.TotalMilliseconds));
        LaneGraphDiagnostics.Information(
            "LaneGraphReload Control={ControlName} Lanes={LaneCount} VisibleLanes={VisibleLaneCount} Nodes={NodeCount} Edges={EdgeCount} Columns={ColumnCount} HeaderVisuals={HeaderVisualCount} LaneBackgroundVisuals={LaneBackgroundVisualCount} LaneGutterVisuals={LaneGutterVisualCount} NodeCanvasVisuals={NodeCanvasVisualCount} NodePresenters={NodePresenterCount} EdgePaths={EdgePathCount} ClearMs={ClearMs:F1} LaneIndexMs={LaneIndexMs:F1} HeaderMs={HeaderMs:F1} BackgroundMs={BackgroundMs:F1} GutterMs={GutterMs:F1} EdgeMs={EdgeMs:F1} NodeMs={NodeMs:F1} TotalMs={TotalMs:F1}",
            Name ?? string.Empty,
            model.Lanes.Count,
            _laneIndexByKey.Count,
            model.Nodes.Count,
            model.Edges.Count,
            axis.ColumnCount,
            _headerCanvas.Children.Count,
            _laneCanvas.Children.Count,
            _laneGutter?.Children.Count ?? 0,
            _nodeCanvas.Children.Count,
            _nodePresenters.Count,
            _edgePaths.Count,
            TicksToMilliseconds(clearTicks),
            TicksToMilliseconds(laneIndexTicks),
            TicksToMilliseconds(headerTicks),
            TicksToMilliseconds(backgroundTicks),
            TicksToMilliseconds(gutterTicks),
            TicksToMilliseconds(edgeTicks),
            TicksToMilliseconds(nodeTicks),
            reloadWatch.Elapsed.TotalMilliseconds);
    }

    private void BuildLaneIndex(LaneGraphModel model)
    {
        var visibleIndex = 0;
        for (var i = 0; i < model.Lanes.Count; i++)
        {
            if (!model.Lanes[i].IsVisible) continue;
            _laneIndexByKey[model.Lanes[i].Key] = visibleIndex;
            visibleIndex++;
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
            lane.PropertyChanged += OnLanePropertyChanged;
        }
    }

    private void UnsubscribeLane(Lane lane)
    {
        if (_subscribedLanes.Remove(lane))
        {
            lane.PropertyChanged -= OnLanePropertyChanged;
        }
    }

    private void UnsubscribeLanes()
    {
        foreach (Lane lane in _subscribedLanes)
        {
            lane.PropertyChanged -= OnLanePropertyChanged;
        }

        _subscribedLanes.Clear();
    }

    private void OnLanePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Lane.IsVisible) || e.PropertyName == nameof(Lane.Content))
        {
            Reload();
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
            node.PropertyChanged += OnNodePropertyChanged;
        }
    }

    private void UnsubscribeNode(LaneNode node)
    {
        if (_subscribedNodes.Remove(node))
        {
            node.PropertyChanged -= OnNodePropertyChanged;
        }
    }

    private void UnsubscribeNodes()
    {
        foreach (LaneNode node in _subscribedNodes)
        {
            node.PropertyChanged -= OnNodePropertyChanged;
        }

        _subscribedNodes.Clear();
    }

    private void OnNodePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LaneNode.IsVisible)
            || e.PropertyName == nameof(LaneNode.LaneKey)
            || e.PropertyName == nameof(LaneNode.FirstColumn)
            || e.PropertyName == nameof(LaneNode.ColumnSpan)
            || e.PropertyName == nameof(LaneNode.Content))
        {
            Reload();
        }
    }

    private void RenderHeader(IColumnAxis axis)
    {
        if (_headerCanvas is null) return;

        var tiers      = axis.Headers.Count == 0 ? 1 : axis.Headers.Max(h => h.Tier) + 1;
        var tierHeight = HeaderHeight / tiers;

        foreach (var span in axis.Headers)
        {
            var left  = axis.GetStart(span.FirstColumn);
            var right = axis.GetStart(span.FirstColumn + span.Span - 1) + axis.GetWidth(span.FirstColumn + span.Span - 1);
            var w     = right - left;

            Control content;
            if (ColumnHeaderTemplate is { } template && template.Build(span.Label) is { } built)
            {
                built.DataContext = span.Label;
                content           = built;
            }
            else
            {
                content = new TextBlock
                {
                    Text                = span.Label?.ToString() ?? string.Empty,
                    TextAlignment       = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment   = VerticalAlignment.Center,
                };
            }

            var cell = new Border
            {
                Width               = w,
                Height              = tierHeight,
                BorderBrush         = Brushes.LightGray,
                BorderThickness     = new Thickness(0, 0, 1, 1),
                Child               = content,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };

            Canvas.SetLeft(cell, left);
            Canvas.SetTop(cell, span.Tier * tierHeight);
            _headerCanvas.Children.Add(cell);
        }
    }

    private void RenderLaneGutter(LaneGraphModel model)
    {
        if (_laneGutter is null || LaneGutterWidth <= 0) return;

        var visibleIndex = 0;
        for (var i = 0; i < model.Lanes.Count; i++)
        {
            var lane = model.Lanes[i];
            if (!lane.IsVisible) continue;

            var top = visibleIndex * LaneHeight;

            if ((visibleIndex & 1) == 1 && LaneAlternateBrush is not null)
            {
                var stripe = new Border
                {
                    Width      = LaneGutterWidth,
                    Height     = LaneHeight,
                    Background = LaneAlternateBrush,
                };
                Canvas.SetLeft(stripe, 0);
                Canvas.SetTop(stripe, top);
                _laneGutter.Children.Add(stripe);
            }

            Control content;
            if (LaneTemplate is { } template && template.Build(lane.Content ?? lane) is { } built)
            {
                built.DataContext = lane.Content ?? lane;
                content           = built;
            }
            else
            {
                var label = lane.Content?.ToString() ?? lane.Key.ToString() ?? string.Empty;
                content = new TextBlock
                {
                    Text                = label,
                    TextTrimming        = TextTrimming.CharacterEllipsis,
                    VerticalAlignment   = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Margin              = new Thickness(8, 0, 8, 0),
                };
                ToolTip.SetTip(content, label);
            }

            // Wrap the label so it never overflows the gutter — Clip handles long text deterministically
            var host = new Border
            {
                Width                = LaneGutterWidth,
                Height               = LaneHeight,
                Padding              = new Thickness(0),
                ClipToBounds         = true,
                BorderBrush          = Brushes.Transparent,
                BorderThickness      = new Thickness(0, 0, 1, 1),
                Child                = content,
            };
            Canvas.SetLeft(host, 0);
            Canvas.SetTop(host, top);
            _laneGutter.Children.Add(host);
            visibleIndex++;
        }
    }

    private void RenderLaneBackgrounds(LaneGraphModel model, double totalWidth)
    {
        if (_laneCanvas is null) return;

        var visibleIndex = 0;
        for (var i = 0; i < model.Lanes.Count; i++)
        {
            if (!model.Lanes[i].IsVisible) continue;

            // Optional row striping
            if ((visibleIndex & 1) == 1 && LaneAlternateBrush is not null)
            {
                var stripe = new Border
                {
                    Width      = totalWidth,
                    Height     = LaneHeight,
                    Background = LaneAlternateBrush,
                };
                Canvas.SetLeft(stripe, 0);
                Canvas.SetTop(stripe, visibleIndex * LaneHeight);
                _laneCanvas.Children.Add(stripe);
            }

            visibleIndex++;
        }
    }

    private void RenderNodes(LaneGraphModel model, IColumnAxis axis)
    {
        if (_nodeCanvas is null) return;

        foreach (var node in model.Nodes)
        {
            if (!node.IsVisible) continue;
            if (!_laneIndexByKey.TryGetValue(node.LaneKey, out var laneIdx)) continue;
            if (node.FirstColumn < 0 || node.FirstColumn >= axis.ColumnCount) continue;

            var firstCol = node.FirstColumn;
            var lastCol  = Math.Min(node.LastColumn, axis.ColumnCount - 1);
            var left     = axis.GetStart(firstCol);
            var right    = axis.GetStart(lastCol) + axis.GetWidth(lastCol);
            var width    = Math.Max(8, right - left);

            var presenter = new ContentPresenter
            {
                Content         = node.Content ?? node,
                ContentTemplate = NodeTemplate,
                Width           = width,
                Height          = NodeHeight,
                DataContext     = node.Content ?? node,
                IsHitTestVisible = false,
                ZIndex          = 0,
            };

            var isSelected = ReferenceEquals(node, SelectedNode);
            var selectionBorder = new Border
            {
                Width           = width,
                Height          = NodeHeight,
                Background      = Brushes.Transparent,
                BorderBrush     = isSelected ? SelectedNodeBorderBrush : Brushes.Transparent,
                BorderThickness = new Thickness(isSelected ? SelectedNodeBorderThickness : 0d),
                ClipToBounds    = false,
                IsHitTestVisible = false,
                ZIndex          = 1,
            };

            var contentHost = new Grid
            {
                Width           = width,
                Height          = NodeHeight,
                IsHitTestVisible = false,
            };
            contentHost.Children.Add(presenter);
            contentHost.Children.Add(selectionBorder);

            var host = new Border
            {
                Width           = width,
                Height          = NodeHeight,
                Background      = Brushes.Transparent,
                Child           = contentHost,
                DataContext     = node.Content ?? node,
                Tag             = node,
            };
            host.ContextRequested += OnNodeHostContextRequested;
            host.PointerReleased += OnNodeHostPointerReleased;

            Canvas.SetLeft(host, left);
            Canvas.SetTop(host, laneIdx * LaneHeight + (LaneHeight - NodeHeight) / 2d);
            _nodeCanvas.Children.Add(host);
            _nodePresenters[node] = host;
            _selectionBorders[node] = selectionBorder;
        }
    }

    private void OnSelectedNodeChanged(AvaloniaPropertyChangedEventArgs e)
    {
        var watch = Stopwatch.StartNew();
        var oldNode = e.OldValue as LaneNode;
        var newNode = e.NewValue as LaneNode;
        UpdateSelectionBorder(oldNode, isSelected: false);
        UpdateSelectionBorder(newNode, isSelected: true);
        watch.Stop();

        LaneGraphDiagnostics.Information(
            "LaneGraphSelection Control={ControlName} OldNodeKnown={OldNodeKnown} NewNodeKnown={NewNodeKnown} TotalNodes={NodeCount} UpdatedBorders={UpdatedBorderCount} ElapsedMs={ElapsedMs:F3}",
            Name ?? string.Empty,
            oldNode != null && _selectionBorders.ContainsKey(oldNode),
            newNode != null && _selectionBorders.ContainsKey(newNode),
            _model?.Nodes.Count ?? 0,
            (oldNode != null ? 1 : 0) + (newNode != null && !ReferenceEquals(oldNode, newNode) ? 1 : 0),
            watch.Elapsed.TotalMilliseconds);
    }

    private void UpdateSelectionBorder(LaneNode? node, bool isSelected)
    {
        if (node == null || !_selectionBorders.TryGetValue(node, out Border? border))
        {
            return;
        }

        border.BorderBrush = isSelected ? SelectedNodeBorderBrush : Brushes.Transparent;
        border.BorderThickness = new Thickness(isSelected ? SelectedNodeBorderThickness : 0d);
    }

    private void OnNodeHostPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (sender is not Control { Tag: LaneNode node }) return;

        SelectedNode = node;
        RaiseEvent(new LaneNodePointerReleasedEventArgs(NodePointerReleasedEvent, node, e));
    }

    private void OnNodeHostContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control host || host.Tag is not LaneNode node) return;

        SelectedNode = node;
        var args = new LaneNodeContextRequestedEventArgs(NodeContextRequestedEvent, node, e);
        RaiseEvent(args);

        if (args.ContextMenu is not null)
        {
            args.ContextMenu.Open(host);
            e.Handled = true;
        }
    }

    private void RenderEdges(LaneGraphModel model, IColumnAxis axis)
    {
        if (_nodeCanvas is null) return;

        foreach (var edge in model.Edges)
        {
            if (!edge.From.IsVisible || !edge.To.IsVisible) continue;
            if (!_laneIndexByKey.TryGetValue(edge.From.LaneKey, out var fromLane)) continue;
            if (!_laneIndexByKey.TryGetValue(edge.To.LaneKey,   out var toLane))   continue;
            if (axis.ColumnCount == 0) continue;

            var fromX = axis.GetCenter(Math.Clamp(edge.From.LastColumn, 0, axis.ColumnCount - 1));
            var fromY = fromLane * LaneHeight + LaneHeight / 2d;
            var toX = axis.GetCenter(Math.Clamp(edge.To.FirstColumn, 0, axis.ColumnCount - 1));
            var toY = toLane * LaneHeight + LaneHeight / 2d;

      var geom = BuildOrthogonalEdge(fromX, fromY, toX, toY);

            IBrush? edgeBrush = edge.Brush ?? EdgeBrush;
            var path = new Path
            {
                Data            = geom,
                Stroke          = edgeBrush,
                StrokeThickness = edge.Thickness ?? EdgeThickness,
                Fill            = edgeBrush,
                Opacity         = edge.Opacity ?? 1d,
            };
            _nodeCanvas.Children.Add(path);
            _edgePaths.Add(path);
        }
    }

    #region Pan / wheel

    private bool   _isPanning;
    private Point? _panBasePoint;

    private void OnBodyPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var props = e.GetCurrentPoint(this).Properties;
        if (props.IsMiddleButtonPressed)
        {
            _panBasePoint = e.GetPosition(this);
            _isPanning    = true;
            Cursor        = new Cursor(StandardCursorType.SizeAll);
            e.Pointer.Capture(_bodyPanel);
            e.Handled = true;
        }
    }

    private void OnBodyPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_isPanning || _panBasePoint is null) return;

        var now   = e.GetPosition(this);
        var delta = now - _panBasePoint.Value;

        ApplyScrollDelta(-delta.X, -delta.Y);
        _panBasePoint = now;
        e.Handled     = true;
    }

    private void OnBodyPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_isPanning) return;
        var props = e.GetCurrentPoint(this).Properties;
        if (!props.IsMiddleButtonPressed)
        {
            _isPanning    = false;
            _panBasePoint = null;
            Cursor        = null;
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }

    private void OnBodyPointerWheel(object? sender, PointerWheelEventArgs e)
    {
        // Shift+wheel scrolls horizontally; ctrl is reserved for future zoom.
        var horizontal = (e.KeyModifiers & KeyModifiers.Shift) == KeyModifiers.Shift;

        if (horizontal || e.Delta.X != 0)
        {
            var dx = (e.Delta.X != 0 ? e.Delta.X : e.Delta.Y) * PanWheelStep;
            ApplyScrollDelta(-dx, 0);
            e.Handled = true;
        }
        else if (e.Delta.Y != 0)
        {
            ApplyScrollDelta(0, -e.Delta.Y * PanWheelStep);
            e.Handled = true;
        }
    }

    private void ApplyScrollDelta(double dx, double dy)
    {
        if (HScrollBar is not null && Math.Abs(dx) > 0)
        {
            CancelScrollAnimation(ref _hScrollAnimationCts);
            HScrollBar.SetCurrentValue(RangeBase.ValueProperty, HScrollBar.Value + dx);
        }

        if (VScrollBar is not null && Math.Abs(dy) > 0)
        {
            CancelScrollAnimation(ref _vScrollAnimationCts);
            VScrollBar.SetCurrentValue(RangeBase.ValueProperty, VScrollBar.Value + dy);
        }
    }

    private static void CancelScrollAnimation(ref CancellationTokenSource? cts)
    {
        if (cts is null)
        {
            return;
        }

        cts.Cancel();
        cts.Dispose();
        cts = null;
    }

    #endregion

    public void ZoomIn() => Zoom(ZoomFactor);

    public void ZoomOut() => Zoom(1d / ZoomFactor);

    public void Zoom(double factor)
    {
        if (ColumnAxis is not IScalableColumnAxis scalableAxis || factor <= 0d)
        {
            return;
        }

        var oldWidth = scalableAxis.ColumnWidth;
        if (oldWidth <= 0d)
        {
            return;
        }

        var centerRatio = 0d;
        if (HScrollBar is not null && oldWidth > 0d)
        {
            centerRatio = (HScrollBar.Value + HScrollBar.ViewportSize / 2d) / oldWidth;
        }

        scalableAxis.ColumnWidth *= factor;
        Reload();

        if (HScrollBar is not null)
        {
            var targetCenter = centerRatio * scalableAxis.ColumnWidth;
            var target = Math.Clamp(targetCenter - HScrollBar.ViewportSize / 2d, 0d, HScrollBar.Maximum);
            HScrollBar.SetCurrentValue(RangeBase.ValueProperty, target);
        }
    }

    public void BringNodeIntoView(LaneNode node)
    {
        if (!_nodePresenters.ContainsKey(node) || ColumnAxis is null || _model is null)
        {
            return;
        }

        if (!_laneIndexByKey.TryGetValue(node.LaneKey, out var laneIndex))
        {
            return;
        }

        var watch = Stopwatch.StartNew();
        AnimateScrollTo(HScrollBar, ColumnAxis.GetCenter(node.FirstColumn));
        AnimateScrollTo(VScrollBar, laneIndex * LaneHeight + LaneHeight / 2d);
        LaneGraphDiagnostics.Information(
            "LaneGraphBringIntoView Control={ControlName} NodeKnown={NodeKnown} LaneIndex={LaneIndex} Column={Column} HMaximum={HMaximum:F1} VMaximum={VMaximum:F1} ElapsedMs={ElapsedMs:F3}",
            Name ?? string.Empty,
            true,
            laneIndex,
            node.FirstColumn,
            HScrollBar?.Maximum ?? 0d,
            VScrollBar?.Maximum ?? 0d,
            watch.Elapsed.TotalMilliseconds);
    }

    private void AnimateScrollTo(ScrollBar? scrollBar, double center)
    {
        if (scrollBar is null)
        {
            return;
        }

        var target = Math.Clamp(center - scrollBar.ViewportSize / 2d, 0d, scrollBar.Maximum);
        var start = scrollBar.Value;
        if (Math.Abs(target - start) < 0.5d)
        {
            if (scrollBar == HScrollBar)
            {
                CancelScrollAnimation(ref _hScrollAnimationCts);
            }
            else if (scrollBar == VScrollBar)
            {
                CancelScrollAnimation(ref _vScrollAnimationCts);
            }

            scrollBar.SetCurrentValue(RangeBase.ValueProperty, target);
            return;
        }

        var cts = new CancellationTokenSource();
        if (scrollBar == HScrollBar)
        {
            CancelScrollAnimation(ref _hScrollAnimationCts);
            _hScrollAnimationCts = cts;
        }
        else if (scrollBar == VScrollBar)
        {
            CancelScrollAnimation(ref _vScrollAnimationCts);
            _vScrollAnimationCts = cts;
        }

        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(800),
            Easing = new QuarticEaseInOut(),
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0d),
                    Setters =
                    {
                        new Setter
                        {
                            Property = RangeBase.ValueProperty,
                            Value = start,
                        },
                    },
                },
                new KeyFrame
                {
                    Cue = new Cue(1d),
                    Setters =
                    {
                        new Setter
                        {
                            Property = RangeBase.ValueProperty,
                            Value = target,
                        },
                    },
                },
            },
        };

        _ = animation.RunAsync(scrollBar, cts.Token);
    }

    private static double TicksToMilliseconds(long ticks) => ticks * 1000d / Stopwatch.Frequency;

    private static Geometry BuildOrthogonalEdge(double x0, double y0, double x1, double y1)
    {
        // Direction-aware orthogonal elbow with arrowhead at the destination edge.
        // dir = +1 when the destination is to the right of the source, -1 when to the left.
        var sg  = new StreamGeometry();
        using var ctx = sg.Open();

        const double arrow     = 5d;
        const double laneInset = 6d;

        var dir = x1 >= x0 ? 1d : -1d;

        // Stop the line short of the destination edge so the arrowhead has room
        // and the trunk never visually enters the node.
        var lineEndX = x1 - dir * arrow;

        if (Math.Abs(y1 - y0) < 0.5)
        {
            ctx.BeginFigure(new Point(x0, y0), false);
            ctx.LineTo(new Point(lineEndX, y1));
            ctx.EndFigure(false);
        }
        else
        {
            // Elbow midX: stay laneInset away from the destination on its source-facing side,
            // and at least laneInset away from the source so we don't sit on top of it.
            var midX = x1 - dir * laneInset;
            if (dir > 0 && midX <= x0 + laneInset) midX = x0 + laneInset;
            if (dir < 0 && midX >= x0 - laneInset) midX = x0 - laneInset;

            ctx.BeginFigure(new Point(x0, y0), false);
            ctx.LineTo(new Point(midX, y0));
            ctx.LineTo(new Point(midX, y1));
            ctx.LineTo(new Point(lineEndX, y1));
            ctx.EndFigure(false);
        }

        // Arrowhead pointing into the destination perimeter.
        ctx.BeginFigure(new Point(x1, y1), true);
        ctx.LineTo(new Point(lineEndX, y1 - arrow / 1.4));
        ctx.LineTo(new Point(lineEndX, y1 + arrow / 1.4));
        ctx.EndFigure(true);

        return sg;
    }
}

public sealed class LaneGraphReloadDiagnosticsEventArgs : EventArgs
{
    public LaneGraphReloadDiagnosticsEventArgs(
        int modelLaneCount,
        int modelNodeCount,
        int modelEdgeCount,
        int columnCount,
        int visibleLaneCount,
        int headerVisualCount,
        int laneBackgroundVisualCount,
        int laneGutterVisualCount,
        int nodeCanvasVisualCount,
        int nodePresenterCount,
        int edgePathCount,
        double clearMilliseconds,
        double laneIndexMilliseconds,
        double headerMilliseconds,
        double backgroundMilliseconds,
        double gutterMilliseconds,
        double edgeMilliseconds,
        double nodeMilliseconds,
        double totalMilliseconds)
    {
        ModelLaneCount = modelLaneCount;
        ModelNodeCount = modelNodeCount;
        ModelEdgeCount = modelEdgeCount;
        ColumnCount = columnCount;
        VisibleLaneCount = visibleLaneCount;
        HeaderVisualCount = headerVisualCount;
        LaneBackgroundVisualCount = laneBackgroundVisualCount;
        LaneGutterVisualCount = laneGutterVisualCount;
        NodeCanvasVisualCount = nodeCanvasVisualCount;
        NodePresenterCount = nodePresenterCount;
        EdgePathCount = edgePathCount;
        ClearMilliseconds = clearMilliseconds;
        LaneIndexMilliseconds = laneIndexMilliseconds;
        HeaderMilliseconds = headerMilliseconds;
        BackgroundMilliseconds = backgroundMilliseconds;
        GutterMilliseconds = gutterMilliseconds;
        EdgeMilliseconds = edgeMilliseconds;
        NodeMilliseconds = nodeMilliseconds;
        TotalMilliseconds = totalMilliseconds;
    }

    public int ModelLaneCount { get; }
    public int ModelNodeCount { get; }
    public int ModelEdgeCount { get; }
    public int ColumnCount { get; }
    public int VisibleLaneCount { get; }
    public int HeaderVisualCount { get; }
    public int LaneBackgroundVisualCount { get; }
    public int LaneGutterVisualCount { get; }
    public int NodeCanvasVisualCount { get; }
    public int NodePresenterCount { get; }
    public int EdgePathCount { get; }
    public double ClearMilliseconds { get; }
    public double LaneIndexMilliseconds { get; }
    public double HeaderMilliseconds { get; }
    public double BackgroundMilliseconds { get; }
    public double GutterMilliseconds { get; }
    public double EdgeMilliseconds { get; }
    public double NodeMilliseconds { get; }
    public double TotalMilliseconds { get; }
}
