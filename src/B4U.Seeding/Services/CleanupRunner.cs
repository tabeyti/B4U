using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using Serilog;

namespace B4U.Seeding.Services;

internal sealed class CleanupRunner : SeederRunnerBase
{
    public CleanupRunner(SeedSettings settings, ILogger logger)
        : base(settings, logger)
    {
    }

    public async Task<SeedReport> RunAsync(bool dryRun)
    {
        SeedReport report = CreateReport("cleanup");

        try
        {
            SeedManifest? manifest = await LoadManifestAsync().ConfigureAwait(false);
            if (manifest is not null
                && !string.Equals(manifest.NamespaceId, Settings.Namespace.Id, StringComparison.OrdinalIgnoreCase))
            {
                manifest = null;
            }

            PerforceService bootstrap = await Factory.CreateBootstrapAsync().ConfigureAwait(false);
            IReadOnlyList<WorkspaceRecord> existingWorkspaces = await bootstrap.WorkspacesAsync().ConfigureAwait(false);
            IReadOnlyList<UserRecord> existingUsers = await bootstrap.UsersAsync().ConfigureAwait(false);
            IReadOnlyList<DepotRecord> existingDepots = await bootstrap.DepotsAsync().ConfigureAwait(false);
            SeedCleanupPlan plan = SeedCleanupPlanner.Build(Settings, manifest, existingWorkspaces, existingUsers, existingDepots);
            HashSet<string> existingWorkspaceNames = existingWorkspaces.Select(static workspace => workspace.Client).ToHashSet(StringComparer.OrdinalIgnoreCase);
            HashSet<string> existingUserNames = existingUsers.Select(static user => user.User).ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (dryRun)
            {
                report.Metrics.Add(new SeedMetric { Name = "Planned workspace cleanup", Value = plan.Workspaces.Count.ToString() });
                report.Metrics.Add(new SeedMetric { Name = "Planned user cleanup", Value = plan.Users.Count.ToString() });
                report.Metrics.Add(new SeedMetric { Name = "Planned depot cleanup", Value = plan.Depots.Count.ToString() });
                report.Issues.Add(new SeedIssue { Severity = "info", Message = "Dry run completed without mutating the server." });
                report.Success = true;
                return report;
            }

            Dictionary<string, PerforceService> workspaceServices = new(StringComparer.OrdinalIgnoreCase);
            foreach (string workspaceName in plan.Workspaces.Where(workspaceName =>
                existingWorkspaces.Any(existing => string.Equals(existing.Client, workspaceName, StringComparison.OrdinalIgnoreCase))))
            {
                PerforceService service = await Factory.CreateAuthenticatedAsync(workspaceName).ConfigureAwait(false);
                workspaceServices[workspaceName] = service;
                await service.RevertAsync([$"//{workspaceName}/..."]).ConfigureAwait(false);
            }

            IReadOnlyList<ChangeRecord> pendingChanges = await LoadPendingChangesAsync(bootstrap, plan).ConfigureAwait(false);
            foreach (ChangeRecord change in pendingChanges.Where(change => workspaceServices.ContainsKey(change.Client)))
            {
                PerforceService service = workspaceServices[change.Client];
                if (!string.Equals(change.Change, "default", StringComparison.OrdinalIgnoreCase))
                {
                    await service.DeleteAllShelvedFilesAsync(change.Change).ConfigureAwait(false);
                    _ = await service.DeleteChangesAsync([change.Change]).ConfigureAwait(false);
                }
            }

            foreach (string workspaceName in plan.Workspaces.Where(existingWorkspaceNames.Contains))
            {
                _ = await bootstrap.DeleteWorkspaceAsync(workspaceName).ConfigureAwait(false);
            }

            await CleanupDepotsAsync(bootstrap, plan.Depots).ConfigureAwait(false);

            foreach (string userName in plan.Users.Where(existingUserNames.Contains))
            {
                _ = await bootstrap.DeleteUserAsync(userName).ConfigureAwait(false);
            }

            DeletePlannedWorkspaceDirectories(plan.Workspaces);

            if (File.Exists(ManifestPath))
            {
                File.Delete(ManifestPath);
            }

            report.Metrics.Add(new SeedMetric { Name = "Deleted workspaces", Value = plan.Workspaces.Count.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Deleted users", Value = plan.Users.Count.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Deleted depots", Value = plan.Depots.Count.ToString() });
            report.Success = true;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Cleanup run failed");
            report.Issues.Add(new SeedIssue { Severity = "error", Message = ex.Message });
            report.Success = false;
        }
        finally
        {
            await WriteReportAsync(report).ConfigureAwait(false);
        }

        return report;
    }

