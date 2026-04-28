using System.IO;

namespace B4U.Perforce.Parsing;

/// <summary>
/// Parses <c>p4 diff2 -q -b branchSpec</c> summary output into file-level status entries.
/// Each ==== line reports a file pair and their relationship:
/// <list type="bullet">
///   <item><c>==== //left#rev - //right#rev ==== content</c> — files differ</item>
///   <item><c>==== //left#rev - //right#rev ==== identical</c> — files are identical</item>
///   <item><c>==== //left#rev - //right#rev ==== types</c> — types differ</item>
///   <item><c>==== //left#rev - &lt;none&gt; ====</c> — left only (no right-side match)</item>
///   <item><c>==== &lt;none&gt; - //right#rev ====</c> — right only (no left-side match)</item>
/// </list>
/// </summary>
public static class BranchDiffSummaryParser
{
    /// <summary>
    /// Parses the raw output from <c>p4 diff2 -q -b</c> into a list of file entries.
    /// </summary>
    public static List<BranchDiffEntry> Parse(string? output)
    {
        var entries = new List<BranchDiffEntry>();
        if (string.IsNullOrWhiteSpace(output))
        {
            return entries;
        }

        using var reader = new StringReader(output);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (!line.StartsWith("====", StringComparison.Ordinal))
            {
                continue;
            }

            BranchDiffEntry? entry = ParseLine(line);
            if (entry != null)
            {
                entries.Add(entry);
            }
        }

        return entries;
    }

    /// <summary>
    /// Parses the ==== header lines from full <c>p4 diff2 -b</c> output (non-summary mode)
    /// to extract all file pairs including identical ones that the diff parser skips.
    /// </summary>
    public static List<BranchDiffEntry> ParseFromFullDiff2Output(string? output)
    {
        var entries = new List<BranchDiffEntry>();
        if (string.IsNullOrWhiteSpace(output))
        {
            return entries;
        }

        using var reader = new StringReader(output);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (!line.StartsWith("====", StringComparison.Ordinal))
            {
                continue;
            }

            BranchDiffEntry? entry = ParseLine(line);
            if (entry != null)
            {
                entries.Add(entry);
            }
        }

        return entries;
    }

    private static BranchDiffEntry? ParseLine(string line)
    {
        // Format: ==== <leftSpec> - <rightSpec> ==== <status>
        // Or:     ==== <leftSpec> - <rightSpec> ====
        // Where specs can be "//depot/path#rev" or "<none>"

        // Strip leading "==== " and find the middle " - " separator
        if (line.Length < 5) return null;

        string rest = line[5..]; // after "==== "

        // Find the trailing " ==== " or " ====" + status
        // The line ends with: ==== content | ==== identical | ==== types | ====
        int lastEqualsIdx = rest.LastIndexOf("====", StringComparison.Ordinal);
        if (lastEqualsIdx < 0) return null;

        string filePart = rest[..lastEqualsIdx].TrimEnd();
        string statusPart = rest[(lastEqualsIdx + 4)..].Trim();

        // Parse left and right from "leftSpec - rightSpec"
        int separatorIdx = filePart.IndexOf(" - ", StringComparison.Ordinal);
        if (separatorIdx < 0) return null;

        string leftSpec = filePart[..separatorIdx].Trim();
        string rightSpec = filePart[(separatorIdx + 3)..].Trim();

        bool leftNone = string.Equals(leftSpec, "<none>", StringComparison.OrdinalIgnoreCase);
        bool rightNone = string.Equals(rightSpec, "<none>", StringComparison.OrdinalIgnoreCase);

        string leftFile = leftNone ? string.Empty : StripRevision(leftSpec);
        string rightFile = rightNone ? string.Empty : StripRevision(rightSpec);

        BranchDiffEntryStatus status;
        if (leftNone)
        {
            status = BranchDiffEntryStatus.RightOnly;
        }
        else if (rightNone)
        {
            status = BranchDiffEntryStatus.LeftOnly;
        }
        else if (string.Equals(statusPart, "identical", StringComparison.OrdinalIgnoreCase))
        {
            status = BranchDiffEntryStatus.Identical;
        }
        else if (string.Equals(statusPart, "types", StringComparison.OrdinalIgnoreCase))
        {
            status = BranchDiffEntryStatus.Types;
        }
        else
        {
            // "content" or empty (for full diff2 output, content lines don't have trailing status)
            status = BranchDiffEntryStatus.Content;
        }

        return new BranchDiffEntry
        {
            LeftFile = leftFile,
            LeftSpec = leftNone ? string.Empty : leftSpec,
            RightFile = rightFile,
            RightSpec = rightNone ? string.Empty : rightSpec,
            Status = status
        };
    }

    private static string StripRevision(string spec)
    {
        int hashIdx = spec.IndexOf('#');
        int atIdx = spec.IndexOf('@');
        int cutoff = -1;

        if (hashIdx >= 0 && atIdx >= 0) cutoff = Math.Min(hashIdx, atIdx);
        else if (hashIdx >= 0) cutoff = hashIdx;
        else if (atIdx >= 0) cutoff = atIdx;

        return cutoff > 0 ? spec[..cutoff] : spec;
    }
}

/// <summary>
/// A single file entry from a <c>p4 diff2 -q -b</c> summary line.
/// </summary>
public sealed class BranchDiffEntry
{
    /// <summary>Left depot file path (no revision suffix). Empty if right-only.</summary>
    public string LeftFile { get; init; } = string.Empty;

    /// <summary>Left file spec as returned by p4 (includes #rev). Empty if right-only.</summary>
    public string LeftSpec { get; init; } = string.Empty;

    /// <summary>Right depot file path (no revision suffix). Empty if left-only.</summary>
    public string RightFile { get; init; } = string.Empty;

    /// <summary>Right file spec as returned by p4 (includes #rev). Empty if left-only.</summary>
    public string RightSpec { get; init; } = string.Empty;

    /// <summary>The diff status of this file pair.</summary>
    public BranchDiffEntryStatus Status { get; init; }
}

/// <summary>
/// Status of a file pair in a branch diff summary.
/// </summary>
public enum BranchDiffEntryStatus
{
    /// <summary>Content differs.</summary>
    Content,

    /// <summary>Files are identical.</summary>
    Identical,

    /// <summary>File only exists on the left (source) side.</summary>
    LeftOnly,

    /// <summary>File only exists on the right (target) side.</summary>
    RightOnly,

    /// <summary>File types differ.</summary>
    Types
}
