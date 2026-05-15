using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using B4U.Controls.CodeEditor;
using System;

namespace B4U.Behaviors;

/// <summary>
/// Zooms a code editor surface with Ctrl+mouse wheel by adjusting the associated control font size.
/// </summary>
public sealed class TextEditorZoomWheelBehavior : Behavior<UserControl>
{
    private long _zoomRevision;

    public static readonly StyledProperty<double> MinimumFontSizeProperty =
        AvaloniaProperty.Register<TextEditorZoomWheelBehavior, double>(nameof(MinimumFontSize), 1d);

    /// <summary>
    /// The minimum font size allowed while zooming.
    /// </summary>
    public double MinimumFontSize
    {
        get => GetValue(MinimumFontSizeProperty);
        set => SetValue(MinimumFontSizeProperty, value);
    }

    /// <summary>
    /// Calculates the next font size for a Ctrl+wheel delta.
    /// </summary>
    public static double CalculateNextFontSize(double currentFontSize, double deltaY, double minimumFontSize)
    {
        double nextFontSize = deltaY > 0 ? currentFontSize + 1d : currentFontSize - 1d;
        return Math.Max(minimumFontSize, nextFontSize);
    }

    protected override void OnAttached()
    {
        base.OnAttached();

        if (AssociatedObject is null)
        {
            return;
        }

        AssociatedObject.AddHandler(
            InputElement.PointerWheelChangedEvent,
            OnPointerWheelChanged,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    protected override void OnDetaching()
    {
        if (AssociatedObject is not null)
        {
            AssociatedObject.RemoveHandler(InputElement.PointerWheelChangedEvent, OnPointerWheelChanged);
        }

        base.OnDetaching();
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (AssociatedObject is null || e.KeyModifiers != KeyModifiers.Control)
        {
            return;
        }

        if (AssociatedObject is not CodeEditorSurface editorSurface)
        {
            return;
        }

        TextEditor editor = editorSurface.Editor;
        double currentFontSize = AssociatedObject.FontSize;
        double nextFontSize = CalculateNextFontSize(currentFontSize, e.Delta.Y, MinimumFontSize);

        if (Math.Abs(nextFontSize - currentFontSize) < double.Epsilon)
        {
            e.Handled = true;
            return;
        }

        ViewportAnchor anchor = ViewportAnchor.Capture(editor);
        AssociatedObject.FontSize = nextFontSize;
        RestoreEditorViewport(editorSurface, editor, anchor);

        long revision = ++_zoomRevision;
        Dispatcher.UIThread.Post(
            () => RestoreAfterEditorLayout(editorSurface, editor, anchor, revision),
            DispatcherPriority.Render);

        e.Handled = true;
    }

    private void RestoreAfterEditorLayout(CodeEditorSurface editorSurface, TextEditor editor, ViewportAnchor anchor, long revision)
    {
        if (AssociatedObject == null || revision != _zoomRevision || !ReferenceEquals(editorSurface.Editor, editor))
        {
            return;
        }

        RestoreEditorViewport(editorSurface, editor, anchor);
    }

    private static void RestoreEditorViewport(CodeEditorSurface editorSurface, TextEditor editor, ViewportAnchor anchor)
    {
        editorSurface.UpdateLayout();
        editor.TextArea.TextView.EnsureVisualLines();
        anchor.Restore(editor);
    }

    private readonly record struct ViewportAnchor(double CenterLine)
    {
        public static ViewportAnchor Capture(TextEditor editor)
        {
            ScrollViewer? scrollViewer = editor.FindDescendantOfType<ScrollViewer>();
            if (scrollViewer == null || scrollViewer.Viewport.Height <= 0)
            {
                return new ViewportAnchor(Math.Max(0d, editor.TextArea.Caret.Line - 1d));
            }

            TextView textView = editor.TextArea.TextView;
            double centerVisualTop = scrollViewer.Offset.Y + (scrollViewer.Viewport.Height / 2d);

            int defaultLine = Math.Max(1, editor.TextArea.Caret.Line);
            int anchorLine = defaultLine;
            double anchorFraction = 0d;

            try
            {
                var line = textView.GetDocumentLineByVisualTop(centerVisualTop);
                if (line != null)
                {
                    anchorLine = line.LineNumber;
                    double lineTop = textView.GetVisualTopByDocumentLine(anchorLine);
                    double lineHeight = Math.Max(1d, textView.DefaultLineHeight);
                    anchorFraction = Math.Clamp((centerVisualTop - lineTop) / lineHeight, 0d, 1d);
                }
            }
            catch
            {
                // Keep the caret-based fallback anchor.
            }

            return new ViewportAnchor((anchorLine - 1) + anchorFraction);
        }

        public void Restore(TextEditor editor)
        {
            TextDocument? document = editor.Document;
            ScrollViewer? scrollViewer = editor.FindDescendantOfType<ScrollViewer>();
            if (document == null || document.LineCount == 0 || scrollViewer == null || scrollViewer.Viewport.Height <= 0)
            {
                return;
            }

            TextView textView = editor.TextArea.TextView;

            int lineCount = document.LineCount;
            double clampedCenterLine = Math.Clamp(CenterLine, 0d, lineCount - 1d);
            int baseLine = Math.Clamp((int)Math.Floor(clampedCenterLine) + 1, 1, lineCount);
            double fractional = clampedCenterLine - Math.Floor(clampedCenterLine);

            double lineTop;
            double lineHeight;
            try
            {
                lineTop = textView.GetVisualTopByDocumentLine(baseLine);
                lineHeight = Math.Max(1d, textView.DefaultLineHeight);
            }
            catch
            {
                return;
            }

            double targetCenterVisualTop = lineTop + (fractional * lineHeight);
            double targetOffset = targetCenterVisualTop - (scrollViewer.Viewport.Height / 2d);
            double maxOffset = Math.Max(0d, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);
            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, Math.Clamp(targetOffset, 0d, maxOffset));
        }
    }
}
