using B4U.Seeding.Cli;
using B4U.Seeding.Configuration;

namespace B4U.Tests;

public sealed class SeedSettingsLoaderTests
{
    [Fact]
    public void Load_AppliesDefaultsOverridesAndResolvesRelativePaths()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"b4u-seed-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        string repoPath = Path.Combine(tempRoot, "repo");
        Directory.CreateDirectory(repoPath);

        try
        {
            string configPath = Path.Combine(tempRoot, "seedsettings.json");
            File.WriteAllText(
                configPath,
                """
                {
                  "connection": {
                    "port": "perforce:1666",
                    "adminUser": "seed-admin",
                    "adminClient": "seed-bootstrap"
                  },
                  "namespace": {
                    "id": "My Seed Namespace"
                  },
                  "gitSource": {
                    "lowerTag": "5.5.0-release",
                    "upperTag": "5.7.4-release"
                  }
                }
                """);

            SeedSettings settings = SeedSettingsLoader.Load(
                configPath,
                new SeedCommandLineOptions
                {
                    Verb = SeedVerb.Seed,
                    ConfigPath = configPath,
                    GitRepositoryPath = "repo",
                    Profile = SeedProfile.Smoke
                });

            Assert.Equal("my-seed-namespace", settings.Namespace.Id);
            Assert.Equal("my-seed-namespace-stream", settings.Topology.StreamDepotName);
            Assert.Equal("my-seed-namespace-legacy", settings.Topology.LegacyDepotName);
            Assert.Equal("//my-seed-namespace-stream/main", settings.Topology.MainStream);
            Assert.Equal(repoPath, settings.GitSource.RepositoryPath);
            Assert.True(Path.IsPathRooted(settings.Namespace.WorkspaceRootBase));
            Assert.True(Path.IsPathRooted(settings.Output.Directory));
            Assert.Equal(12, settings.Replay.MaxReplayCommitCount);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void Load_ParsesProfileEnumFromConfigString()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"b4u-seed-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            string configPath = Path.Combine(tempRoot, "seedsettings.json");
            File.WriteAllText(
                configPath,
                """
                {
                  "profile": "Smoke",
                  "connection": {
                    "port": "perforce:1666",
                    "adminUser": "seed-admin",
                    "adminClient": "seed-bootstrap"
                  },
                  "gitSource": {
                    "repositoryPath": ".",
                    "lowerTag": "5.5.0-release",
                    "upperTag": "5.7.4-release"
                  }
                }
                """);

            SeedSettings settings = SeedSettingsLoader.Load(
                configPath,
                new SeedCommandLineOptions
                {
                    Verb = SeedVerb.Seed,
                    ConfigPath = configPath
                });

            Assert.Equal(SeedProfile.Smoke, settings.Profile);
            Assert.Equal(12, settings.Replay.MaxReplayCommitCount);
            Assert.Equal(4, settings.Verification.MinimumReplayChanges);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
}
