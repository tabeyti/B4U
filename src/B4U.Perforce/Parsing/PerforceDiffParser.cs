using System.IO;
using System.Text;
using B4U.Perforce.Models;

namespace B4U.Perforce.Parsing;

/// <summary>
/// Parses raw Perforce diff outputs into structured <see cref="FileDiff"/> models.
/// </summary>
public static class PerforceDiffParser
{
    /// <summary>
    /// Parses <c>p4 diff2</c> output into structured per-file and per-hunk models.
    /// </summary>
    /// <param name="output">Raw <c>p4 diff2</c> text output.</param>
    /// <param name="numContext">Requested context line count for resulting diff models.</param>
    /// <returns>A list of parsed file diffs, excluding sections reported as identical.</returns>
    public static List<FileDiff> ParseDiff2Files(string output, int numContext)
    {
        var fileDiffs = new List<FileDiff>();
        FileDiff? currentFileDiff = null;
        DiffChunk? currentChunk = null;
        var chunkBuilder = new StringBuilder();
        var fileBuilder = new StringBuilder();
        using var reader = new StringReader(output);
        string? rawLine;
        while ((rawLine = reader.ReadLine()) != null)
        {
            string line = rawLine;
            if (line.StartsWith("====", StringComparison.Ordinal))
            {
                if (currentChunk != null)
                {
                    currentChunk.Text = chunkBuilder.ToString();
                    currentFileDiff!.Chunks.Add(currentChunk);
                    currentChunk = null;
                    chunkBuilder.Clear();
                }
                if (currentFileDiff != null)
                {
                    currentFileDiff.Text = fileBuilder.ToString();
                    fileDiffs.Add(currentFileDiff);
                    fileBuilder.Clear();
                }
                if (line.Contains("identical", StringComparison.Ordinal))
                {
                    currentFileDiff = null;
                    continue;
                }
                string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                string leftFile = parts.Length > 1 ? parts[1] : string.Empty;
                string rightFile = parts.Length > 4 ? parts[4] : string.Empty;
                currentFileDiff = new FileDiff
                {
                    Extension = GetDepotExtension(leftFile),
                    LeftFile = leftFile,
                    RightFile = rightFile,
                    Chunks = [],
                    NumContextLines = numContext,
                    IsDiff2 = true
                };
                continue;
            }

            if (currentFileDiff == null)
            {
                continue;
            }

            if (line.StartsWith("@@", StringComparison.Ordinal))
            {
                if (currentChunk != null)
                {
                    currentChunk.Text = chunkBuilder.ToString();
                    currentFileDiff.Chunks.Add(currentChunk);
                    chunkBuilder.Clear();
                }
                currentChunk = new DiffChunk
                {
                    RangeInfo = DiffRangeInfo.Parse(line),
                    Text = string.Empty
                };
                fileBuilder.AppendLine(line);
                continue;
            }

            chunkBuilder.AppendLine(line);
            fileBuilder.AppendLine(line);
        }

        if (currentChunk != null && currentFileDiff != null)
        {
            currentChunk.Text = chunkBuilder.ToString();
            currentFileDiff.Chunks.Add(currentChunk);
        }
        if (currentFileDiff != null)
        {
            currentFileDiff.Text = fileBuilder.ToString();
            fileDiffs.Add(currentFileDiff);
        }
        return fileDiffs;
    }

