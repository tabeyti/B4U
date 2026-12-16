using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace B4U.Diagnostics;

/// <summary>
/// Draws a narrow selected-line marker beside the Diagnostics selected log context editor.
/// </summary>
public sealed class SelectedLogLineMargin : AbstractMargin
{
    private const double MarkerWidth = 12;
    private const double MarkerInset = 3;
    private static readonly IBrush BackgroundBrush = new SolidColorBrush(Color.FromArgb(26, 245, 158, 11));
    private static readonly IBrush MarkerBrush = new SolidColorBrush(Color.FromRgb(245, 158, 11));
    private int _selectedLineNumber;

    public void SetSelectedLineNumber(int selectedLineNumber)
    {
        if (_selectedLineNumber == selectedLineNumber)
        {
            return;
        }

        _selectedLineNumber = selectedLineNumber;
        InvalidateVisual();
    }

    protected override void OnTextViewChanged(TextView oldTextView, TextView newTextView)
    {
        if (oldTextView is not null)
        {
            oldTextView.VisualLinesChanged -= OnVisualLinesChanged;
        }

        base.OnTextViewChanged(oldTextView, newTextView);

        if (newTextView is not null)
        {
            newTextView.VisualLinesChanged += OnVisualLinesChanged;
        }

        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) => new(MarkerWidth, 0);

    public override void Render(DrawingContext context)
    {
        TextView? textView = TextView;
        if (_selectedLineNumber <= 0 || textView?.VisualLinesValid != true)
        {
            return;
        }

        foreach (VisualLine visualLine in textView.VisualLines)
        {
            if (visualLine.FirstDocumentLine.LineNumber != _selectedLineNumber)
            {
                continue;
            }

            double y = visualLine.VisualTop - textView.VerticalOffset;
            double height = Math.Max(visualLine.Height, textView.DefaultLineHeight);
            context.FillRectangle(BackgroundBrush, new Rect(0, y, Bounds.Width, height));
            context.FillRectangle(
                MarkerBrush,
                new Rect(MarkerInset, y + 2, Bounds.Width - (MarkerInset * 2), Math.Max(1, height - 4)));
            return;
        }
    }

    private void OnVisualLinesChanged(object? sender, EventArgs e)
    {
        InvalidateVisual();
    }
}
