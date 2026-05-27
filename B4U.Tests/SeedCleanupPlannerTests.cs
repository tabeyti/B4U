using B4U.Perforce.Records;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using B4U.Seeding.Services;

namespace B4U.Tests;

public sealed class SeedCleanupPlannerTests
{
    [Fact]
    public void Build_CombinesManifestAndNamespaceMatches()
    {
        SeedSettings settings = CreateSettings();
        SeedManifest manifest = new()
        {
            Users = ["manifest-user"],
            Workspaces =
            [
                new SeedWorkspaceInfo { Name = "manifest-ws" }
            ],
            StreamDepot = new SeedDepotManifest
            {
                DepotName = "manifest-stream",
                WorkspaceName = "manifest-stream-ws"
            },
            LegacyDepot = new SeedDepotManifest
            {
                DepotName = "manifest-legacy",
                WorkspaceName = "manifest-legacy-ws"
            },
            AuthorMappings =
            [
                new SeedAuthorMapping { PerforceUser = "author-user" }
            ]
        };

        WorkspaceRecord[] workspaces =
        [
            new() { Client = "b4u-functional-bootstrap", Root = Path.Combine(settings.Namespace.WorkspaceRootBase, "b4u-functional-bootstrap") },
            new() { Client = "other-client", Description = "Seed workspace copied by cleanup test" },
            new() { Client = "b4u-functional-release", Description = "Seed workspace b4u-functional-release" }
        ];

        UserRecord[] users =
        [
            new() { User = "b4u-functional-alice" },
            new() { User = "other-user" }
        ];

        DepotRecord[] depots =
        [
            new() { Name = "b4u-functional-stream", Desc = "B4U stream seed depot for namespace b4u-functional" },
            new() { Name = "external-depot" }
        ];

        SeedCleanupPlan plan = SeedCleanupPlanner.Build(settings, manifest, workspaces, users, depots);

        Assert.Contains("manifest-ws", plan.Workspaces);
        Assert.Contains("manifest-stream-ws", plan.Workspaces);
        Assert.Contains("manifest-legacy-ws", plan.Workspaces);
        Assert.Contains("b4u-functional-bootstrap", plan.Workspaces);
        Assert.Contains("b4u-functional-release", plan.Workspaces);
        Assert.DoesNotContain("other-client", plan.Workspaces);

        Assert.Contains("manifest-user", plan.Users);
        Assert.Contains("author-user", plan.Users);
        Assert.Contains("b4u-functional-alice", plan.Users);
        Assert.DoesNotContain("other-user", plan.Users);

        Assert.Contains("manifest-stream", plan.Depots);
        Assert.Contains("manifest-legacy", plan.Depots);
        Assert.Contains("b4u-functional-stream", plan.Depots);
        Assert.DoesNotContain("external-depot", plan.Depots);
    }

    [Fact]
    public void Build_AppliesConfiguredExclusions()
    {
        SeedSettings settings = CreateSettings();
        settings.Cleanup.ExcludedWorkspaces.Add("b4u-functional-replay");
        settings.Cleanup.ExcludedUsers.Add("b4u-functional-bob");
        settings.Cleanup.ExcludedDepots.Add("b4u-functional-legacy");

        WorkspaceRecord[] workspaces =
        [
            new() { Client = "b4u-functional-replay" },
            new() { Client = "b4u-functional-bootstrap" }
        ];

        UserRecord[] users =
        [
            new() { User = "b4u-functional-bob" },
            new() { User = "b4u-functional-alice" }
        ];

        DepotRecord[] depots =
        [
            new() { Name = "b4u-functional-legacy" },
            new() { Name = "b4u-functional-stream" }
        ];

        SeedCleanupPlan plan = SeedCleanupPlanner.Build(settings, manifest: null, workspaces, users, depots);

        Assert.DoesNotContain("b4u-functional-replay", plan.Workspaces);
        Assert.Contains("b4u-functional-bootstrap", plan.Workspaces);
        Assert.DoesNotContain("b4u-functional-bob", plan.Users);
        Assert.Contains("b4u-functional-alice", plan.Users);
        Assert.DoesNotContain("b4u-functional-legacy", plan.Depots);
        Assert.Contains("b4u-functional-stream", plan.Depots);
    }

