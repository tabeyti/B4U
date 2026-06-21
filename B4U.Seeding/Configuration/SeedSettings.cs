namespace B4U.Seeding.Configuration;

public enum SeedVerb
{
    Seed,
    Verify,
    Cleanup,
    ResolveFixture,
    RevisionGraphFixture,
    ProjectFixture
}

public enum SeedProfile
{
    Smoke,
    Full
}

public enum SeedHistoryMode
{
    SampledReplay,
    FullReplay
}

public enum SeedCommitSelectionStrategy
{
    EvenSpacing,
    ContiguousFromStart
}

public enum SeedAuthorMode
{
    PreserveNames
}

public sealed class SeedSettings
{
    public SeedProfile Profile { get; set; } = SeedProfile.Full;
    public SeedConnectionSettings Connection { get; set; } = new();
    public SeedFunctionalAccountSettings FunctionalAccount { get; set; } = new();
    public SeedNamespaceSettings Namespace { get; set; } = new();
    public SeedGitSourceSettings GitSource { get; set; } = new();
    public SeedTopologySettings Topology { get; set; } = new();
    public SeedReplaySettings Replay { get; set; } = new();
    public SeedVerificationSettings Verification { get; set; } = new();
    public SeedCleanupSettings Cleanup { get; set; } = new();
    public SeedOutputSettings Output { get; set; } = new();
}

public sealed class SeedFunctionalAccountSettings
{
    public string User { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string PasswordEnvVar { get; set; } = string.Empty;
}

public sealed class SeedConnectionSettings
{
    public string Port { get; set; } = string.Empty;
    public string AdminUser { get; set; } = string.Empty;
    public string AdminClient { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string PasswordEnvVar { get; set; } = string.Empty;
}

public sealed class SeedNamespaceSettings
{
    public string Id { get; set; } = "b4u-seed";
    public string UserPrefix { get; set; } = string.Empty;
    public string WorkspaceRootBase { get; set; } = string.Empty;
}

public sealed class SeedGitSourceSettings
{
    public string RepositoryPath { get; set; } = string.Empty;
    public string LowerTag { get; set; } = string.Empty;
    public string UpperTag { get; set; } = string.Empty;
    public SeedHistoryMode HistoryMode { get; set; } = SeedHistoryMode.SampledReplay;
    public List<string> IncludePaths { get; set; } = [];
    public List<string> ExcludeGlobs { get; set; } = [];
}

public sealed class SeedTopologySettings
{
    public string StreamDepotName { get; set; } = string.Empty;
    public string LegacyDepotName { get; set; } = string.Empty;
    public string MainStream { get; set; } = string.Empty;
    public string DevelopmentStream { get; set; } = string.Empty;
    public string ReleaseStream { get; set; } = string.Empty;
    public string TaskStream { get; set; } = string.Empty;
    public string VirtualStream { get; set; } = string.Empty;
    public string BootstrapWorkspaceName { get; set; } = string.Empty;
    public string ReplayWorkspaceName { get; set; } = string.Empty;
    public string LegacyWorkspaceName { get; set; } = string.Empty;
    public string DevelopmentWorkspaceName { get; set; } = string.Empty;
    public string ReleaseWorkspaceName { get; set; } = string.Empty;
    public string TaskWorkspaceName { get; set; } = string.Empty;
}

public sealed class SeedReplaySettings
{
    public int MaxReplayCommitCount { get; set; }
    public SeedCommitSelectionStrategy CommitSelectionStrategy { get; set; } = SeedCommitSelectionStrategy.ContiguousFromStart;
    public SeedAuthorMode AuthorMode { get; set; } = SeedAuthorMode.PreserveNames;
}

public sealed class SeedVerificationSettings
{
    public int MinimumReplayChanges { get; set; }
    public int MinimumDistinctSubmitters { get; set; }
    public int MinimumStreamFileCount { get; set; }
    public int MinimumLegacyFileCount { get; set; }
    public int MinimumWorkspaceCount { get; set; }
    public int MinimumUserCount { get; set; }
    public int MinimumStreamCount { get; set; }
    public int MinimumStreamScenarioChanges { get; set; }
}

public sealed class SeedCleanupSettings
{
    public List<string> ExcludedWorkspaces { get; set; } = [];
    public List<string> ExcludedUsers { get; set; } = [];
    public List<string> ExcludedDepots { get; set; } = [];
}

public sealed class SeedOutputSettings
{
    public string Directory { get; set; } = string.Empty;
}