    private async Task<IReadOnlyList<ChangeRecord>> LoadPendingChangesAsync(PerforceService bootstrap, SeedCleanupPlan plan)
    {
        HashSet<string> workspaceNames = [.. plan.Workspaces];
        HashSet<string> userNames = new(StringComparer.OrdinalIgnoreCase)
        {
            Settings.Connection.AdminUser
        };

        foreach (string userName in plan.Users)
        {
            if (!string.IsNullOrWhiteSpace(userName))
            {
                userNames.Add(userName);
            }
        }

        Dictionary<string, ChangeRecord> changes = new(StringComparer.OrdinalIgnoreCase);
        foreach (string userName in userNames)
        {
            IReadOnlyList<ChangeRecord> pendingChanges = await bootstrap.GetPendingChangesForUserAsync(userName).ConfigureAwait(false);
            foreach (ChangeRecord change in pendingChanges)
            {
                if (string.IsNullOrWhiteSpace(change.Change)
                    || string.IsNullOrWhiteSpace(change.Client)
                    || !workspaceNames.Contains(change.Client))
                {
                    continue;
                }

                changes.TryAdd(change.Change, change);
            }
        }

        return [.. changes.Values];
    }

    private async Task CleanupDepotsAsync(PerforceService bootstrap, IReadOnlyList<string> depotNames)
    {
        List<string> remaining = [.. depotNames];
        List<Exception> terminalFailures = [];

        for (int attempt = 1; attempt <= Math.Max(1, depotNames.Count); attempt++)
        {
            if (remaining.Count == 0)
            {
                return;
            }

            List<string> deferred = [];
            bool cleanedAnyDepot = false;

            foreach (string depotName in remaining)
            {
                try
                {
                    await CleanupDepotAsync(bootstrap, depotName).ConfigureAwait(false);
                    cleanedAnyDepot = true;
                }
                catch (Exception ex) when (ShouldRetryDepotCleanup(ex.Message))
                {
                    Logger.Information(ex, "Deferring depot cleanup for {Depot} until later in the cleanup pass", depotName);
                    deferred.Add(depotName);
                }
                catch (Exception ex)
                {
                    terminalFailures.Add(new InvalidOperationException($"Failed to clean depot '{depotName}'.", ex));
                }
            }

            if (deferred.Count == 0)
            {
                if (terminalFailures.Count > 0)
                {
                    throw new AggregateException("One or more depots could not be cleaned.", terminalFailures);
                }

                return;
            }

            if (!cleanedAnyDepot)
            {
                foreach (string depotName in deferred)
                {
                    await CleanupDepotAsync(bootstrap, depotName).ConfigureAwait(false);
                }

                if (terminalFailures.Count > 0)
                {
                    throw new AggregateException("One or more depots could not be cleaned.", terminalFailures);
                }

                return;
            }

            remaining = deferred;
        }
    }

    private async Task CleanupDepotAsync(PerforceService bootstrap, string depotName)
    {
        IReadOnlyList<DepotRecord> existingDepots = await bootstrap.DepotsAsync().ConfigureAwait(false);
        DepotRecord? depot = existingDepots.FirstOrDefault(item => string.Equals(item.Name, depotName, StringComparison.OrdinalIgnoreCase));
        if (depot is null)
        {
            return;
        }

        if (string.Equals(depot.Type, "stream", StringComparison.OrdinalIgnoreCase))
        {
            IReadOnlyList<StreamRecord> streams = await bootstrap.StreamsAsync($"//{depotName}/...", includeDeleted: true).ConfigureAwait(false);
            foreach (StreamRecord stream in OrderStreamsForRemoval(streams))
            {
                _ = await bootstrap.ObliterateStreamAsync(stream.Stream).ConfigureAwait(false);
            }
        }

        try
        {
            _ = await bootstrap.ObliterateAsync($"//{depotName}/...").ConfigureAwait(false);
        }
        catch (Exception ex) when (IsMissingDepotContentMessage(ex.Message))
        {
            Logger.Information("No depot files remained to obliterate for {Depot}", depotName);
        }

        try
        {
            _ = await bootstrap.DeleteDepotAsync(depotName, true).ConfigureAwait(false);
        }
        catch (Exception ex) when (RequiresForcedDepotDelete(ex.Message))
        {
            Logger.Error(ex, "Failed force delete for {Depot}", depotName);
        }
    }

