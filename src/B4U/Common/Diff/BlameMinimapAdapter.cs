using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using B4U.Perforce.Models;
using ReactiveUI;
using System;
using System.Collections.Generic;

namespace B4U.Common;

/// <summary>
/// Maps blame lines to the shared minimap control.
/// </summary>
public sealed class BlameMinimapAdapter : IDisposable
{
    private readonly TextEditor _editor;
    private readonly Minimap _minimap;
    private IDisposable? _wordWrapSub;
    private ScrollViewer? _scrollViewer;
    private IReadOnlyList<BlameLine> _lines = [];

    public BlameMinimapAdapter(TextEditor editor, Minimap minimap)
    {
        _editor = editor;
        _minimap = minimap;
        _editor.TemplateApplied += OnTemplateApplied;
        TryResolveScrollViewer();
        Dispatcher.UIThread.Post(TryResolveScrollViewer, DispatcherPriority.Loaded);
        _minimap.TextView = _editor.TextArea.TextView;
        _wordWrapSub = _editor.GetObservable(TextEditor.WordWrapProperty).Subscribe(OnWordWrapChanged);
        OnWordWrapChanged(_editor.WordWrap);
    }

    public void UpdateLines(IReadOnlyList<BlameLine> lines)
    {
        _lines = lines;
        var miniLines = new List<Minimap.MiniLine>(lines.Count);
        foreach (BlameLine line in lines)
        {
            miniLines.Add(new Minimap.MiniLine(line.Text.Length, CategoryForChange(line.Change)));
        }

        _minimap.Lines = miniLines;
        _minimap.InvalidateVisual();
    }

    private static char CategoryForChange(string change)
    {
        int seed = 0;
        foreach (char c in change)
        {
            seed = unchecked((seed * 31) + c);
        }

        return (Math.Abs(seed) % 3) switch
        {
            0 => '+',
            1 => '-',
            _ => ' '
        };
    }

    private void OnTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        _scrollViewer = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer") ?? _editor.FindDescendantOfType<ScrollViewer>();
        _minimap.TargetScrollViewer = _scrollViewer;
        _minimap.InvalidateVisual();
    }

    private void TryResolveScrollViewer()
    {
        if (_scrollViewer != null)
        {
            return;
        }

        _scrollViewer = _editor.FindDescendantOfType<ScrollViewer>();
        if (_scrollViewer != null)
        {
            _minimap.TargetScrollViewer = _scrollViewer;
            _minimap.InvalidateVisual();
        }
    }

    private void OnWordWrapChanged(bool isWordWrapEnabled)
    {
        _minimap.UseTextViewLayout = !isWordWrapEnabled;
        _minimap.InvalidateVisual();
    }

    public void Dispose()
    {
        _editor.TemplateApplied -= OnTemplateApplied;
        _wordWrapSub?.Dispose();
        _minimap.TextView = null;
        _minimap.UseTextViewLayout = false;
    }
}
