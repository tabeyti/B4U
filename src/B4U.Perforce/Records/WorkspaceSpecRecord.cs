namespace B4U.Perforce.Records;

/// <summary>
/// Represents a Perforce workspace (client) form specification.
/// </summary>
public class WorkspaceSpecRecord
{
    public string Client { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public string Root { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Stream { get; set; } = string.Empty;
    public string Options { get; set; } = string.Empty;
    public string SubmitOptions { get; set; } = string.Empty;
    public string LineEnd { get; set; } = string.Empty;
    public string ViewText { get; set; } = string.Empty;
}

/// <summary>
/// Result of saving a workspace spec.
/// </summary>
public class WorkspaceSaveResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
}
