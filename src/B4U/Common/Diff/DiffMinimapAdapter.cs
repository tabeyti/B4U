// DiffMinimapAdapter.cs
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using B4U.Common;
using B4U.Models.CodeReview;
using System;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Common;

public sealed class DiffMinimapAdapter : IDisposable
{
    private readonly TextEditor _editor;
    private readonly Minimap _minimap;
    private IDisposable? _docSub;
    private IDisposable? _wordWrapSub;
    private TextDocument? _doc;
    private ScrollViewer? _sv;

    public DiffMinimapAdapter(TextEditor editor, Minimap minimap)
    {
        _editor = editor;
        _minimap = minimap;

        // 1) When the template is applied, grab PART_ScrollViewer
        _editor.TemplateApplied += OnTemplateApplied;

        // 2) Also try immediately + on next layout tick (covers cases where template already applied)
        TryResolveScrollViewer();
        Dispatcher.UIThread.Post(TryResolveScrollViewer, DispatcherPriority.Loaded);

        // 2b) Provide TextView to minimap and enable TextView layout mapping by default
        _minimap.TextView = _editor.TextArea.TextView;
        _wordWrapSub = _editor.GetObservable(TextEditor.WordWrapProperty).Subscribe(OnWordWrapChanged);
        OnWordWrapChanged(_editor.WordWrap);

        // 3) Wire document changes
        _docSub = _editor.GetObservable(TextEditor.DocumentProperty).Subscribe(d =>
        {
            if (_doc != null) _doc.Changed -= OnDocChanged;
            _doc = d;
            if (_doc != null)
            {
                _doc.Changed += OnDocChanged;
                RefreshLines();
            }
            else
            {
                _minimap.Lines = Array.Empty<Minimap.MiniLine>();
            }
        });

        if (_editor.Document != null)
        {
            _doc = _editor.Document;
            _doc.Changed += OnDocChanged;
            RefreshLines();
        }
    }

    private void OnTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        // Primary: named part from the template
        _sv = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer");
        if (_sv == null)
        {
            // Fallback: search the visual tree (in case template name changes)
            _sv = _editor.FindDescendantOfType<ScrollViewer>();
        }
        _minimap.TargetScrollViewer = _sv;
        _minimap.InvalidateVisual();
    }

    private void TryResolveScrollViewer()
    {
        if (_sv != null) return;

        // If the template was already applied earlier, NameScope lookup won't work here,
        // so do a tree search
        _sv = _editor.FindDescendantOfType<ScrollViewer>();
        if (_sv != null)
        {
            _minimap.TargetScrollViewer = _sv;
            _minimap.InvalidateVisual();
        }
    }

    private void OnDocChanged(object? s, DocumentChangeEventArgs e) => RefreshLines();

    private void OnWordWrapChanged(bool isWordWrapEnabled)
    {
        // Keep mapping precise when wrap is off; wrap mode intentionally uses the lower-overhead scroll-ratio mapping.
        _minimap.UseTextViewLayout = !isWordWrapEnabled;
        _minimap.InvalidateVisual();
    }

    private void RefreshLines()
    {
        var doc = _doc;
        if (doc is null)
        {
            _minimap.Lines = Array.Empty<Minimap.MiniLine>();
            return;
        }

        // Debug: Add a simple logging mechanism
        System.Diagnostics.Debug.WriteLine($"[DiffMinimapAdapter] RefreshLines called, doc has {doc.LineCount} lines");

        var list = new List<Minimap.MiniLine>(doc.LineCount);
        bool inChunk = false;
        foreach (var dl in doc.Lines)
        {
            var text = doc.GetText(dl);
            char marker;

            if (text.StartsWith("@@"))
            {
                marker = '@';
                inChunk = true;
            }
            else if (!inChunk)
            {
                // File headers / metadata before the first hunk.
                marker = '@';
            }
            else if (text.StartsWith("+"))
            {
                marker = '+';
            }
            else if (text.StartsWith("-"))
            {
                marker = '-';
            }
            else if (text.StartsWith(" "))
            {
                marker = ' ';
            }
            else if (text.StartsWith("\\ "))
            {
                // "\ No newline at end of file"
                marker = '@';
            }
            else
            {
                marker = '@';
            }

            list.Add(new Minimap.MiniLine(text.Length, marker));
        }

        _minimap.Lines = list;

        // Build comment line map (document line index -> side-aware source line anchors).
        var commentLineMap = new List<IReadOnlyList<CodeReviewLineAnchor>>(doc.LineCount);
        var lineMap = DiffLineMapper.BuildMap(doc.Text);
        for (int i = 0; i < lineMap.Count; i++)
        {
            var mappedLine = lineMap[i];
            List<CodeReviewLineAnchor> anchors = new(2);
            if (mappedLine.NewLine.HasValue)
            {
                anchors.Add(new CodeReviewLineAnchor(CodeReviewLineSide.Right, mappedLine.NewLine.Value));
            }
            if (mappedLine.OldLine.HasValue)
            {
                anchors.Add(new CodeReviewLineAnchor(CodeReviewLineSide.Left, mappedLine.OldLine.Value));
            }
            commentLineMap.Add(anchors);
        }
        _minimap.SetCommentLineMap(commentLineMap);

        _minimap.InvalidateVisual();
    }

    /// <summary>
    /// Updates the set of side-aware source line anchors that have comments.
    /// The minimap will render comment markers at the corresponding document lines.
    /// </summary>
    public void UpdateCommentedLines(HashSet<CodeReviewLineAnchor> commentedLineAnchors)
    {
        _minimap.CommentedLines = commentedLineAnchors;
    }

    public void Dispose()
    {
        _editor.TemplateApplied -= OnTemplateApplied;
        if (_doc != null) _doc.Changed -= OnDocChanged;
        _docSub?.Dispose();
        _wordWrapSub?.Dispose();
        // Cleanup minimap bindings
        _minimap.TextView = null;
        _minimap.UseTextViewLayout = false;
        _minimap.CommentedLines = null;
    }
}
