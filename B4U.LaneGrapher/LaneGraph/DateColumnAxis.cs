using System;
using System.Collections.Generic;

namespace B4U.LaneGrapher.LaneGraph;

/// <summary>
/// Uniform-day axis spanning <see cref="StartDate"/>..<see cref="EndDate"/> inclusive,
/// with two header tiers (top tier groups by month or year depending on day width).
/// Each column == one day; <see cref="DayWidth"/> controls horizontal density.
/// </summary>
public sealed class DateColumnAxis : IColumnAxis
{
    private readonly List<ColumnHeaderSpan> _headers;

    public DateColumnAxis(DateOnly startDate, DateOnly endDate, double dayWidth)
    {
        StartDate = startDate;
        EndDate   = endDate;
        DayWidth  = dayWidth;
        _headers  = BuildHeaders(startDate, endDate);
    }

    public DateOnly StartDate { get; }
    public DateOnly EndDate   { get; }
    public double   DayWidth  { get; }

    public int    ColumnCount => Math.Max(0, EndDate.DayNumber - StartDate.DayNumber + 1);
    public double TotalWidth  => ColumnCount * DayWidth;

    public IReadOnlyList<ColumnHeaderSpan> Headers => _headers;

    public double GetCenter(int columnIndex) => columnIndex * DayWidth + DayWidth / 2d;
    public double GetStart(int columnIndex)  => columnIndex * DayWidth;
    public double GetWidth(int columnIndex)  => DayWidth;

    public int HitTest(double pixelX)
    {
        if (ColumnCount == 0) return -1;
        var i = (int)Math.Floor(pixelX / DayWidth);
        if (i < 0) return 0;
        if (i >= ColumnCount) return ColumnCount - 1;
        return i;
    }

    public DateOnly GetDate(int columnIndex) => StartDate.AddDays(columnIndex);

    public bool TryGetIndex(DateOnly date, out int index)
    {
        index = date.DayNumber - StartDate.DayNumber;
        if (index < 0 || index >= ColumnCount) { index = -1; return false; }
        return true;
    }

    private static List<ColumnHeaderSpan> BuildHeaders(DateOnly start, DateOnly end)
    {
        var spans = new List<ColumnHeaderSpan>();
        if (end < start) return spans;

        // tier 1 (top): month label, spans the days within that month inside the range
        var cursor       = start;
        var firstDayIdx  = 0;
        while (cursor <= end)
        {
            var monthStart = cursor;
            var nextMonth  = new DateOnly(monthStart.Year, monthStart.Month, 1).AddMonths(1);
            var monthEnd   = nextMonth.AddDays(-1);
            if (monthEnd > end) monthEnd = end;

            var span  = monthEnd.DayNumber - monthStart.DayNumber + 1;
            var label = $"{monthStart.Year}-{monthStart.Month:00}";
            spans.Add(new ColumnHeaderSpan(firstDayIdx, span, label, Tier: 0));

            firstDayIdx += span;
            cursor       = monthEnd.AddDays(1);
        }

        // tier 2 (bottom): one cell per day, day-of-month
        for (var i = 0; i < end.DayNumber - start.DayNumber + 1; i++)
        {
            var d = start.AddDays(i);
            spans.Add(new ColumnHeaderSpan(i, 1, d.Day, Tier: 1));
        }

        return spans;
    }
}
