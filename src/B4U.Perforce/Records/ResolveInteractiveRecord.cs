using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace B4U.Perforce.Records;

/// <summary>
/// Message record for -Mj output from p4 resolve.
/// All records have "data" and "level" fields (no "code" field).
/// </summary>
/// <remarks>
/// With <c>p4 -Mj resolve</c>, output is consistently formatted as:
/// <code>{"data": "...", "level": X}</code>
/// The level indicates the message type:
/// <list type="bullet">
/// <item><description>Level 0: File stat info (fstat-like data embedded in data field)</description></item>
/// <item><description>Level 34: Diff chunk summary</description></item>
/// <item><description>Other levels: Various info/error messages</description></item>
/// </list>
/// </remarks>
public class ResolveMessageRecord
{
    /// <summary>
    /// Message level indicating the type of record:
    /// - 0: File stat info
    /// - 34: Diff chunk summary
    /// - Other: Various messages
    /// </summary>
    [JsonPropertyName("level")]
    public int Level { get; set; }

    /// <summary>
    /// Data/message content. For level 0, contains file info.
    /// For level 34, contains diff chunk summary text.
    /// </summary>
    [JsonPropertyName("data")]
    public string Data { get; set; } = string.Empty;

    /// <summary>
    /// Known message levels from p4 resolve -Mj output.
    /// </summary>
    public static class Levels
    {
        /// <summary>File stat info (fstat-like data).</summary>
        public const int FileStat = 0;
        /// <summary>Diff chunk summary.</summary>
        public const int DiffChunks = 34;
    }

    /// <summary>
    /// Attempts to parse diff chunk info from the Data field.
    /// </summary>
    /// <returns>Parsed diff chunks or null if not a diff chunk message.</returns>
    public DiffChunkInfo? TryParseDiffChunks()
    {
        if (string.IsNullOrEmpty(Data))
            return null;

        // Pattern: "Diff chunks: 0 yours + 0 theirs + 0 both + 1 conflicting"
        var match = Regex.Match(Data,
            @"Diff chunks:\s*(\d+)\s+yours\s*\+\s*(\d+)\s+theirs\s*\+\s*(\d+)\s+both\s*\+\s*(\d+)\s+conflicting",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return null;

        return new DiffChunkInfo
        {
            Yours = int.Parse(match.Groups[1].Value),
            Theirs = int.Parse(match.Groups[2].Value),
            Both = int.Parse(match.Groups[3].Value),
            Conflicting = int.Parse(match.Groups[4].Value)
        };
    }

    /// <summary>
    /// Whether this is a file stat record (level 0).
    /// </summary>
    public bool IsFileStat => Level == Levels.FileStat;

    /// <summary>
    /// Whether this is a diff chunks record (level 34).
    /// </summary>
    public bool IsDiffChunks => Level == Levels.DiffChunks;
}

/// <summary>
/// Parsed diff chunk information.
/// </summary>
public sealed class DiffChunkInfo
{
    public int Yours { get; init; }
    public int Theirs { get; init; }
    public int Both { get; init; }
    public int Conflicting { get; init; }

    public bool HasConflicts => Conflicting > 0;
    public int Total => Yours + Theirs + Both + Conflicting;

    public override string ToString() =>
        $"{Yours} yours + {Theirs} theirs + {Both} both + {Conflicting} conflicting";
}
