using System.Collections.Generic;

namespace B4U.LaneGrapher.LaneGraph;

/// <summary>
/// Maps an opaque column key to a horizontal pixel position on the body canvas.
/// Implementations decide whether columns are uniform-width tokens (CL numbers)
/// or variable-width spans (date ranges in seasonally/yearly mode).
/// </summary>
public interface IColumnAxis
{
    int ColumnCount { get; }

    double TotalWidth { get; }

    /// <summary>Pixel offset from the left of the body for the centre of <paramref name="columnIndex"/>.</summary>
    double GetCenter(int columnIndex);

    /// <summary>Pixel offset from the left of the body for the start edge of <paramml name="columnIndex"/>.</summary>
    double GetStart(int columnIndex);

    /// <summary>Pixel width of <paramref name="columnIndex"/>.</summary>
    double GetWidth(int columnIndex);

    /// <summary>Inverse of <see cref="GetStart"/> — clamp to [0, ColumnCount-1].</summary>
    int HitTest(double pixelX);

    /// <summary>Headers to render in the column header strip. Each header may span multiple columns.</summary>
    IReadOnlyList<ColumnHeaderSpan> Headers { get; }
}

public readonly record struct ColumnHeaderSpan(int FirstColumn, int Span, object? Label, int Tier);
