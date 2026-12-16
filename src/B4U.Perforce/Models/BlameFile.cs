namespace B4U.Perforce.Models;

/// <summary>
/// Annotated source file content and per-line blame metadata.
/// </summary>
public sealed class BlameFile
{
    public string FileSpec { get; init; } = string.Empty;
    public string DepotFile { get; init; } = string.Empty;
    public string Extension { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public IReadOnlyList<BlameLine> Lines { get; init; } = [];
}
