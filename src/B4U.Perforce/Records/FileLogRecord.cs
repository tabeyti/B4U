using B4U.Perforce.Json;
using System.Collections.Generic;

namespace B4U.Perforce.Records;

public class FileLogRecord
{
    public string DepotFile { get; set; } = string.Empty;

    [IndexedPrefix("rev")]
    public IReadOnlyList<long> Revisions { get; set; } = [];

    [IndexedPrefix("action")]
    public IReadOnlyList<string> Actions { get; set; } = [];

    [IndexedPrefix("change")]
    public IReadOnlyList<long> Changes { get; set; } = [];

    [IndexedPrefix("time")]
    public IReadOnlyList<long> Times { get; set; } = [];

    [IndexedPrefix("desc")]
    public IReadOnlyList<string> Descriptions { get; set; } = [];

    [IndexedPrefix("user")]
    public IReadOnlyList<string> Users { get; set; } = [];

    [IndexedPrefix("type")]
    public IReadOnlyList<string> FileTypes { get; set; } = [];

    /// <summary>
    /// Gets integration records embedded in tagged filelog fields such as <c>file0,0</c> and <c>how0,0</c>.
    /// </summary>
    [IndexedNestedComposite]
    public IReadOnlyList<FileLogIntegrationRecord> Integrations { get; set; } = [];
}

/// <summary>
/// Represents one integration relationship embedded in a tagged filelog revision entry.
/// </summary>
public sealed class FileLogIntegrationRecord
{
    /// <summary>
    /// Gets the zero-based filelog revision index that owns this integration relationship.
    /// </summary>
    public int RevisionIndex { get; set; }

    /// <summary>
    /// Gets the zero-based integration index within the owning filelog revision.
    /// </summary>
    public int IntegrationIndex { get; set; }

    /// <summary>
    /// Gets the related depot file path from the <c>fileN,M</c> field.
    /// </summary>
    [IndexedPrefix("file")]
    public string File { get; set; } = string.Empty;

    /// <summary>
    /// Gets the relationship description from the <c>howN,M</c> field.
    /// </summary>
    [IndexedPrefix("how")]
    public string How { get; set; } = string.Empty;

    /// <summary>
    /// Gets the starting related revision spec from the <c>srevN,M</c> field.
    /// </summary>
    [IndexedPrefix("srev")]
    public string StartRevision { get; set; } = string.Empty;

    /// <summary>
    /// Gets the ending related revision spec from the <c>erevN,M</c> field.
    /// </summary>
    [IndexedPrefix("erev")]
    public string EndRevision { get; set; } = string.Empty;
}

