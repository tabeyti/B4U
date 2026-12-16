using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace B4U.Perforce.Records;

/// <summary>
/// Represents a resolve record from <c>p4 resolve -n</c> JSON output.
/// </summary>
public sealed partial class ResolveRecord
{
    /// <summary>
    /// Local file path (e.g., "D:\workspace\path\file.cs").
    /// </summary>
    [JsonPropertyName("clientFile")]
    public string ClientFile { get; set; } = string.Empty;

    /// <summary>
    /// The type of content resolve (e.g., "3waytext", "3waybinary").
    /// </summary>
    [JsonPropertyName("contentResolveType")]
    public string ContentResolveType { get; set; } = string.Empty;

    /// <summary>
    /// The ending revision of the "from" file range (theirs revision).
    /// </summary>
    [JsonPropertyName("endFromRev")]
    public string EndFromRev { get; set; } = string.Empty;

    /// <summary>
    /// The depot file path being merged from (theirs).
    /// </summary>
    [JsonPropertyName("fromFile")]
    public string FromFile { get; set; } = string.Empty;

    /// <summary>
    /// Resolve flag (e.g., "c" for content).
    /// </summary>
    [JsonPropertyName("resolveFlag")]
    public string ResolveFlag { get; set; } = string.Empty;

    /// <summary>
    /// The type of resolve (e.g., "content", "branch", "delete").
    /// </summary>
    [JsonPropertyName("resolveType")]
    public string ResolveType { get; set; } = string.Empty;

    /// <summary>
    /// The starting revision of the "from" file range (base revision).
    /// </summary>
    [JsonPropertyName("startFromRev")]
    public string StartFromRev { get; set; } = string.Empty;

    /// <summary>
    /// The base file depot path (common ancestor).
    /// </summary>
    [JsonPropertyName("baseFile")]
    public string BaseFile { get; set; } = string.Empty;

    /// <summary>
    /// The base file revision.
    /// </summary>
    [JsonPropertyName("baseRev")]
    public string BaseRev { get; set; } = string.Empty;

    /// <summary>
    /// Gets the base revision as an integer.
    /// </summary>
    public int BaseRevision => int.TryParse(StartFromRev, out int rev) ? rev : 0;

    /// <summary>
    /// Gets the theirs revision as an integer.
    /// </summary>
    public int TheirsRevision => int.TryParse(EndFromRev, out int rev) ? rev : 0;

    /// <summary>
    /// Gets the base spec (fromFile#startFromRev).
    /// </summary>
    public string BaseSpec => BaseRevision > 0 && !string.IsNullOrEmpty(FromFile) 
        ? $"{FromFile}#{BaseRevision}" 
        : string.Empty;

    /// <summary>
    /// Gets the theirs spec (fromFile#endFromRev).
    /// </summary>
    public string TheirsSpec => TheirsRevision > 0 && !string.IsNullOrEmpty(FromFile) 
        ? $"{FromFile}#{TheirsRevision}" 
        : string.Empty;

    /// <summary>
    /// Number of diff chunks that are only in "yours" (your local changes).
    /// </summary>
    [JsonIgnore]
    public int DiffChunksYours { get; set; }

    /// <summary>
    /// Number of diff chunks that are only in "theirs" (incoming changes).
    /// </summary>
    [JsonIgnore]
    public int DiffChunksTheirs { get; set; }

    /// <summary>
    /// Number of diff chunks that are in both (non-conflicting changes).
    /// </summary>
    [JsonIgnore]
    public int DiffChunksBoth { get; set; }

    /// <summary>
    /// Number of conflicting diff chunks that require manual resolution.
    /// </summary>
    [JsonIgnore]
    public int DiffChunksConflicting { get; set; }

    /// <summary>
    /// Raw diff chunk summary string from p4 resolve output.
    /// </summary>
    [JsonIgnore]
    public string DiffChunkSummary { get; set; } = string.Empty;

    /// <summary>
    /// Whether this file has conflicts that require manual resolution.
    /// </summary>
    [JsonIgnore]
    public bool HasConflicts => DiffChunksConflicting > 0;

    /// <summary>
    /// Total number of diff chunks.
    /// </summary>
    [JsonIgnore]
    public int TotalDiffChunks => DiffChunksYours + DiffChunksTheirs + DiffChunksBoth + DiffChunksConflicting;

    /// <summary>
    /// Parses the diff chunk summary from p4 resolve output.
    /// Format: "Diff chunks: X yours + Y theirs + Z both + W conflicting"
    /// </summary>
    public void ParseDiffChunkSummary(string summary)
    {
        if (string.IsNullOrWhiteSpace(summary))
            return;

        DiffChunkSummary = summary;

        Match match = DiffChunkRegex().Match(summary);
        if (match.Success)
        {
            if (int.TryParse(match.Groups["yours"].Value, out int yours))
                DiffChunksYours = yours;
            if (int.TryParse(match.Groups["theirs"].Value, out int theirs))
                DiffChunksTheirs = theirs;
            if (int.TryParse(match.Groups["both"].Value, out int both))
                DiffChunksBoth = both;
            if (int.TryParse(match.Groups["conflicting"].Value, out int conflicting))
                DiffChunksConflicting = conflicting;
        }
    }

    [GeneratedRegex(@"Diff chunks:\s*(?<yours>\d+)\s*yours\s*\+\s*(?<theirs>\d+)\s*theirs\s*\+\s*(?<both>\d+)\s*both\s*\+\s*(?<conflicting>\d+)\s*conflicting", RegexOptions.IgnoreCase)]
    private static partial Regex DiffChunkRegex();
}