    /// <summary>
    /// Parses unified diff output into structured per-file and per-hunk models.
    /// </summary>
    /// <param name="output">Raw unified diff text output.</param>
    /// <param name="numContext">Requested context line count for resulting diff models.</param>
    /// <returns>A list of parsed file diffs.</returns>
    public static List<FileDiff> ParseDiffFiles(string output, int numContext)
    {
        var fileDiffs = new List<FileDiff>();
        FileDiff? currentFileDiff = null;
        DiffChunk? currentChunk = null;

        var chunkBuilder = new StringBuilder();
        var fileBuilder = new StringBuilder();

        string? pendingLeftHeader = null;
        using var reader = new StringReader(output);
        string? rawLine;
        while ((rawLine = reader.ReadLine()) != null)
        {
            string line = rawLine;

            if (line.StartsWith("--- ", StringComparison.Ordinal))
            {
                if (currentChunk != null)
                {
                    currentChunk.Text = chunkBuilder.ToString();
                    currentFileDiff!.Chunks.Add(currentChunk);
                    currentChunk = null;
                    chunkBuilder.Clear();
                }

                if (currentFileDiff != null)
                {
                    currentFileDiff.Text = fileBuilder.ToString();
                    fileDiffs.Add(currentFileDiff);
                    currentFileDiff = null;
                    fileBuilder.Clear();
                }

                pendingLeftHeader = line;
                continue;
            }

            if (line.StartsWith("+++ ", StringComparison.Ordinal) && pendingLeftHeader != null)
            {
                string leftPath = ParseHeaderPath(pendingLeftHeader, "--- ");
                string rightPath = ParseHeaderPath(line, "+++ ");

                currentFileDiff = new FileDiff
                {
                    Extension = GetDepotExtension(leftPath),
                    LeftFile = leftPath,
                    RightFile = rightPath,
                    Chunks = [],
                    NumContextLines = numContext,
                    IsDiff2 = false
                };

                fileBuilder.AppendLine(pendingLeftHeader);
                fileBuilder.AppendLine(line);
                pendingLeftHeader = null;
                continue;
            }

            if (currentFileDiff == null)
            {
                continue;
            }

            if (line.StartsWith("@@", StringComparison.Ordinal))
            {
                if (currentChunk != null)
                {
                    currentChunk.Text = chunkBuilder.ToString();
                    currentFileDiff.Chunks.Add(currentChunk);
                    chunkBuilder.Clear();
                }

                currentChunk = new DiffChunk
                {
                    RangeInfo = DiffRangeInfo.Parse(line),
                    Text = string.Empty
                };

                fileBuilder.AppendLine(line);
                continue;
            }

            if (currentChunk == null)
            {
                fileBuilder.AppendLine(line);
            }
            else
            {
                chunkBuilder.AppendLine(line);
                fileBuilder.AppendLine(line);
            }
        }

        if (currentChunk != null && currentFileDiff != null)
        {
            currentChunk.Text = chunkBuilder.ToString();
            currentFileDiff.Chunks.Add(currentChunk);
        }

        if (currentFileDiff != null)
        {
            currentFileDiff.Text = fileBuilder.ToString();
            fileDiffs.Add(currentFileDiff);
        }

        return fileDiffs;
    }

    /// <summary>
    /// Gets the file extension from a depot path, ignoring Perforce revision and changelist suffixes.
    /// </summary>
    /// <param name="depotPath">Depot path that may include <c>#rev</c> or <c>@change</c> suffixes.</param>
    /// <returns>The extension (including leading dot), or an empty string when none is present.</returns>
    public static string GetDepotExtension(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            return string.Empty;
        }

        int revPos = depotPath.IndexOfAny(['@', '#']);
        if (revPos >= 0)
        {
            depotPath = depotPath[..revPos];
        }

        return Path.GetExtension(depotPath);
    }

    private static string ParseHeaderPath(string headerLine, string prefix)
    {
        if (!headerLine.StartsWith(prefix, StringComparison.Ordinal))
        {
            return headerLine.TrimEnd();
        }

        string rest = headerLine[prefix.Length..];
        int tabIndex = rest.IndexOf('\t');
        if (tabIndex >= 0)
        {
            return rest[..tabIndex].TrimEnd();
        }

        if (string.IsNullOrEmpty(rest))
        {
            return string.Empty;
        }

        for (int i = 0; i < rest.Length - 1; i++)
        {
            if (rest[i] == ' ' && rest[i + 1] == ' ')
            {
                return rest[..i].TrimEnd();
            }
        }

        return rest.TrimEnd();
    }
}
