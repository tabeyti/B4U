using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Xaml.Interactivity;
using AvaloniaEdit.Document;
using B4U.Common;
using B4U.Controls.CodeEditor;
using B4U.Services.Base;
using Splat;

namespace B4U.Behaviors;

/// <summary>
/// Copies selected diff text without the unified-diff marker column hidden by the editor.
/// </summary>
public sealed class DiffVisibleTextCopyBehavior : Behavior<CodeEditorSurface>
{
    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject?.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnDetaching()
    {
        AssociatedObject?.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
        base.OnDetaching();
    }

    private async void OnKeyDown(object? sender, KeyEventArgs e)
    {
        CodeEditorSurface? surface = AssociatedObject;
        if (surface is null
            || e.Key != Key.C
            || !e.KeyModifiers.HasFlag(KeyModifiers.Control)
            || surface.Editor.TextArea.Selection.IsEmpty)
        {
            return;
        }

        ISegment selection = surface.Editor.TextArea.Selection.SurroundingSegment;
        string documentText = surface.Editor.Document.Text;
        string visibleText = DiffDisplayTextBuilder.Build(documentText, selection.Offset, selection.Length);
        IClipboardService? clipboardService = Locator.Current.GetService<IClipboardService>();
        if (clipboardService is null)
        {
            return;
        }

        e.Handled = true;
        await clipboardService.SetTextAsync(visibleText);
    }
}