    [Fact]
    public void Build_WithoutManifest_FallsBackToNamespaceScopedServerObjects()
    {
        SeedSettings settings = CreateSettings();

        WorkspaceRecord[] workspaces =
        [
            new() { Client = "b4u-functional-replay" },
            new() { Client = "b4u-functional2-replay" },
            new() { Client = "outside-client", Root = "C:\\outside" }
        ];

        UserRecord[] users =
        [
            new() { User = "b4u-functional-bob" },
            new() { User = "admin" }
        ];

        DepotRecord[] depots =
        [
            new() { Name = "b4u-functional-legacy" },
            new() { Name = "b4u-functional2-legacy", Desc = "B4U legacy merge source depot for namespace b4u-functional2" },
            new() { Name = "shared" }
        ];

        SeedCleanupPlan plan = SeedCleanupPlanner.Build(settings, manifest: null, workspaces, users, depots);

        Assert.Contains(settings.Topology.BootstrapWorkspaceName, plan.Workspaces);
        Assert.Contains(settings.Topology.ReplayWorkspaceName, plan.Workspaces);
        Assert.Contains(settings.Topology.LegacyWorkspaceName, plan.Workspaces);
        Assert.Contains("b4u-functional-bob", plan.Users);
        Assert.DoesNotContain("admin", plan.Users);
        Assert.Contains(settings.Topology.StreamDepotName, plan.Depots);
        Assert.Contains(settings.Topology.LegacyDepotName, plan.Depots);
        Assert.DoesNotContain("b4u-functional2-replay", plan.Workspaces);
        Assert.DoesNotContain("b4u-functional2-legacy", plan.Depots);
        Assert.DoesNotContain("shared", plan.Depots);
    }

    [Fact]
    public void OrderStreamsForRemoval_ReturnsChildrenBeforeParents()
    {
        StreamRecord[] streams =
        [
            new() { Stream = "//b4u-functional/main", Parent = "none" },
            new() { Stream = "//b4u-functional/release", Parent = "//b4u-functional/main" },
            new() { Stream = "//b4u-functional/release-task", Parent = "//b4u-functional/release" },
            new() { Stream = "//b4u-functional/dev", Parent = "//b4u-functional/main" }
        ];

        IReadOnlyList<StreamRecord> ordered = CleanupRunner.OrderStreamsForRemoval(streams);

        Assert.True(IndexOf(ordered, "//b4u-functional/release-task") < IndexOf(ordered, "//b4u-functional/release"));
        Assert.True(IndexOf(ordered, "//b4u-functional/release") < IndexOf(ordered, "//b4u-functional/main"));
        Assert.True(IndexOf(ordered, "//b4u-functional/dev") < IndexOf(ordered, "//b4u-functional/main"));
    }

    private static SeedSettings CreateSettings() =>
        new()
        {
            Namespace = new SeedNamespaceSettings
            {
                Id = "b4u-functional",
                UserPrefix = "b4u-functional",
                WorkspaceRootBase = "C:\\seed\\workspaces"
            },
            Topology = new SeedTopologySettings
            {
                StreamDepotName = "b4u-functional-stream",
                LegacyDepotName = "b4u-functional-legacy",
                BootstrapWorkspaceName = "b4u-functional-bootstrap",
                ReplayWorkspaceName = "b4u-functional-replay",
                LegacyWorkspaceName = "b4u-functional-legacy-ws"
            }
        };

    private static int IndexOf(IReadOnlyList<StreamRecord> streams, string streamName)
    {
        for (int i = 0; i < streams.Count; i++)
        {
            if (string.Equals(streams[i].Stream, streamName, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }
}
