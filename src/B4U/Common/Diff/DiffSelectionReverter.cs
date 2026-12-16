using System;
using System.Collections.Generic;
using System.Linq;
using B4U.Perforce.Models;

namespace B4U.Common;

/// <summary>
/// Plans and applies local text edits that revert selected unified-diff lines to base content.
/// </summary>
public static class DiffSelectionReverter
{
    /// <summary>
    /// Describes a 1-based inclusive current-file line range to replace.
    /// </summary>
    public readonly record struct TextEdit(int StartLine, int EndLineInclusive, IReadOnlyList<string> Replacement);

    /// <summary>
    /// Creates a diff copy whose text matches the editor surface used for line selection.
    /// </summary>
    public static FileDiff CreatePlanningDiff(FileDiff diff)
    {
        return new FileDiff
        {
            NumContextLines = diff.NumContextLines,
            Text = diff.IsDiff2 ? diff.Text : diff.TextWithoutFileHeaders,
            Extension = diff.Extension,
            LeftFile = diff.LeftFile,
            RightFile = diff.RightFile,
            Chunks = diff.Chunks,
            IsDiff2 = diff.IsDiff2
        };
    }

    /// <summary>
    /// Computes current-file edits needed to revert the selected diff document lines.
    /// </summary>
    public static List<TextEdit> PlanRevert(FileDiff diff, (int startDocLine, int endDocLine) selection, string[] baseLines, string[] currentLines)
    {
        if (diff is null || string.IsNullOrEmpty(diff.Text)) return new();
        var map = DiffLineMapper.BuildMap(diff.Text);
        if (map.Count == 0) return new();

        int selStart = Math.Max(1, Math.Min(selection.startDocLine, selection.endDocLine));
        int selEnd = Math.Max(selection.startDocLine, selection.endDocLine);

        var slice = map.Where(m => m.DocumentLine >= selStart && m.DocumentLine <= selEnd).ToList();
        if (slice.Count == 0) return new();

        var segments = SplitIntoChangedRuns(slice);
        var edits = new List<TextEdit>();

        foreach (var segment in segments)
        {
            var newIndices = new List<int>(segment.Count);
            var oldIndices = new List<int>(segment.Count);

            foreach (var line in segment)
            {
                if (line.Marker == '+' && line.NewLine.HasValue)
                {
                    newIndices.Add(line.NewLine.Value);
                }
                else if (line.Marker == '-' && line.OldLine.HasValue)
                {
                    oldIndices.Add(line.OldLine.Value);
                }
            }

            int newStart, newEnd;
            if (newIndices.Count > 0)
            {
                newStart = newIndices.Min();
                newEnd = newIndices.Max();
            }
            else
            {
                // pure '-' selection; find insertion point near the selection (use changed span only)
                int spanStartDoc = segment.First().DocumentLine;
                int spanEndDoc = segment.Last().DocumentLine;
                newStart = FindInsertionIndex(map, spanStartDoc, spanEndDoc);
                newEnd = newStart - 1;
            }

            IReadOnlyList<string> replacement = oldIndices.Count > 0
                ? SafeLines(baseLines, oldIndices)
                : Array.Empty<string>();

            edits.Add(new TextEdit(newStart, newEnd, replacement));
        }

        return edits;
    }

    /// <summary>
    /// Returns true when the selected diff lines include base-side removed lines.
    /// </summary>
    public static bool SelectionRequiresBaseContent(FileDiff diff, (int startDocLine, int endDocLine) selection)
    {
        if (diff is null || string.IsNullOrEmpty(diff.Text))
        {
            return false;
        }

        var map = DiffLineMapper.BuildMap(diff.Text);
        if (map.Count == 0)
        {
            return false;
        }

        int selStart = Math.Max(1, Math.Min(selection.startDocLine, selection.endDocLine));
        int selEnd = Math.Max(selection.startDocLine, selection.endDocLine);

        return map.Any(m => m.DocumentLine >= selStart && m.DocumentLine <= selEnd && m.Marker == '-');
    }

    /// <summary>
    /// Applies planned edits to current-file lines from bottom to top so earlier edits keep stable indexes.
    /// </summary>
    public static string[] ApplyEdits(string[] currentLines, IReadOnlyList<TextEdit> edits)
    {
        if (edits.Count == 0) return currentLines;
        var list = currentLines.ToList();
        foreach (var e in edits.OrderByDescending(x => x.StartLine))
        {
            int startIdx = Math.Max(0, e.StartLine - 1);
            int endIdx = Math.Max(startIdx - 1, e.EndLineInclusive - 1);
            int removeCount = endIdx >= startIdx ? (endIdx - startIdx + 1) : 0;
            if (removeCount > 0 && startIdx < list.Count)
            {
                list.RemoveRange(startIdx, Math.Min(removeCount, list.Count - startIdx));
            }
            if (e.Replacement.Count > 0)
            {
                list.InsertRange(startIdx, e.Replacement);
            }
        }
        return list.ToArray();
    }

    private static int FindInsertionIndex(List<DiffLineMapper.MappedLine> map, int spanStartDoc, int spanEndDoc)
    {
        int startIdx = map.FindIndex(m => m.DocumentLine == spanStartDoc);
        int endIdx = map.FindIndex(m => m.DocumentLine == spanEndDoc);

        for (int i = endIdx + 1; i < map.Count; i++)
        {
            var m = map[i];
            if (m.IsHeader) break;
            if (m.NewLine.HasValue) return m.NewLine.Value;
        }
        for (int i = startIdx - 1; i >= 0; i--)
        {
            var m = map[i];
            if (m.IsHeader) break;
            if (m.NewLine.HasValue) return m.NewLine.Value + 1;
        }
        return 1;
    }

    private static List<List<DiffLineMapper.MappedLine>> SplitIntoChangedRuns(List<DiffLineMapper.MappedLine> selected)
    {
        var segments = new List<List<DiffLineMapper.MappedLine>>();
        List<DiffLineMapper.MappedLine>? current = null;
        foreach (var m in selected)
        {
            bool isChangedLine = !m.IsHeader && (m.Marker == '+' || m.Marker == '-');
            if (!isChangedLine)
            {
                if (current != null && current.Count > 0)
                {
                    segments.Add(current);
                    current = null;
                }
                continue;
            }
            if (current == null) current = new List<DiffLineMapper.MappedLine>();
            current.Add(m);
        }
        if (current != null && current.Count > 0)
        {
            segments.Add(current);
        }
        return segments;
    }

    private static IReadOnlyList<string> SafeLines(string[] lines, List<int> oneBasedLineNumbers)
    {
        var res = new List<string>(oneBasedLineNumbers.Count);
        foreach (int oneBasedLineNumber in oneBasedLineNumbers)
        {
            int index = oneBasedLineNumber - 1;
            if (index >= 0 && index < lines.Length)
            {
                res.Add(lines[index]);
            }
        }

        return res;
    }
}
