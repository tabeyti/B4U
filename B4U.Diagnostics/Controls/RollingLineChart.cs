using System.Collections;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace B4U.Diagnostics.Controls;

/// <summary>
/// Lightweight rolling line chart for diagnostics samples.
/// </summary>
public sealed class RollingLineChart : Control
{
    public static readonly StyledProperty<IEnumerable?> ValuesProperty =
        AvaloniaProperty.Register<RollingLineChart, IEnumerable?>(nameof(Values));

    private INotifyCollectionChanged? _observedCollection;

    static RollingLineChart()
    {
        ValuesProperty.Changed.AddClassHandler<RollingLineChart>((chart, args) => chart.OnValuesChanged(args));
        AffectsRender<RollingLineChart>(ValuesProperty);
    }

    public IEnumerable? Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        Rect bounds = Bounds;
        context.FillRectangle(new SolidColorBrush(Color.Parse("#15171A")), bounds);

        List<double> values = ReadValues();
        if (values.Count < 2 || bounds.Width <= 2 || bounds.Height <= 2)
        {
            return;
        }

        double min = values[0];
        double max = values[0];
        for (int i = 1; i < values.Count; i++)
        {
            double value = values[i];
            if (value < min)
            {
                min = value;
            }

            if (value > max)
            {
                max = value;
            }
        }

        double range = Math.Max(max - min, 1);
        double width = Math.Max(bounds.Width - 2, 1);
        double height = Math.Max(bounds.Height - 2, 1);
        double xStep = width / (values.Count - 1);

        StreamGeometry geometry = new();
        using (StreamGeometryContext geometryContext = geometry.Open())
        {
            for (int i = 0; i < values.Count; i++)
            {
                double x = 1 + (i * xStep);
                double normalized = (values[i] - min) / range;
                double y = 1 + height - (normalized * height);
                Point point = new(x, y);
                if (i == 0)
                {
                    geometryContext.BeginFigure(point, isFilled: false);
                }
                else
                {
                    geometryContext.LineTo(point);
                }
            }
        }

        Pen gridPen = new(new SolidColorBrush(Color.Parse("#2A2D33")), 1);
        context.DrawLine(gridPen, new Point(0, bounds.Height / 2), new Point(bounds.Width, bounds.Height / 2));
        Pen linePen = new(new SolidColorBrush(Color.Parse("#58A6FF")), 1.5);
        context.DrawGeometry(null, linePen, geometry);
    }

    private void OnValuesChanged(AvaloniaPropertyChangedEventArgs args)
    {
        if (_observedCollection is not null)
        {
            _observedCollection.CollectionChanged -= OnObservedCollectionChanged;
        }

        _observedCollection = args.NewValue as INotifyCollectionChanged;
        if (_observedCollection is not null)
        {
            _observedCollection.CollectionChanged += OnObservedCollectionChanged;
        }

        InvalidateVisual();
    }

    private void OnObservedCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_observedCollection is not null)
        {
            _observedCollection.CollectionChanged -= OnObservedCollectionChanged;
            _observedCollection = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private List<double> ReadValues()
    {
        IEnumerable? values = Values;
        if (values is null)
        {
            return [];
        }

        List<double> result = [];
        foreach (object? item in values)
        {
            if (item is double value && !double.IsNaN(value) && !double.IsInfinity(value))
            {
                result.Add(value);
            }
        }

        return result;
    }
}
