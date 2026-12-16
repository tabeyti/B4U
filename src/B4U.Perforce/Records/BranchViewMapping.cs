namespace B4U.Perforce.Records;

/// <summary>
/// Represents a single line in a branch spec view mapping.
/// </summary>
public sealed class BranchViewMapping
{
    public string LeftPath { get; set; } = string.Empty;
    public string RightPath { get; set; } = string.Empty;
    public bool IsExclusion { get; set; }

    /// <summary>
    /// Parses view mapping lines from the multiline View field text of a branch spec.
    /// Each line has the form: [-]//left/... //right/...
    /// </summary>
    public static IReadOnlyList<BranchViewMapping> ParseViewText(string viewText)
    {
        if (string.IsNullOrWhiteSpace(viewText))
        {
            return [];
        }

        var mappings = new List<BranchViewMapping>();
        foreach (string rawLine in viewText.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            bool isExclusion = false;
            if (line.StartsWith('-'))
            {
                isExclusion = true;
                line = line[1..];
            }

            // Split on first whitespace that separates the two depot paths.
            // Paths may contain spaces if quoted, but standard branch view lines
            // use simple depot paths separated by a space.
            int splitIndex = FindPathSeparator(line);
            if (splitIndex < 0)
            {
                // Single path — malformed line, skip
                continue;
            }

            mappings.Add(new BranchViewMapping
            {
                LeftPath = line[..splitIndex].Trim().Trim('"'),
                RightPath = line[(splitIndex + 1)..].Trim().Trim('"'),
                IsExclusion = isExclusion
            });
        }

        return mappings;
    }

    /// <summary>
    /// Converts this mapping back to a view text line.
    /// </summary>
    public string ToViewLine()
    {
        string prefix = IsExclusion ? "-" : "";
        return $"{prefix}{LeftPath} {RightPath}";
    }

    /// <summary>
    /// Finds the separator between two depot paths in a view line.
    /// Handles quoted paths (e.g., "//depot/path with spaces/..." "//other/...").
    /// </summary>
    private static int FindPathSeparator(string line)
    {
        bool inQuote = false;
        bool foundFirst = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                inQuote = !inQuote;
                if (!inQuote && !foundFirst)
                {
                    foundFirst = true;
                }
                continue;
            }

            if (inQuote)
            {
                continue;
            }

            if (c == ' ' || c == '\t')
            {
                // If we've already started parsing content (non-whitespace seen),
                // this is the separator.
                if (i > 0 && line[i - 1] != ' ' && line[i - 1] != '\t')
                {
                    return i;
                }
            }
        }

        return -1;
    }
}
