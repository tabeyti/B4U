using System.Collections.Generic;

namespace B4U.Models.LaneGraph;

/// <summary>
/// Maps an opaque column key to a horizontal pixel position on the body canvas.
/// </summary>
public interface IColumnAxis
{
    int ColumnCount { get; }

    double TotalWidth { get; }

    /// <summary>
    /// Gets the pixel offset from the left of the body for the center of the column.
    /// </summary>
    double GetCenter(int columnIndex);

    /// <summary>
    /// Gets the pixel offset from the left of the body for the start edge of the column.
    /// </summary>
    double GetStart(int columnIndex);

    /// <summary>
    /// Gets the pixel width of the column.
    /// </summary>
    double GetWidth(int columnIndex);

    /// <summary>
    /// Returns the column index under the supplied pixel coordinate.
    /// </summary>
    int HitTest(double pixelX);

    /// <summary>
    /// Gets the headers to render in the column header strip.
    /// </summary>
    IReadOnlyList<ColumnHeaderSpan> Headers { get; }
}

/// <summary>
/// Describes a header label spanning one or more graph columns.
/// </summary>
public readonly record struct ColumnHeaderSpan(int FirstColumn, int Span, object? Label, int Tier);
