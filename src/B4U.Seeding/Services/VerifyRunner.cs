using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using Serilog;

namespace B4U.Seeding.Services;

internal sealed class VerifyRunner : SeederRunnerBase
{
    public VerifyRunner(SeedSettings settings, ILogger logger)
        : base(settings, logger)
    {
    }

    public async Task<SeedReport> RunAsync(bool dryRun)
    {
        SeedReport report = CreateReport("verify");

        try
        {
            SeedManifest? manifest = await LoadManifestAsync().ConfigureAwait(false);
            if (manifest is null)
            {
                report.Issues.Add(new SeedIssue { Severity = "error", Message = "Seed manifest was not found. Run seed before verify." });
                report.Success = false;
                return report;
            }

            if (dryRun)
            {
                report.Success = true;
                report.Issues.Add(new SeedIssue { Severity = "info", Message = "Dry run completed without querying the server." });
                return report;
            }

            PerforceService bootstrap = await Factory.CreateBootstrapAsync().ConfigureAwait(false);
            IReadOnlyList<DepotRecord> depots = await bootstrap.DepotsAsync().ConfigureAwait(false);
            IReadOnlyList<WorkspaceRecord> workspaces = await bootstrap.WorkspacesAsync().ConfigureAwait(false);
            IReadOnlyList<UserRecord> users = await bootstrap.UsersAsync().ConfigureAwait(false);
            IReadOnlyList<StreamRecord> streams = await bootstrap.StreamsAsync($"//{manifest.StreamDepot.DepotName}/...", includeDeleted: false).ConfigureAwait(false);
            IReadOnlyList<FilesFileRecord> streamFiles = await bootstrap.FilesAsync($"//{manifest.StreamDepot.DepotName}/...").ConfigureAwait(false);
            IReadOnlyList<FilesFileRecord> legacyFiles = await bootstrap.FilesAsync($"//{manifest.LegacyDepot.DepotName}/...").ConfigureAwait(false);
            IReadOnlyList<ChangeRecord> streamChanges = await bootstrap.GetRecentChanges($"{manifest.StreamDepot.MainStream}/...", maxResults: Math.Max(2000, manifest.ReplayedCommits.Count + 10)).ConfigureAwait(false);
            IReadOnlyList<ChangeRecord> allStreamDepotChanges = await bootstrap.GetRecentChanges($"//{manifest.StreamDepot.DepotName}/...", maxResults: Math.Max(4000, manifest.ReplayedCommits.Count + manifest.StreamChanges.Count + 25)).ConfigureAwait(false);
            HashSet<string> seededScenarioChangeIds = manifest.StreamChanges
                .Select(change => change.SubmittedChangeId)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            int verifiedScenarioChangeCount = allStreamDepotChanges.Count(change => seededScenarioChangeIds.Contains(change.Change));
            HashSet<string> streamNames = streams.Select(stream => stream.Stream).ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool topologyPresent = manifest.Streams.All(stream => string.IsNullOrWhiteSpace(stream.Name) || streamNames.Contains(stream.Name));

            VerificationSnapshot snapshot = new()
            {
                StreamDepotExists = depots.Any(depot =>
                    string.Equals(depot.Name, manifest.StreamDepot.DepotName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(depot.Type, manifest.StreamDepot.DepotType, StringComparison.OrdinalIgnoreCase)),
                LegacyDepotExists = depots.Any(depot =>
                    string.Equals(depot.Name, manifest.LegacyDepot.DepotName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(depot.Type, manifest.LegacyDepot.DepotType, StringComparison.OrdinalIgnoreCase)),
                StreamFileCount = streamFiles.Count,
                LegacyFileCount = legacyFiles.Count,
                ReplayChangeCount = streamChanges.Count,
                DistinctSubmitterCount = streamChanges.Select(change => change.User).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                WorkspaceCount = workspaces.Count(workspace => manifest.Workspaces.Any(expected => string.Equals(expected.Name, workspace.Client, StringComparison.OrdinalIgnoreCase))),
                UserCount = Math.Max(
                    users.Count(user => manifest.Users.Contains(user.User, StringComparer.OrdinalIgnoreCase)),
                    streamChanges.Select(change => change.User).Where(value => manifest.Users.Contains(value, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).Count()),
                StreamCount = streams.Count,
                StreamTopologyPresent = topologyPresent,
                StreamScenarioChangeCount = verifiedScenarioChangeCount,
                StreamFocusFileExists = streamFiles.Any(file => string.Equals(file.DepotFile, manifest.StreamFocusFile, StringComparison.OrdinalIgnoreCase)),
                LegacyFocusFileExists = legacyFiles.Any(file => string.Equals(file.DepotFile, manifest.LegacyFocusFile, StringComparison.OrdinalIgnoreCase)),
                MergePathsResolvable = !string.IsNullOrWhiteSpace(manifest.MergeSourcePath) &&
                                       !string.IsNullOrWhiteSpace(manifest.MergeTargetPath) &&
                                       legacyFiles.Any(file => string.Equals(file.DepotFile, manifest.MergeSourcePath, StringComparison.OrdinalIgnoreCase)) &&
                                       streamFiles.Any(file => string.Equals(file.DepotFile, manifest.MergeTargetPath, StringComparison.OrdinalIgnoreCase))
            };

            report.Metrics.Add(new SeedMetric { Name = "Replay changes", Value = snapshot.ReplayChangeCount.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Distinct submitters", Value = snapshot.DistinctSubmitterCount.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Streams", Value = snapshot.StreamCount.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Stream scenario changes", Value = snapshot.StreamScenarioChangeCount.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Stream files", Value = snapshot.StreamFileCount.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Legacy files", Value = snapshot.LegacyFileCount.ToString() });
            report.Checks.AddRange(VerificationEvaluator.Evaluate(Settings, snapshot));
            report.Success = report.Checks.All(check => check.Success);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Verify run failed");
            report.Issues.Add(new SeedIssue { Severity = "error", Message = ex.Message });
            report.Success = false;
        }
        finally
        {
            await WriteReportAsync(report).ConfigureAwait(false);
        }

        return report;
    }
}
