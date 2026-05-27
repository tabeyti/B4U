using System.Text.Json;
using System.Text.Json.Serialization;
using B4U.Seeding.Cli;

namespace B4U.Seeding.Configuration;

internal static class SeedSettingsLoader
{
    public static SeedSettings Load(string configPath, SeedCommandLineOptions options)
    {
        string fullConfigPath = Path.GetFullPath(configPath);
        if (!File.Exists(fullConfigPath))
        {
            throw new FileNotFoundException("Seed config was not found.", fullConfigPath);
        }

        string configDirectory = Path.GetDirectoryName(fullConfigPath) ?? Directory.GetCurrentDirectory();
        string json = File.ReadAllText(fullConfigPath);
        SeedSettings settings = JsonSerializer.Deserialize<SeedSettings>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
                Converters =
                {
                    new JsonStringEnumConverter()
                }
            }) ?? new SeedSettings();

        if (options.Profile.HasValue)
        {
            settings.Profile = options.Profile.Value;
        }

        ApplyDefaults(settings);
        ApplyOverrides(settings, options);
        ResolvePaths(settings, configDirectory);
        Validate(settings);
        return settings;
    }

    private static void ApplyDefaults(SeedSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Namespace.Id))
        {
            settings.Namespace.Id = "b4u-seed";
        }

        settings.Namespace.Id = NormalizeIdentifier(settings.Namespace.Id);
        settings.Namespace.UserPrefix = string.IsNullOrWhiteSpace(settings.Namespace.UserPrefix) ? settings.Namespace.Id : NormalizeIdentifier(settings.Namespace.UserPrefix);

        SeedReplaySettings replayDefaults = settings.Profile switch
        {
            SeedProfile.Smoke => new SeedReplaySettings
            {
                MaxReplayCommitCount = 12
            },
            _ => new SeedReplaySettings
            {
                MaxReplayCommitCount = 36
            }
        };

        if (settings.Replay.MaxReplayCommitCount <= 0)
        {
            settings.Replay.MaxReplayCommitCount = replayDefaults.MaxReplayCommitCount;
        }

        if (settings.GitSource.IncludePaths.Count == 0)
        {
            settings.GitSource.IncludePaths.AddRange(["Engine", "Samples", "Templates"]);
        }

        if (settings.GitSource.ExcludeGlobs.Count == 0)
        {
            settings.GitSource.ExcludeGlobs.AddRange(["**/.git/**", "**/Binaries/**", "**/Intermediate/**"]);
        }

        if (string.IsNullOrWhiteSpace(settings.Topology.StreamDepotName))
        {
            settings.Topology.StreamDepotName = $"{settings.Namespace.Id}-stream";
        }
        else
        {
            settings.Topology.StreamDepotName = NormalizeIdentifier(settings.Topology.StreamDepotName);
        }

        if (string.IsNullOrWhiteSpace(settings.Topology.LegacyDepotName))
        {
            settings.Topology.LegacyDepotName = $"{settings.Namespace.Id}-legacy";
        }
        else
        {
            settings.Topology.LegacyDepotName = NormalizeIdentifier(settings.Topology.LegacyDepotName);
        }

        settings.Topology.MainStream = BuildStreamPath(settings.Topology.StreamDepotName, settings.Topology.MainStream, "main");
        settings.Topology.DevelopmentStream = BuildStreamPath(settings.Topology.StreamDepotName, settings.Topology.DevelopmentStream, "dev");
        settings.Topology.ReleaseStream = BuildStreamPath(settings.Topology.StreamDepotName, settings.Topology.ReleaseStream, "release");
        settings.Topology.TaskStream = BuildStreamPath(settings.Topology.StreamDepotName, settings.Topology.TaskStream, "task");
        settings.Topology.VirtualStream = BuildStreamPath(settings.Topology.StreamDepotName, settings.Topology.VirtualStream, "virtual");
        settings.Topology.BootstrapWorkspaceName = string.IsNullOrWhiteSpace(settings.Topology.BootstrapWorkspaceName)
            ? $"{settings.Namespace.Id}-bootstrap"
            : NormalizeIdentifier(settings.Topology.BootstrapWorkspaceName);
        settings.Topology.ReplayWorkspaceName = string.IsNullOrWhiteSpace(settings.Topology.ReplayWorkspaceName)
            ? $"{settings.Namespace.Id}-replay"
            : NormalizeIdentifier(settings.Topology.ReplayWorkspaceName);
        settings.Topology.LegacyWorkspaceName = string.IsNullOrWhiteSpace(settings.Topology.LegacyWorkspaceName)
            ? $"{settings.Namespace.Id}-legacy-ws"
            : NormalizeIdentifier(settings.Topology.LegacyWorkspaceName);
        settings.Topology.DevelopmentWorkspaceName = string.IsNullOrWhiteSpace(settings.Topology.DevelopmentWorkspaceName)
            ? $"{settings.Namespace.Id}-dev-ws"
            : NormalizeIdentifier(settings.Topology.DevelopmentWorkspaceName);
        settings.Topology.ReleaseWorkspaceName = string.IsNullOrWhiteSpace(settings.Topology.ReleaseWorkspaceName)
            ? $"{settings.Namespace.Id}-release-ws"
            : NormalizeIdentifier(settings.Topology.ReleaseWorkspaceName);
        settings.Topology.TaskWorkspaceName = string.IsNullOrWhiteSpace(settings.Topology.TaskWorkspaceName)
            ? $"{settings.Namespace.Id}-task-ws"
            : NormalizeIdentifier(settings.Topology.TaskWorkspaceName);

        SeedVerificationSettings verificationDefaults = settings.Profile switch
        {
            SeedProfile.Smoke => new SeedVerificationSettings
            {
                MinimumReplayChanges = 4,
                MinimumDistinctSubmitters = 2,
                MinimumStreamFileCount = 100,
                MinimumLegacyFileCount = 100,
                MinimumWorkspaceCount = 6,
                MinimumUserCount = 2,
                MinimumStreamCount = 5,
                MinimumStreamScenarioChanges = 2
            },
            _ => new SeedVerificationSettings
            {
                MinimumReplayChanges = 8,
                MinimumDistinctSubmitters = 3,
                MinimumStreamFileCount = 1000,
                MinimumLegacyFileCount = 1000,
                MinimumWorkspaceCount = 6,
                MinimumUserCount = 3,
                MinimumStreamCount = 5,
                MinimumStreamScenarioChanges = 2
            }
        };

        if (settings.Verification.MinimumReplayChanges <= 0) settings.Verification.MinimumReplayChanges = verificationDefaults.MinimumReplayChanges;
        if (settings.Verification.MinimumDistinctSubmitters <= 0) settings.Verification.MinimumDistinctSubmitters = verificationDefaults.MinimumDistinctSubmitters;
        if (settings.Verification.MinimumStreamFileCount <= 0) settings.Verification.MinimumStreamFileCount = verificationDefaults.MinimumStreamFileCount;
        if (settings.Verification.MinimumLegacyFileCount <= 0) settings.Verification.MinimumLegacyFileCount = verificationDefaults.MinimumLegacyFileCount;
        if (settings.Verification.MinimumWorkspaceCount <= 0) settings.Verification.MinimumWorkspaceCount = verificationDefaults.MinimumWorkspaceCount;
        if (settings.Verification.MinimumUserCount <= 0) settings.Verification.MinimumUserCount = verificationDefaults.MinimumUserCount;
        if (settings.Verification.MinimumStreamCount <= 0) settings.Verification.MinimumStreamCount = verificationDefaults.MinimumStreamCount;
        if (settings.Verification.MinimumStreamScenarioChanges <= 0) settings.Verification.MinimumStreamScenarioChanges = verificationDefaults.MinimumStreamScenarioChanges;
    }

    private static void ApplyOverrides(SeedSettings settings, SeedCommandLineOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.Port))
        {
            settings.Connection.Port = options.Port;
        }

        if (!string.IsNullOrWhiteSpace(options.AdminUser))
        {
            settings.Connection.AdminUser = options.AdminUser;
        }

        if (!string.IsNullOrWhiteSpace(options.AdminClient))
        {
            settings.Connection.AdminClient = options.AdminClient;
        }

        if (!string.IsNullOrWhiteSpace(options.GitRepositoryPath))
        {
            settings.GitSource.RepositoryPath = options.GitRepositoryPath;
        }

        if (!string.IsNullOrWhiteSpace(options.NamespaceId))
        {
            settings.Namespace.Id = NormalizeIdentifier(options.NamespaceId);
            settings.Topology.StreamDepotName = $"{settings.Namespace.Id}-stream";
            settings.Topology.LegacyDepotName = $"{settings.Namespace.Id}-legacy";
            settings.Topology.MainStream = $"//{settings.Topology.StreamDepotName}/main";
            settings.Topology.DevelopmentStream = $"//{settings.Topology.StreamDepotName}/dev";
            settings.Topology.ReleaseStream = $"//{settings.Topology.StreamDepotName}/release";
            settings.Topology.TaskStream = $"//{settings.Topology.StreamDepotName}/task";
            settings.Topology.VirtualStream = $"//{settings.Topology.StreamDepotName}/virtual";
            settings.Topology.BootstrapWorkspaceName = $"{settings.Namespace.Id}-bootstrap";
            settings.Topology.ReplayWorkspaceName = $"{settings.Namespace.Id}-replay";
            settings.Topology.LegacyWorkspaceName = $"{settings.Namespace.Id}-legacy-ws";
            settings.Topology.DevelopmentWorkspaceName = $"{settings.Namespace.Id}-dev-ws";
            settings.Topology.ReleaseWorkspaceName = $"{settings.Namespace.Id}-release-ws";
            settings.Topology.TaskWorkspaceName = $"{settings.Namespace.Id}-task-ws";
        }

        if (!string.IsNullOrWhiteSpace(options.LowerTag))
        {
            settings.GitSource.LowerTag = options.LowerTag;
        }

        if (!string.IsNullOrWhiteSpace(options.UpperTag))
        {
            settings.GitSource.UpperTag = options.UpperTag;
        }

        if (options.HistoryMode.HasValue)
        {
            settings.GitSource.HistoryMode = options.HistoryMode.Value;
        }

        if (options.MaxReplayCommitCount.HasValue)
        {
            settings.Replay.MaxReplayCommitCount = options.MaxReplayCommitCount.Value;
        }

        if (string.IsNullOrWhiteSpace(settings.Connection.Password) && !string.IsNullOrWhiteSpace(settings.Connection.PasswordEnvVar))
        {
            settings.Connection.Password = Environment.GetEnvironmentVariable(settings.Connection.PasswordEnvVar) ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(settings.FunctionalAccount.Password)
            && !string.IsNullOrWhiteSpace(settings.FunctionalAccount.PasswordEnvVar))
        {
            settings.FunctionalAccount.Password = Environment.GetEnvironmentVariable(settings.FunctionalAccount.PasswordEnvVar) ?? string.Empty;
        }
    }

    private static void ResolvePaths(SeedSettings settings, string configDirectory)
    {
        if (string.IsNullOrWhiteSpace(settings.Namespace.WorkspaceRootBase))
        {
            settings.Namespace.WorkspaceRootBase = Path.Combine(configDirectory, ".b4u-seeding", settings.Namespace.Id, "workspaces");
        }
        else
        {
            settings.Namespace.WorkspaceRootBase = ResolvePath(configDirectory, settings.Namespace.WorkspaceRootBase);
        }

        if (!string.IsNullOrWhiteSpace(settings.GitSource.RepositoryPath))
        {
            settings.GitSource.RepositoryPath = ResolvePath(configDirectory, settings.GitSource.RepositoryPath);
        }

        if (string.IsNullOrWhiteSpace(settings.Output.Directory))
        {
            settings.Output.Directory = Path.Combine(configDirectory, ".b4u-seeding", settings.Namespace.Id, "reports");
        }
        else
        {
            settings.Output.Directory = ResolvePath(configDirectory, settings.Output.Directory);
        }
    }

    private static void Validate(SeedSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Connection.Port))
        {
            throw new InvalidOperationException("Connection.Port is required.");
        }

        if (string.IsNullOrWhiteSpace(settings.Connection.AdminUser))
        {
            throw new InvalidOperationException("Connection.AdminUser is required.");
        }

        if (string.IsNullOrWhiteSpace(settings.Connection.AdminClient))
        {
            throw new InvalidOperationException("Connection.AdminClient is required.");
        }

        if (string.IsNullOrWhiteSpace(settings.GitSource.RepositoryPath))
        {
            throw new InvalidOperationException("GitSource.RepositoryPath is required.");
        }

        if (!Directory.Exists(settings.GitSource.RepositoryPath))
        {
            throw new InvalidOperationException($"Git repository path does not exist: {settings.GitSource.RepositoryPath}");
        }

        if (string.IsNullOrWhiteSpace(settings.GitSource.LowerTag))
        {
            throw new InvalidOperationException("GitSource.LowerTag is required.");
        }

        if (string.IsNullOrWhiteSpace(settings.GitSource.UpperTag))
        {
            throw new InvalidOperationException("GitSource.UpperTag is required.");
        }

        if (settings.GitSource.HistoryMode == SeedHistoryMode.SampledReplay && settings.Replay.MaxReplayCommitCount <= 0)
        {
            throw new InvalidOperationException("Replay.MaxReplayCommitCount must be greater than zero for sampled replay.");
        }

        if (string.Equals(settings.Topology.StreamDepotName, settings.Topology.LegacyDepotName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Stream and legacy depot names must be distinct.");
        }
    }

    private static string ResolvePath(string baseDirectory, string path) =>
        Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(baseDirectory, path));

    private static string BuildStreamPath(string depotName, string configuredPath, string defaultStreamName) =>
        string.IsNullOrWhiteSpace(configuredPath)
            ? $"//{depotName}/{defaultStreamName}"
            : configuredPath;

    private static string NormalizeIdentifier(string value)
    {
        Span<char> buffer = stackalloc char[value.Length];
        int written = 0;
        foreach (char c in value.ToLowerInvariant())
        {
            if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-')
            {
                buffer[written++] = c;
            }
            else if (c == '_' || c == ' ' || c == '.')
            {
                buffer[written++] = '-';
            }
        }

        string normalized = new string(buffer[..written]).Trim('-');
        return string.IsNullOrWhiteSpace(normalized) ? "b4u-seed" : normalized;
    }
}
