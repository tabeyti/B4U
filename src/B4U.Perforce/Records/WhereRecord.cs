namespace B4U.Perforce.Records;

/// <summary>
/// Record representing the result of a "p4 where" command.
/// Maps depot paths to client/local paths.
/// </summary>
public class WhereRecord
{
    /// <summary>
    /// The depot path (e.g., //depot/main/file.txt)
    /// </summary>
    public string DepotFile { get; set; } = string.Empty;

    /// <summary>
    /// The client path (e.g., //client/main/file.txt)
    /// </summary>
    public string ClientFile { get; set; } = string.Empty;

    /// <summary>
    /// The local filesystem path (e.g., C:\workspace\main\file.txt)
    /// </summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>
    /// If true, the path is unmapped (excluded from the client view).
    /// </summary>
    public bool Unmap { get; set; }
}
