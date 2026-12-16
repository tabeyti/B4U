using System.Text.Json.Serialization;

namespace B4U.Perforce.Records;

public class FStatRecord
{
    public bool IsDirectory => !string.IsNullOrEmpty(Dir);

    public string Dir { get; set; } = string.Empty;

    /// <summary>
    /// File path in the format of //workspace_name/path/to/file.txt
    /// </summary>
    [JsonPropertyName("clientFile")]
    public string ClientFile { get; set; } = string.Empty;

    /// <summary>
    /// File path in the format of //depot/path/to/file.txt
    /// </summary>
    [JsonPropertyName("depotFile")]
    public string DepotFile { get; set; } = string.Empty;

    [JsonPropertyName("digest")]
    public string Digest { get; set; } = string.Empty;

    [JsonPropertyName("effectiveComponentType")]
    public string EffectiveComponentType { get; set; } = string.Empty;

    [JsonPropertyName("fileSize")]
    public long FileSize { get; set; }

    [JsonPropertyName("haveRev")]
    public int HaveRev { get; set; }

    /// <summary>
    /// The revision number the file is opened at (for opened/shelved files).
    /// This is the base revision that the edit/shelve is based on.
    /// </summary>
    [JsonPropertyName("rev")]
    public int Rev { get; set; }

    [JsonPropertyName("headAction")]
    public string HeadAction { get; set; } = string.Empty;

    [JsonPropertyName("headChange")]
    public int HeadChange { get; set; }

    // Perforce timestamps are Unix-epoch seconds → use long
    [JsonPropertyName("headModTime")]
    public long HeadModTime { get; set; }

    [JsonPropertyName("headRev")]
    public int HeadRev { get; set; }

    [JsonPropertyName("headTime")]
    public long HeadTime { get; set; }

    [JsonPropertyName("headType")]
    public string HeadType { get; set; } = string.Empty;

    [JsonPropertyName("isMapped")]
    public string IsMapped { get; set; } = string.Empty;

    /// <summary>
    /// File path in the format of D:/workspace/path/to/file.txt
    /// </summary>
    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("pathPermissions")]
    public string PathPermissions { get; set; } = string.Empty;

    [JsonPropertyName("pathSource")]
    public string PathSource { get; set; } = string.Empty;

    [JsonPropertyName("pathType")]
    public string PathType { get; set; } = string.Empty;

    /// <summary>
    /// The action the file is opened for (edit, add, delete, etc.) if opened by the current user.
    /// Empty if the file is not opened.
    /// </summary>
    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    /// <summary>
    /// The changelist number the file is opened in (if opened).
    /// </summary>
    [JsonPropertyName("change")]
    public string Change { get; set; } = string.Empty;

    /// <summary>
    /// Whether the file needs resolve (unresolved).
    /// </summary>
    [JsonPropertyName("unresolved")]
    public string Unresolved { get; set; } = string.Empty;
}
