using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

/// <summary>
/// Represents a resolve record from <c>p4 resolve -n</c> JSON output.
/// </summary>
public sealed class ResolveRecord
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
}
