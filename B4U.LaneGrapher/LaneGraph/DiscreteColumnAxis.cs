using System;
using System.Collections.Generic;

namespace B4U.LaneGrapher.LaneGraph;

/// <summary>
/// Uniform-width axis where each column is a single arbitrary token. Use for things like
/// Perforce CL numbers, build numbers, sprint indices — anything where the consumer
/// already knows the order and just needs cells laid out left-to-right.
/// </summary>
public sealed class DiscreteColumnAxis<T> : IScalableColumnAxis where T : notnull
{
    private readonly IReadOnlyList<T>             _values;
    private readonly Dictionary<T, int>           _index;
    private readonly List<ColumnHeaderSpan>       _headers;
    private          double                       _columnWidth;

    public DiscreteColumnAxis(
        IReadOnlyList<T> values,
        double columnWidth = 32d,
        Func<T, object?>? labelSelector = null,
        double minColumnWidth = 16d,
        double maxColumnWidth = 240d)
    {
        _values      = values;
        _columnWidth = columnWidth;
        MinColumnWidth = minColumnWidth;
        MaxColumnWidth = maxColumnWidth;

        _index = new Dictionary<T, int>(values.Count);
        for (var i = 0; i < values.Count; i++)
            _index[values[i]] = i;

        _headers = new List<ColumnHeaderSpan>(values.Count);
        for (var i = 0; i < values.Count; i++)
            _headers.Add(new ColumnHeaderSpan(i, 1, labelSelector?.Invoke(values[i]) ?? values[i], 0));
    }

    public IReadOnlyList<T> Values => _values;

    public double ColumnWidth
    {
        get => _columnWidth;
        set => _columnWidth = Math.Clamp(value, MinColumnWidth, MaxColumnWidth);
    }

    public double MinColumnWidth { get; }
    public double MaxColumnWidth { get; }

    public int    ColumnCount => _values.Count;
    public double TotalWidth  => _values.Count * _columnWidth;

    public IReadOnlyList<ColumnHeaderSpan> Headers => _headers;

    public double GetCenter(int columnIndex) => columnIndex * _columnWidth + _columnWidth / 2d;
    public double GetStart(int columnIndex)  => columnIndex * _columnWidth;
    public double GetWidth(int columnIndex)  => _columnWidth;

    public int HitTest(double pixelX)
    {
        if (_values.Count == 0) return -1;
        var i = (int)Math.Floor(pixelX / _columnWidth);
        if (i < 0) return 0;
        if (i >= _values.Count) return _values.Count - 1;
        return i;
    }

    public bool TryGetIndex(T value, out int index) => _index.TryGetValue(value, out index);
}
