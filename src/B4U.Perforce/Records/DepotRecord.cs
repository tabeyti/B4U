namespace B4U.Perforce.Records;

public class DepotRecord
{
    public string Name { get; set; } = string.Empty;   // "name"
    public string Type { get; set; } = string.Empty;   // "type" e.g., local, stream, remote, spec, archive, unload, tangent, graph
    public string Map  { get; set; } = string.Empty;   // "map" e.g., UE5/...
    public string Desc { get; set; } = string.Empty;   // "desc"
    public long   Time { get; set; }                  // "time" (unix seconds)

    // optional: shown for some servers (e.g., stream depth)
    public int? Depth { get; set; }                    // "depth"
}

