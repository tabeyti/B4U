using System;
using System.IO;
using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

/// <summary>
/// Preview record returned by <c>p4 status</c> for offline reconcile scans.
/// </summary>
public sealed class ReconcilePreviewRecord
{
    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("change")]
    public string Change { get; set; } = string.Empty;

    [JsonPropertyName("clientFile")]
    public string ClientFile { get; set; } = string.Empty;

    [JsonPropertyName("depotFile")]
    public string DepotFile { get; set; } = string.Empty;

    [JsonPropertyName("haveRev")]
    public string HaveRev { get; set; } = string.Empty;

    [JsonPropertyName("movedFile")]
    public string MovedFile { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("rev")]
    public string Rev { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Gets the best available local path for the reconcile item.
    /// </summary>
    [JsonIgnore]
    public string LocalPath =>
        !string.IsNullOrWhiteSpace(Path) ? Path : ClientFile;

    /// <summary>
    /// Gets the local file name.
    /// </summary>
    [JsonIgnore]
    public string FileName =>
        string.IsNullOrWhiteSpace(LocalPath) ? string.Empty : System.IO.Path.GetFileName(LocalPath);

    /// <summary>
    /// Gets the parent folder for the local path.
    /// </summary>
    [JsonIgnore]
    public string Folder =>
        string.IsNullOrWhiteSpace(LocalPath) ? string.Empty : System.IO.Path.GetDirectoryName(LocalPath) ?? string.Empty;

    /// <summary>
    /// Gets a normalized reconcile category for filtering and summaries.
    /// </summary>
    [JsonIgnore]
    public string Category
    {
        get
        {
            if (Action.StartsWith("move/", StringComparison.OrdinalIgnoreCase))
            {
                return "Move";
            }

            if (Action.Contains("add", StringComparison.OrdinalIgnoreCase))
            {
                return "Add";
            }

            if (Action.Contains("delete", StringComparison.OrdinalIgnoreCase))
            {
                return "Delete";
            }

            if (Action.Contains("edit", StringComparison.OrdinalIgnoreCase))
            {
                return "Edit";
            }

            return "Other";
        }
    }
}
