using B4U.Perforce.Records;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;

namespace B4U.Seeding.Services;

internal static class SeedCleanupPlanner
{
    public static SeedCleanupPlan Build(
        SeedSettings settings,
        SeedManifest? manifest,
        IReadOnlyList<WorkspaceRecord> existingWorkspaces,
        IReadOnlyList<UserRecord> existingUsers,
        IReadOnlyList<DepotRecord> existingDepots)
    {
        HashSet<string> workspaceNames = BuildWorkspaceSet(settings, manifest, existingWorkspaces);
        HashSet<string> userNames = BuildUserSet(settings, manifest, existingUsers);
        HashSet<string> depotNames = BuildDepotSet(settings, manifest, existingDepots);
        RemoveExcluded(workspaceNames, settings.Cleanup.ExcludedWorkspaces);
        RemoveExcluded(userNames, settings.Cleanup.ExcludedUsers);
        RemoveExcluded(depotNames, settings.Cleanup.ExcludedDepots);

        return new SeedCleanupPlan(
            [.. workspaceNames.OrderBy(static value => value, StringComparer.OrdinalIgnoreCase)],
            [.. userNames.OrderBy(static value => value, StringComparer.OrdinalIgnoreCase)],
            [.. depotNames.OrderBy(static value => value, StringComparer.OrdinalIgnoreCase)]);
    }

    private static HashSet<string> BuildWorkspaceSet(
        SeedSettings settings,
        SeedManifest? manifest,
        IReadOnlyList<WorkspaceRecord> existingWorkspaces)
    {
        HashSet<string> workspaceNames = new(StringComparer.OrdinalIgnoreCase);
        AddIfNotBlank(workspaceNames, settings.Topology.BootstrapWorkspaceName);
        AddIfNotBlank(workspaceNames, settings.Topology.ReplayWorkspaceName);
        AddIfNotBlank(workspaceNames, settings.Topology.LegacyWorkspaceName);

        if (manifest is not null)
        {
            foreach (SeedWorkspaceInfo workspace in manifest.Workspaces)
            {
                AddIfNotBlank(workspaceNames, workspace.Name);
            }

            AddIfNotBlank(workspaceNames, manifest.StreamDepot.WorkspaceName);
            AddIfNotBlank(workspaceNames, manifest.LegacyDepot.WorkspaceName);
        }

        foreach (WorkspaceRecord workspace in existingWorkspaces)
        {
            if (IsSeedWorkspace(settings, workspace))
            {
                AddIfNotBlank(workspaceNames, workspace.Client);
            }
        }

        return workspaceNames;
    }

    private static HashSet<string> BuildUserSet(
        SeedSettings settings,
        SeedManifest? manifest,
        IReadOnlyList<UserRecord> existingUsers)
    {
        HashSet<string> userNames = new(StringComparer.OrdinalIgnoreCase);

        if (manifest is not null)
        {
            foreach (string user in manifest.Users)
            {
                AddIfNotBlank(userNames, user);
            }

            foreach (SeedAuthorMapping mapping in manifest.AuthorMappings)
            {
                AddIfNotBlank(userNames, mapping.PerforceUser);
            }
        }

        foreach (UserRecord user in existingUsers)
        {
            if (IsSeedUser(settings, user))
            {
                AddIfNotBlank(userNames, user.User);
            }
        }

        return userNames;
    }

    private static HashSet<string> BuildDepotSet(
        SeedSettings settings,
        SeedManifest? manifest,
        IReadOnlyList<DepotRecord> existingDepots)
    {
        HashSet<string> depotNames = new(StringComparer.OrdinalIgnoreCase);
        AddIfNotBlank(depotNames, settings.Topology.StreamDepotName);
        AddIfNotBlank(depotNames, settings.Topology.LegacyDepotName);

        if (manifest is not null)
        {
            AddIfNotBlank(depotNames, manifest.StreamDepot.DepotName);
            AddIfNotBlank(depotNames, manifest.LegacyDepot.DepotName);
        }

        foreach (DepotRecord depot in existingDepots)
        {
            if (IsSeedDepot(settings, depot))
            {
                AddIfNotBlank(depotNames, depot.Name);
            }
        }

        return depotNames;
    }

    private static bool IsSeedWorkspace(SeedSettings settings, WorkspaceRecord workspace)
    {
        if (string.IsNullOrWhiteSpace(workspace.Client))
        {
            return false;
        }

        if (BelongsToNamePrefix(workspace.Client, settings.Namespace.Id)
            || BelongsToNamePrefix(workspace.Client, settings.Topology.StreamDepotName)
            || BelongsToNamePrefix(workspace.Client, settings.Topology.LegacyDepotName))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(workspace.Root)
            && !string.IsNullOrWhiteSpace(settings.Namespace.WorkspaceRootBase)
            && BelongsToNamePrefix(workspace.Client, settings.Namespace.Id))
        {
            string normalizedRoot = Path.GetFullPath(workspace.Root)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string normalizedBase = Path.GetFullPath(settings.Namespace.WorkspaceRootBase)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (normalizedRoot.StartsWith(normalizedBase, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return !string.IsNullOrWhiteSpace(workspace.Description)
            && workspace.Description.Contains($"Seed workspace {settings.Namespace.Id}", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSeedUser(SeedSettings settings, UserRecord user) =>
        !string.IsNullOrWhiteSpace(user.User)
        && BelongsToNamePrefix(user.User, settings.Namespace.UserPrefix);

    private static bool IsSeedDepot(SeedSettings settings, DepotRecord depot)
    {
        if (string.IsNullOrWhiteSpace(depot.Name))
        {
            return false;
        }

        if (BelongsToNamePrefix(depot.Name, settings.Namespace.Id))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(depot.Desc)
            && DescriptionContainsNamespace(depot.Desc, settings.Namespace.Id);
    }

    private static bool BelongsToNamePrefix(string value, string prefix)
    {
        if (string.IsNullOrWhiteSpace(value) || string.IsNullOrWhiteSpace(prefix))
        {
            return false;
        }

        return value.Equals(prefix, StringComparison.OrdinalIgnoreCase)
            || value.StartsWith($"{prefix}-", StringComparison.OrdinalIgnoreCase);
    }

    private static bool DescriptionContainsNamespace(string description, string namespaceId) =>
        description.Contains($"namespace {namespaceId} ", StringComparison.OrdinalIgnoreCase)
        || description.EndsWith($"namespace {namespaceId}", StringComparison.OrdinalIgnoreCase);

    private static void AddIfNotBlank(HashSet<string> values, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            values.Add(value);
        }
    }

    private static void RemoveExcluded(HashSet<string> values, IReadOnlyCollection<string> exclusions)
    {
        if (exclusions.Count == 0)
        {
            return;
        }

        foreach (string exclusion in exclusions)
        {
            if (!string.IsNullOrWhiteSpace(exclusion))
            {
                values.Remove(exclusion);
            }
        }
    }
}

internal sealed record SeedCleanupPlan(
    IReadOnlyList<string> Workspaces,
    IReadOnlyList<string> Users,
    IReadOnlyList<string> Depots);