    internal static IReadOnlyList<StreamRecord> OrderStreamsForRemoval(IReadOnlyList<StreamRecord> streams)
    {
        if (streams.Count <= 1)
        {
            return streams;
        }

        Dictionary<string, StreamRecord> streamByName = streams.ToDictionary(static stream => stream.Stream, StringComparer.OrdinalIgnoreCase);
        Dictionary<string, List<StreamRecord>> childrenByParent = new(StringComparer.OrdinalIgnoreCase);
        foreach (StreamRecord stream in streams)
        {
            if (string.IsNullOrWhiteSpace(stream.Parent)
                || string.Equals(stream.Parent, "none", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!childrenByParent.TryGetValue(stream.Parent, out List<StreamRecord>? children))
            {
                children = [];
                childrenByParent[stream.Parent] = children;
            }

            children.Add(stream);
        }

        List<StreamRecord> ordered = [];
        HashSet<string> visited = new(StringComparer.OrdinalIgnoreCase);

        foreach (StreamRecord stream in streams.OrderByDescending(static stream => stream.Stream, StringComparer.OrdinalIgnoreCase))
        {
            Visit(stream);
        }

        return ordered;

        void Visit(StreamRecord stream)
        {
            if (!visited.Add(stream.Stream))
            {
                return;
            }

            if (childrenByParent.TryGetValue(stream.Stream, out List<StreamRecord>? children))
            {
                foreach (StreamRecord child in children.OrderByDescending(static child => child.Stream, StringComparer.OrdinalIgnoreCase))
                {
                    Visit(child);
                }
            }

            ordered.Add(stream);
        }
    }

    private static bool IsMissingDepotContentMessage(string? message) =>
        !string.IsNullOrWhiteSpace(message) &&
        (message.Contains("no such file", StringComparison.OrdinalIgnoreCase) ||
         message.Contains("no file(s)", StringComparison.OrdinalIgnoreCase) ||
         message.Contains("no such depot", StringComparison.OrdinalIgnoreCase));

    private static bool ShouldRetryDepotCleanup(string? message) =>
        !string.IsNullOrWhiteSpace(message)
        && (message.Contains("has child streams", StringComparison.OrdinalIgnoreCase)
            || message.Contains("other depots may have branched", StringComparison.OrdinalIgnoreCase)
            || message.Contains("remove references from other depots", StringComparison.OrdinalIgnoreCase));

    private static bool RequiresForcedDepotDelete(string? message) =>
        !string.IsNullOrWhiteSpace(message)
        && message.Contains("isn't empty of archive contents", StringComparison.OrdinalIgnoreCase);

    private void DeletePlannedWorkspaceDirectories(IReadOnlyList<string> workspaceNames)
    {
        if (string.IsNullOrWhiteSpace(Settings.Namespace.WorkspaceRootBase)
            || !Directory.Exists(Settings.Namespace.WorkspaceRootBase))
        {
            return;
        }

        string rootBase = Path.GetFullPath(Settings.Namespace.WorkspaceRootBase)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        foreach (string workspaceName in workspaceNames)
        {
            if (string.IsNullOrWhiteSpace(workspaceName))
            {
                continue;
            }

            string workspaceDirectory = Path.GetFullPath(Path.Combine(rootBase, workspaceName))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!workspaceDirectory.StartsWith(rootBase, StringComparison.OrdinalIgnoreCase)
                || !Directory.Exists(workspaceDirectory))
            {
                continue;
            }

            EnsureDirectoryWritable(workspaceDirectory);
            Directory.Delete(workspaceDirectory, recursive: true);
        }
    }

    private static void EnsureDirectoryWritable(string rootPath)
    {
        foreach (string filePath in Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories))
        {
            FileAttributes attributes = File.GetAttributes(filePath);
            if ((attributes & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(filePath, attributes & ~FileAttributes.ReadOnly);
            }
        }
    }
}
