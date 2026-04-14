using System.Text.Json.Serialization;
using B4U.Perforce.Json;

namespace B4U.Perforce.Records;

public class DescribeRecord
{
    public string User { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Change { get; set; } = string.Empty;
    public string Desc { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public long Time { get; set; }
    public string Path { get; set; } = string.Empty;

    [JsonIgnore]
    public DateTime DateTime => DateTimeOffset.FromUnixTimeSeconds(Time).LocalDateTime;

    [IndexedComposite]
    public IReadOnlyList<DescribeFile> Files { get; set; } = [];
}

public class DescribeFile
{
    [IndexedPrefixAttribute("rev")] public string Rev { get; set; } = "";
    [IndexedPrefixAttribute("fileSize")] public long FileSize { get; set; }
    [IndexedPrefixAttribute("depotFile")] public string DepotFile { get; set; } = "";
    [IndexedPrefixAttribute("action")] public string Action { get; set; } = "";
    [IndexedPrefixAttribute("type")] public string FileType { get; set; } = "";
}