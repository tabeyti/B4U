namespace B4U.Seeding.Models;

public sealed class SeedManifest
{
    public string NamespaceId { get; set; } = string.Empty;
    public string RepositoryPath { get; set; } = string.Empty;
    public string LowerTag { get; set; } = string.Empty;
    public string UpperTag { get; set; } = string.Empty;
    public string LowerTagCommit { get; set; } = string.Empty;
    public string UpperTagCommit { get; set; } = string.Empty;
    public string HistoryMode { get; set; } = string.Empty;
    public SeedDepotManifest StreamDepot { get; set; } = new();
    public SeedDepotManifest LegacyDepot { get; set; } = new();
    public List<SeedAuthorMapping> AuthorMappings { get; set; } = [];
    public List<string> Users { get; set; } = [];
    public List<SeedWorkspaceInfo> Workspaces { get; set; } = [];
    public List<SeedStreamInfo> Streams { get; set; } = [];
    public List<ReplayedCommitManifestEntry> ReplayedCommits { get; set; } = [];
    public List<string> SubmittedChanges { get; set; } = [];
    public List<SeedStreamChangeEntry> StreamChanges { get; set; } = [];
    public string StreamFocusFile { get; set; } = string.Empty;
    public string LegacyFocusFile { get; set; } = string.Empty;
    public string MergeSourcePath { get; set; } = string.Empty;
    public string MergeTargetPath { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class SeedDepotManifest
{
    public string DepotName { get; set; } = string.Empty;
    public string DepotType { get; set; } = string.Empty;
    public string MainStream { get; set; } = string.Empty;
    public string WorkspaceName { get; set; } = string.Empty;
    public string WorkspaceRoot { get; set; } = string.Empty;
    public int FileCount { get; set; }
}

public sealed class SeedAuthorMapping
{
    public string GitAuthorName { get; set; } = string.Empty;
    public string GitAuthorEmail { get; set; } = string.Empty;
    public string PerforceUser { get; set; } = string.Empty;
}

public sealed class ReplayedCommitManifestEntry
{
    public string CommitSha { get; set; } = string.Empty;
    public string ShortSha { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string GitAuthorName { get; set; } = string.Empty;
    public string PerforceUser { get; set; } = string.Empty;
    public DateTimeOffset CommittedAtUtc { get; set; }
    public string SubmittedChangeId { get; set; } = string.Empty;
    public int ChangedPathCount { get; set; }
}

public sealed class SeedWorkspaceInfo
{
    public string Name { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Root { get; set; } = string.Empty;
    public string Depot { get; set; } = string.Empty;
    public string Stream { get; set; } = string.Empty;
}

public sealed class SeedStreamInfo
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Parent { get; set; } = string.Empty;
    public string WorkspaceName { get; set; } = string.Empty;
    public string WorkspaceRoot { get; set; } = string.Empty;
}

public sealed class SeedStreamChangeEntry
{
    public string Stream { get; set; } = string.Empty;
    public string WorkspaceName { get; set; } = string.Empty;
    public string SubmittedChangeId { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string PerforceUser { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}
