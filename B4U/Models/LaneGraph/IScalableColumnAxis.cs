namespace B4U.Models.LaneGraph;

/// <summary>
/// Defines an axis whose columns can be scaled by the UI.
/// </summary>
public interface IScalableColumnAxis : IColumnAxis
{
    double ColumnWidth { get; set; }
}
