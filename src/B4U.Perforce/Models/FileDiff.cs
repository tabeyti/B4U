namespace B4U.Perforce.Models;

/// <summary>
/// Represents a single file diff between two revisions, including the file paths and all chunks.
/// </summary>
public class FileDiff
{
    public int NumContextLines { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string LeftFile { get; set; } = string.Empty;
    public string RightFile { get; set; } = string.Empty;
    public List<DiffChunk> Chunks { get; set; } = [];
    public bool IsDiff2 { get; set; } = false;

    /// <summary>
    /// Returns the diff text with file header lines (--- and +++) stripped.
    /// Used for OpenedFilesGrid/ShelvedFilesGrid diffs where headers are redundant.
    /// </summary>
    public string TextWithoutFileHeaders
    {
        get
        {
            if (string.IsNullOrEmpty(Text)) return Text;

            var lines = Text.Split('\n');
            var result = new List<string>(lines.Length);
            bool foundFirstHunk = false;

            foreach (var line in lines)
            {
                var trimmed = line.TrimEnd('\r');
                
                // Skip file header lines before the first hunk
                if (!foundFirstHunk)
                {
                    if (trimmed.StartsWith("@@"))
                    {
                        foundFirstHunk = true;
                        result.Add(trimmed);
                    }
                    else if (trimmed.StartsWith("--- ") || trimmed.StartsWith("+++ "))
                    {
                        // Skip these header lines
                        continue;
                    }
                    else
                    {
                        result.Add(trimmed);
                    }
                }
                else
                {
                    result.Add(trimmed);
                }
            }

            return string.Join("\n", result);
        }
    }
}

/// <summary>
/// Represents a single chunk of changes within a file diff.
/// </summary>
public class DiffChunk
{
    /// <summary>
    /// // The @@ ... @@ line, e.g., "@@ -113,13 +113,11 @@"
    /// </summary>
    public DiffRangeInfo? RangeInfo { get; set; }

    /// <summary>
    /// The text of the diff chunk, which may include added, removed, or unchanged lines.
    /// </summary>
    public string Text { get; set; } = string.Empty;
}

public class DiffRangeInfo
{
    public int OldStart { get; set; }
    public int OldCount { get; set; }
    public int NewStart { get; set; }
    public int NewCount { get; set; }
    public DiffRangeInfo(int oldStart, int oldCount, int newStart, int newCount)
    {
        OldStart = oldStart;
        OldCount = oldCount;
        NewStart = newStart;
        NewCount = newCount;
    }

    public static DiffRangeInfo Parse(string rangeInfo)
    {
        // Expects "@@ -113,13 +113,11 @@"
        var parts = rangeInfo.Split(' ');
        var oldParts = parts[1].Substring(1).Split(',');
        var newParts = parts[2].Substring(1).Split(',');

        return new DiffRangeInfo(
            int.Parse(oldParts[0]),
            int.Parse(oldParts[1]),
            int.Parse(newParts[0]),
            int.Parse(newParts[1])
        );
    }
}