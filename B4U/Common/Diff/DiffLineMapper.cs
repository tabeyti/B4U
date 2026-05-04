using System;
using System.Collections.Generic;

namespace B4U.Common;

public static class DiffLineMapper
{
    public readonly record struct MappedLine(int DocumentLine, int? OldLine, int? NewLine, char Marker, bool IsHeader);

    public static List<MappedLine> BuildMap(string diffText)
    {
        var result = new List<MappedLine>();
        if (string.IsNullOrEmpty(diffText)) return result;

        int? oldNo = null, newNo = null;
        int docLine = 0;

        foreach (var rawLine in SplitLines(diffText))
        {
            docLine++;
            var line = rawLine;
            if (line.StartsWith("@@"))
            {
                // parse @@ -a,b +c,d @@
                try
                {
                    var parts = line.Split(new[] { ' ', ',', '+', '-' }, StringSplitOptions.RemoveEmptyEntries);
                    int oldStart = int.Parse(parts[1]);
                    int oldCount = int.Parse(parts[2]);
                    int newStart = int.Parse(parts[3]);
                    int newCount = int.Parse(parts[4]);
                    oldNo = oldStart;
                    newNo = newStart;
                }
                catch
                {
                    oldNo = null;
                    newNo = null;
                }
                result.Add(new MappedLine(docLine, null, null, '\0', true));
                continue;
            }

            // Lines before any chunk header or file headers (---/+++, Binary, etc.) are treated as headers
            if (oldNo is null || newNo is null)
            {
                result.Add(new MappedLine(docLine, null, null, '\0', true));
                continue;
            }

            if (line.Length == 0)
            {
                result.Add(new MappedLine(docLine, null, null, '\0', true));
                continue;
            }

            if (line[0] == '+')
            {
                result.Add(new MappedLine(docLine, null, newNo!.Value, '+', false));
                newNo++;
            }
            else if (line[0] ==  '-')
            {
                result.Add(new MappedLine(docLine, oldNo!.Value, null, '-', false));
                oldNo++;
            }
            else if (line[0] == ' ')
            {
                result.Add(new MappedLine(docLine, oldNo!.Value, newNo!.Value, ' ', false));
                oldNo++;
                newNo++;
            }
            else if (line[0] == '\\') // e.g., "\\ No newline at end of file"
            {
                result.Add(new MappedLine(docLine, null, null, '\0', true));
            }
            else
            {
                // Unknown line pattern inside chunk; mark as header/special to be safe
                result.Add(new MappedLine(docLine, null, null, '\0', true));
            }
        }

        return result;
    }

    private static IEnumerable<string> SplitLines(string text)
    {
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\n')
            {
                int len = i - start;
                // include preceding CR if present in the slice implicitly
                yield return text.Substring(start, len).TrimEnd('\r');
                start = i + 1;
            }
        }
        if (start <= text.Length)
        {
            var tail = text.Substring(start);
            if (tail.Length > 0)
                yield return tail.TrimEnd('\r');
        }
    }
}
