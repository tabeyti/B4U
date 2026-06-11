namespace B4U.LaneGrapher.LaneGraph;

public interface IScalableColumnAxis : IColumnAxis
{
    double ColumnWidth { get; set; }
    double MinColumnWidth { get; }
    double MaxColumnWidth { get; }
}
