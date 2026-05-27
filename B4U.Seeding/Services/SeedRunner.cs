using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using Serilog;

namespace B4U.Seeding.Services;

internal sealed class SeedRunner : SeederRunnerBase
{
    public SeedRunner(SeedSettings settings, ILogger logger)
        : base(settings, logger)
    {
    }

    public async Task<SeedReport> RunAsync(bool dryRun)
    {
        SeedReport report = CreateReport("seed");
        GitRepositoryInspector git = new(Settings);
        GitReplayPlanner planner = new(Settings);
        Stopwatch runWatch = Stopwatch.StartNew();

        try
        {
            Progress("Inspecting Git source and building replay plan...");
            await git.EnsureTagOrderAsync().ConfigureAwait(false);

            string lowerTagCommit = await git.ResolveCommitAsync(Settings.GitSource.LowerTag).ConfigureAwait(false);
            string upperTagCommit = await git.ResolveCommitAsync(Settings.GitSource.UpperTag).ConfigureAwait(false);
            IReadOnlyList<string> replayCandidates = await git.GetReplayCandidatesAsync().ConfigureAwait(false);
            IReadOnlyList<string> replayPlan = planner.BuildReplayPlan(replayCandidates);
            List<GitCommitMetadata> replayMetadata = await LoadReplayMetadataAsync(git, replayPlan).ConfigureAwait(false);
            GitCommitMetadata upperTagMetadata = await git.GetCommitMetadataAsync(upperTagCommit).ConfigureAwait(false);
            Progress(
                "Replay plan ready: {0} selected commit(s) from {1} candidate(s).",
                replayPlan.Count,
                replayCandidates.Count);

            SeedManifest manifest = CreateManifest(lowerTagCommit, upperTagCommit, replayMetadata, upperTagMetadata);
            report.Metrics.Add(new SeedMetric { Name = "Replay candidates", Value = replayCandidates.Count.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Replay commits", Value = replayPlan.Count.ToString() });

            if (dryRun)
            {
                report.Success = true;
                report.Issues.Add(new SeedIssue { Severity = "info", Message = "Dry run completed without mutating the server." });
                await WriteManifestAsync(manifest).ConfigureAwait(false);
                Progress("Dry run complete in {0}.", FormatElapsed(runWatch));
                return report;
            }

            Directory.CreateDirectory(Settings.Namespace.WorkspaceRootBase);
            PerforceService bootstrap = await Factory.CreateBootstrapAsync().ConfigureAwait(false);

            Progress("Ensuring users, depots, streams, and workspaces...");
            await EnsureUsersAsync(bootstrap, manifest.AuthorMappings).ConfigureAwait(false);
            await EnsureDepotsAndWorkspacesAsync(bootstrap, manifest).ConfigureAwait(false);

            PerforceService replayService = await Factory.CreateAuthenticatedAsync(manifest.StreamDepot.WorkspaceName).ConfigureAwait(false);
            PerforceService legacyService = await Factory.CreateAuthenticatedAsync(manifest.LegacyDepot.WorkspaceName).ConfigureAwait(false);

            await SeedStreamDepotAsync(git, replayService, manifest, replayMetadata).ConfigureAwait(false);
            await SeedAdditionalStreamsAsync(manifest, replayMetadata).ConfigureAwait(false);
            await SeedLegacyDepotAsync(git, legacyService, manifest).ConfigureAwait(false);

            manifest.StreamDepot.FileCount = await git.GetTreeFileCountAsync(Settings.GitSource.LowerTag).ConfigureAwait(false);
            manifest.LegacyDepot.FileCount = await git.GetTreeFileCountAsync(Settings.GitSource.UpperTag).ConfigureAwait(false);
            manifest.StreamFocusFile = await BuildStreamFocusPathAsync(git, manifest).ConfigureAwait(false);
            manifest.LegacyFocusFile = await BuildLegacyFocusPathAsync(git, manifest).ConfigureAwait(false);
            manifest.MergeTargetPath = manifest.StreamFocusFile;
            manifest.MergeSourcePath = ConvertStreamPathToLegacyPath(manifest.StreamFocusFile, manifest);

            report.Metrics.Add(new SeedMetric { Name = "Stream depot files", Value = manifest.StreamDepot.FileCount.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Legacy depot files", Value = manifest.LegacyDepot.FileCount.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Perforce users", Value = manifest.Users.Count.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Workspaces", Value = manifest.Workspaces.Count.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Submitted changes", Value = manifest.SubmittedChanges.Count.ToString() });
            report.Success = true;
            Progress("Seed run complete in {0}.", FormatElapsed(runWatch));

            await WriteManifestAsync(manifest).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Seed run failed");
            report.Issues.Add(new SeedIssue { Severity = "error", Message = ex.Message });
            report.Success = false;
        }
        finally
        {
            await WriteReportAsync(report).ConfigureAwait(false);
        }

        return report;
    }

    private SeedManifest CreateManifest(string lowerTagCommit, string upperTagCommit, IReadOnlyList<GitCommitMetadata> replayMetadata, GitCommitMetadata upperTagMetadata)
    {
        List<GitCommitMetadata> allMetadata = [.. replayMetadata];
        allMetadata.Add(upperTagMetadata);
        List<SeedAuthorMapping> authorMappings = BuildAuthorMappings(allMetadata);

        string bootstrapRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, Settings.Topology.BootstrapWorkspaceName);
        string replayRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, Settings.Topology.ReplayWorkspaceName);
        string legacyRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, Settings.Topology.LegacyWorkspaceName);
        string devRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, Settings.Topology.DevelopmentWorkspaceName);
        string releaseRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, Settings.Topology.ReleaseWorkspaceName);
        string taskRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, Settings.Topology.TaskWorkspaceName);

        return new SeedManifest
        {
            NamespaceId = Settings.Namespace.Id,
            RepositoryPath = Settings.GitSource.RepositoryPath,
            LowerTag = Settings.GitSource.LowerTag,
            UpperTag = Settings.GitSource.UpperTag,
            LowerTagCommit = lowerTagCommit,
            UpperTagCommit = upperTagCommit,
            HistoryMode = Settings.GitSource.HistoryMode.ToString(),
            AuthorMappings = authorMappings,
            Users = authorMappings.Select(mapping => mapping.PerforceUser).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value, StringComparer.OrdinalIgnoreCase).ToList(),
            Workspaces =
            [
                new SeedWorkspaceInfo { Name = Settings.Topology.BootstrapWorkspaceName, Owner = Settings.Connection.AdminUser, Root = bootstrapRoot, Depot = Settings.Topology.StreamDepotName, Stream = Settings.Topology.MainStream },
                new SeedWorkspaceInfo { Name = Settings.Topology.ReplayWorkspaceName, Owner = Settings.Connection.AdminUser, Root = replayRoot, Depot = Settings.Topology.StreamDepotName, Stream = Settings.Topology.MainStream },
                new SeedWorkspaceInfo { Name = Settings.Topology.LegacyWorkspaceName, Owner = Settings.Connection.AdminUser, Root = legacyRoot, Depot = Settings.Topology.LegacyDepotName, Stream = string.Empty },
                new SeedWorkspaceInfo { Name = Settings.Topology.DevelopmentWorkspaceName, Owner = Settings.Connection.AdminUser, Root = devRoot, Depot = Settings.Topology.StreamDepotName, Stream = Settings.Topology.DevelopmentStream },
                new SeedWorkspaceInfo { Name = Settings.Topology.ReleaseWorkspaceName, Owner = Settings.Connection.AdminUser, Root = releaseRoot, Depot = Settings.Topology.StreamDepotName, Stream = Settings.Topology.ReleaseStream },
                new SeedWorkspaceInfo { Name = Settings.Topology.TaskWorkspaceName, Owner = Settings.Connection.AdminUser, Root = taskRoot, Depot = Settings.Topology.StreamDepotName, Stream = Settings.Topology.TaskStream }
            ],
            Streams =
            [
                new SeedStreamInfo { Name = Settings.Topology.MainStream, Type = "mainline", Parent = "none", WorkspaceName = Settings.Topology.ReplayWorkspaceName, WorkspaceRoot = replayRoot },
                new SeedStreamInfo { Name = Settings.Topology.DevelopmentStream, Type = "development", Parent = Settings.Topology.MainStream, WorkspaceName = Settings.Topology.DevelopmentWorkspaceName, WorkspaceRoot = devRoot },
                new SeedStreamInfo { Name = Settings.Topology.ReleaseStream, Type = "release", Parent = Settings.Topology.MainStream, WorkspaceName = Settings.Topology.ReleaseWorkspaceName, WorkspaceRoot = releaseRoot },
                new SeedStreamInfo { Name = Settings.Topology.TaskStream, Type = "task", Parent = Settings.Topology.DevelopmentStream, WorkspaceName = Settings.Topology.TaskWorkspaceName, WorkspaceRoot = taskRoot },
                new SeedStreamInfo { Name = Settings.Topology.VirtualStream, Type = "virtual", Parent = Settings.Topology.ReleaseStream, WorkspaceName = string.Empty, WorkspaceRoot = string.Empty }
            ],
            StreamDepot = new SeedDepotManifest
            {
                DepotName = Settings.Topology.StreamDepotName,
                DepotType = "stream",
                MainStream = Settings.Topology.MainStream,
                WorkspaceName = Settings.Topology.ReplayWorkspaceName,
                WorkspaceRoot = replayRoot
            },
            LegacyDepot = new SeedDepotManifest
            {
                DepotName = Settings.Topology.LegacyDepotName,
                DepotType = "local",
                WorkspaceName = Settings.Topology.LegacyWorkspaceName,
                WorkspaceRoot = legacyRoot
            }
        };
    }

    private async Task<List<GitCommitMetadata>> LoadReplayMetadataAsync(GitRepositoryInspector git, IReadOnlyList<string> replayPlan)
    {
        var metadata = new List<GitCommitMetadata>(replayPlan.Count);
        foreach (string commitSha in replayPlan)
        {
            metadata.Add(await git.GetCommitMetadataAsync(commitSha).ConfigureAwait(false));
        }

        return metadata;
    }

    private async Task EnsureUsersAsync(PerforceService bootstrap, IReadOnlyList<SeedAuthorMapping> mappings)
    {
        foreach (SeedAuthorMapping mapping in mappings)
        {
            Progress("Saving user spec {0}...", mapping.PerforceUser);
            SpecSaveResult result = await bootstrap.SaveUserSpecAsync(
                new UserSpecRecord
                {
                    User = mapping.PerforceUser,
                    Email = string.IsNullOrWhiteSpace(mapping.GitAuthorEmail) ? $"{mapping.PerforceUser}@seed.local" : mapping.GitAuthorEmail,
                    FullName = string.IsNullOrWhiteSpace(mapping.GitAuthorName) ? mapping.PerforceUser : mapping.GitAuthorName,
                    Type = "standard"
                }).ConfigureAwait(false);
            if (!result.Success)
            {
                Progress("User spec {0} returned no confirmation; continuing. Message: {1}", mapping.PerforceUser, NormalizePerforceMessage(result.Message));
            }
        }
    }

    private async Task EnsureDepotsAndWorkspacesAsync(PerforceService bootstrap, SeedManifest manifest)
    {
        Progress("Saving stream depot spec {0}...", Settings.Topology.StreamDepotName);
        EnsureSpecSaveSucceeded(
            await bootstrap.SaveDepotSpecAsync(
            new DepotSpecRecord
            {
                Depot = Settings.Topology.StreamDepotName,
                Owner = Settings.Connection.AdminUser,
                Description = $"B4U stream seed depot for namespace {Settings.Namespace.Id}",
                Type = "stream",
                Map = $"{Settings.Topology.StreamDepotName}/...",
                StreamDepth = "1"
            }).ConfigureAwait(false),
            "depot",
            Settings.Topology.StreamDepotName);

        Progress("Saving stream spec {0}...", Settings.Topology.MainStream);
        EnsureSpecSaveSucceeded(
            await bootstrap.SaveStreamSpecAsync(
            new StreamSpecRecord
            {
                Stream = Settings.Topology.MainStream,
                Owner = Settings.Connection.AdminUser,
                Name = "main",
                Parent = "none",
                Type = "mainline",
                Description = $"Seeded history stream for {Settings.GitSource.LowerTag}",
                PathsText = "share ..."
            }).ConfigureAwait(false),
            "stream",
            Settings.Topology.MainStream);

        Progress("Saving stream spec {0}...", Settings.Topology.DevelopmentStream);
        EnsureSpecSaveSucceeded(
            await bootstrap.SaveStreamSpecAsync(
            new StreamSpecRecord
            {
                Stream = Settings.Topology.DevelopmentStream,
                Owner = Settings.Connection.AdminUser,
                Name = "dev",
                Parent = Settings.Topology.MainStream,
                Type = "development",
                Description = "Seeded development stream for stream topology verification.",
                PathsText = "share ..."
            }).ConfigureAwait(false),
            "stream",
            Settings.Topology.DevelopmentStream);

        Progress("Saving stream spec {0}...", Settings.Topology.ReleaseStream);
        EnsureSpecSaveSucceeded(
            await bootstrap.SaveStreamSpecAsync(
            new StreamSpecRecord
            {
                Stream = Settings.Topology.ReleaseStream,
                Owner = Settings.Connection.AdminUser,
                Name = "release",
                Parent = Settings.Topology.MainStream,
                Type = "release",
                Description = "Seeded release stream for stream topology verification.",
                PathsText = "share ..."
            }).ConfigureAwait(false),
            "stream",
            Settings.Topology.ReleaseStream);

        Progress("Saving stream spec {0}...", Settings.Topology.TaskStream);
        EnsureSpecSaveSucceeded(
            await bootstrap.SaveStreamSpecAsync(
            new StreamSpecRecord
            {
                Stream = Settings.Topology.TaskStream,
                Owner = Settings.Connection.AdminUser,
                Name = "task",
                Parent = Settings.Topology.DevelopmentStream,
                Type = "task",
                Description = "Seeded task stream for stream topology verification.",
                PathsText = "share ..."
            }).ConfigureAwait(false),
            "stream",
            Settings.Topology.TaskStream);

        Progress("Saving stream spec {0}...", Settings.Topology.VirtualStream);
        EnsureSpecSaveSucceeded(
            await bootstrap.SaveStreamSpecAsync(
            new StreamSpecRecord
            {
                Stream = Settings.Topology.VirtualStream,
                Owner = Settings.Connection.AdminUser,
                Name = "virtual",
                Parent = Settings.Topology.ReleaseStream,
                Type = "virtual",
                Description = "Seeded virtual stream for stream topology verification.",
                PathsText = "share ..."
            }).ConfigureAwait(false),
            "stream",
            Settings.Topology.VirtualStream);

        Progress("Saving legacy depot spec {0}...", Settings.Topology.LegacyDepotName);
        EnsureSpecSaveSucceeded(
            await bootstrap.SaveDepotSpecAsync(
            new DepotSpecRecord
            {
                Depot = Settings.Topology.LegacyDepotName,
                Owner = Settings.Connection.AdminUser,
                Description = $"B4U legacy merge source depot for namespace {Settings.Namespace.Id}",
                Type = "local",
                Map = $"{Settings.Topology.LegacyDepotName}/..."
            }).ConfigureAwait(false),
            "depot",
            Settings.Topology.LegacyDepotName);

        IReadOnlyList<WorkspaceRecord> existingWorkspaces = await bootstrap.WorkspacesAsync().ConfigureAwait(false);
        Progress(
            "Server currently reports {0} workspace client(s); this seed needs {1} namespace workspace(s).",
            existingWorkspaces.Count,
            manifest.Workspaces.Count);

        foreach (SeedWorkspaceInfo workspace in manifest.Workspaces)
        {
            Directory.CreateDirectory(workspace.Root);
            WorkspaceSpecRecord spec = new()
            {
                Client = workspace.Name,
                Owner = workspace.Owner,
                Root = workspace.Root,
                Host = string.Empty,
                Stream = workspace.Depot == Settings.Topology.StreamDepotName ? workspace.Stream : string.Empty,
                Description = $"Seed workspace {workspace.Name}",
                Options = "noallwrite clobber nocompress unlocked nomodtime rmdir",
                SubmitOptions = "submitunchanged",
                LineEnd = "local",
                ViewText = workspace.Depot == Settings.Topology.LegacyDepotName
                    ? $"//{Settings.Topology.LegacyDepotName}/... //{workspace.Name}/..."
                    : string.Empty
            };

            Progress("Saving workspace spec {0}...", workspace.Name);
            WorkspaceSaveResult result = await bootstrap.SaveWorkspaceSpecAsync(spec).ConfigureAwait(false);
            EnsureWorkspaceSaveSucceeded(result, workspace.Name);
        }
    }

    private async Task SeedAdditionalStreamsAsync(SeedManifest manifest, IReadOnlyList<GitCommitMetadata> replayMetadata)
    {
        if (replayMetadata.Count == 0)
        {
            return;
        }

        SeedStreamInfo? dev = manifest.Streams.FirstOrDefault(stream => string.Equals(stream.Name, Settings.Topology.DevelopmentStream, StringComparison.OrdinalIgnoreCase));
        SeedStreamInfo? release = manifest.Streams.FirstOrDefault(stream => string.Equals(stream.Name, Settings.Topology.ReleaseStream, StringComparison.OrdinalIgnoreCase));
        SeedStreamInfo? task = manifest.Streams.FirstOrDefault(stream => string.Equals(stream.Name, Settings.Topology.TaskStream, StringComparison.OrdinalIgnoreCase));

        if (dev is not null)
        {
            Progress("Submitting development stream marker change...");
            PerforceService devService = await Factory.CreateAuthenticatedAsync(dev.WorkspaceName).ConfigureAwait(false);
            await SeedStreamWorkspaceDeltaAsync(devService, manifest, dev, replayMetadata[^1], "B4U.StreamSeed/dev-history.txt", "Development stream history seed change").ConfigureAwait(false);
        }

        if (release is not null)
        {
            Progress("Submitting release stream marker change...");
            PerforceService releaseService = await Factory.CreateAuthenticatedAsync(release.WorkspaceName).ConfigureAwait(false);
            int replayIndex = replayMetadata.Count > 1 ? replayMetadata.Count - 2 : replayMetadata.Count - 1;
            await SeedStreamWorkspaceDeltaAsync(releaseService, manifest, release, replayMetadata[replayIndex], "B4U.StreamSeed/release-history.txt", "Release stream history seed change").ConfigureAwait(false);
        }

        if (task is not null)
        {
            Progress("Submitting task stream marker change...");
            PerforceService taskService = await Factory.CreateAuthenticatedAsync(task.WorkspaceName).ConfigureAwait(false);
            await SeedStreamWorkspaceDeltaAsync(taskService, manifest, task, replayMetadata[0], "B4U.StreamSeed/task-history.txt", "Task stream history seed change").ConfigureAwait(false);
        }
    }

    private async Task SeedStreamWorkspaceDeltaAsync(
        PerforceService service,
        SeedManifest manifest,
        SeedStreamInfo stream,
        GitCommitMetadata metadata,
        string relativePath,
        string changeTitle)
    {
        EnsureAuthorMapping(manifest, metadata);
        string perforceUser = manifest.AuthorMappings
            .First(mapping => string.Equals(mapping.GitAuthorName, metadata.AuthorName, StringComparison.Ordinal) &&
                              string.Equals(mapping.GitAuthorEmail, metadata.AuthorEmail, StringComparison.Ordinal))
            .PerforceUser;

        string localPath = Path.Combine(stream.WorkspaceRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(localPath) ?? stream.WorkspaceRoot);
        EnsureWritable(localPath);
        string marker = $"{DateTimeOffset.UtcNow:O} | {stream.Name} | {metadata.Subject}";
        await File.AppendAllTextAsync(localPath, marker + Environment.NewLine).ConfigureAwait(false);

        string description = $"{changeTitle}{Environment.NewLine}{Environment.NewLine}Stream: {stream.Name}{Environment.NewLine}Git commit source: {metadata.CommitSha}";
        string? changeId = await service.CreatePendingChangeForAsync(Settings.Connection.AdminUser, stream.WorkspaceName, description).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(changeId))
        {
            throw new InvalidOperationException($"Failed to create pending changelist for workspace '{stream.WorkspaceName}'.");
        }

        await service.ReconcileAsync($"//{stream.WorkspaceName}/{relativePath}", changeId).ConfigureAwait(false);
        IReadOnlyList<OpenedFileRecord> opened = await service.OpenedAsync(changeId).ConfigureAwait(false);
        if (opened.Count == 0)
        {
            return;
        }

        string? submitOutput = await service.SubmitAsync(changeId).ConfigureAwait(false);
        string? submittedChangeId = ExtractSubmittedChangeId(submitOutput, changeId);
        if (string.IsNullOrWhiteSpace(submittedChangeId))
        {
            return;
        }

        await service.UpdateSubmittedChangeMetadataAsync(submittedChangeId, perforceUser, stream.WorkspaceName, metadata.AuthoredAtUtc, description).ConfigureAwait(false);
        manifest.SubmittedChanges.Add(submittedChangeId);
        manifest.StreamChanges.Add(
            new SeedStreamChangeEntry
            {
                Stream = stream.Name,
                WorkspaceName = stream.WorkspaceName,
                SubmittedChangeId = submittedChangeId,
                FilePath = $"{stream.Name.TrimEnd('/')}/{relativePath.Replace('\\', '/')}",
                PerforceUser = perforceUser,
                Description = changeTitle
            });
    }

    private async Task SeedStreamDepotAsync(GitRepositoryInspector git, PerforceService service, SeedManifest manifest, IReadOnlyList<GitCommitMetadata> replayMetadata)
    {
        string workspaceRoot = manifest.StreamDepot.WorkspaceRoot;
        if (Directory.Exists(workspaceRoot))
        {
            EnsureDirectoryWritable(workspaceRoot);
            Directory.Delete(workspaceRoot, recursive: true);
        }

        Progress(
            "Exporting initial stream snapshot {0} ({1}/{2}): {3}",
            ShortSha(replayMetadata[0].CommitSha),
            1,
            replayMetadata.Count,
            replayMetadata[0].Subject);
        await git.ExportArchiveAsync(replayMetadata[0].CommitSha, workspaceRoot).ConfigureAwait(false);
        await SubmitWorkspaceAsync(service, manifest.StreamDepot.WorkspaceName, replayMetadata[0], manifest).ConfigureAwait(false);

        Progress("Populating child streams from the initial mainline snapshot...");
        _ = await service.PopulateStreamAsync(Settings.Topology.DevelopmentStream, "Seed populate development from main").ConfigureAwait(false);
        _ = await service.PopulateStreamAsync(Settings.Topology.ReleaseStream, "Seed populate release from main").ConfigureAwait(false);

        for (int i = 1; i < replayMetadata.Count; i++)
        {
            GitCommitMetadata metadata = replayMetadata[i];
            GitCommitMetadata previousMetadata = replayMetadata[i - 1];
            IReadOnlyList<GitChangedPath> changedPaths = await git.GetChangedPathsBetweenAsync(previousMetadata.CommitSha, metadata.CommitSha).ConfigureAwait(false);
            Progress(
                "Replaying {0}/{1} {2}: {3} changed path(s), {4}",
                i + 1,
                replayMetadata.Count,
                ShortSha(metadata.CommitSha),
                changedPaths.Count,
                metadata.Subject);
            if (changedPaths.Count == 0)
            {
                continue;
            }

            ApplyDeletedPaths(workspaceRoot, changedPaths);
            IReadOnlyList<string> exportPaths = BuildExportPaths(changedPaths);
            await git.ExportChangedPathsAsync(metadata.CommitSha, workspaceRoot, exportPaths).ConfigureAwait(false);
            await SubmitWorkspaceAsync(service, manifest.StreamDepot.WorkspaceName, metadata, manifest, changedPaths.Count, changedPaths: changedPaths).ConfigureAwait(false);
        }
    }

    private async Task SeedLegacyDepotAsync(GitRepositoryInspector git, PerforceService service, SeedManifest manifest)
    {
        string workspaceRoot = manifest.LegacyDepot.WorkspaceRoot;
        if (Directory.Exists(workspaceRoot))
        {
            EnsureDirectoryWritable(workspaceRoot);
            Directory.Delete(workspaceRoot, recursive: true);
        }

        GitCommitMetadata metadata = await git.GetCommitMetadataAsync(manifest.UpperTagCommit).ConfigureAwait(false);
        EnsureAuthorMapping(manifest, metadata);
        Progress("Exporting legacy depot snapshot {0}: {1}", ShortSha(metadata.CommitSha), metadata.Subject);
        await git.ExportArchiveAsync(Settings.GitSource.UpperTag, workspaceRoot).ConfigureAwait(false);
        await SubmitWorkspaceAsync(service, manifest.LegacyDepot.WorkspaceName, metadata, manifest, changedPathCount: 0, recordReplayEntry: false).ConfigureAwait(false);
    }

    private async Task<string> BuildStreamFocusPathAsync(GitRepositoryInspector git, SeedManifest manifest)
    {
        string? focusFile = await git.FindFocusFileAsync(Settings.GitSource.LowerTag).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(focusFile))
        {
            return $"{Settings.Topology.MainStream}/README.md";
        }

        return $"{Settings.Topology.MainStream}/{focusFile.TrimStart('/')}";
    }

    private async Task<string> BuildLegacyFocusPathAsync(GitRepositoryInspector git, SeedManifest manifest)
    {
        string? focusFile = await git.FindFocusFileAsync(Settings.GitSource.UpperTag).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(focusFile))
        {
            return $"//{Settings.Topology.LegacyDepotName}/README.md";
        }

        return $"//{Settings.Topology.LegacyDepotName}/{focusFile.TrimStart('/')}";
    }

    private static string ConvertStreamPathToLegacyPath(string streamPath, SeedManifest manifest)
    {
        string prefix = $"{manifest.StreamDepot.MainStream.TrimEnd('/')}/";
        if (streamPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return $"//{manifest.LegacyDepot.DepotName}/{streamPath[prefix.Length..]}";
        }

        return $"//{manifest.LegacyDepot.DepotName}/...";
    }

    private async Task SubmitWorkspaceAsync(
        PerforceService service,
        string workspaceName,
        GitCommitMetadata metadata,
        SeedManifest manifest,
        int changedPathCount = 0,
        bool recordReplayEntry = true,
        IReadOnlyList<GitChangedPath>? changedPaths = null)
    {
        EnsureAuthorMapping(manifest, metadata);
        string perforceUser = manifest.AuthorMappings
            .First(mapping => string.Equals(mapping.GitAuthorName, metadata.AuthorName, StringComparison.Ordinal) &&
                              string.Equals(mapping.GitAuthorEmail, metadata.AuthorEmail, StringComparison.Ordinal))
            .PerforceUser;

        string description = $"{metadata.Subject}{Environment.NewLine}{Environment.NewLine}Git commit: {metadata.CommitSha}";
        string? changeId = await service.CreatePendingChangeForAsync(Settings.Connection.AdminUser, workspaceName, description).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(changeId))
        {
            throw new InvalidOperationException($"Failed to create pending changelist for workspace '{workspaceName}'.");
        }

        string clientPath = $"//{workspaceName}/...";
        string workspaceRoot = manifest.Workspaces
            .FirstOrDefault(workspace => string.Equals(workspace.Name, workspaceName, StringComparison.OrdinalIgnoreCase))
            ?.Root ?? string.Empty;

        IReadOnlyList<string> reconcilePathSpecs = BuildReconcilePathSpecs(workspaceName, changedPaths);
        if (reconcilePathSpecs.Count == 0)
        {
            Progress("Reconciling {0} with full workspace scan...", workspaceName);
            await service.ReconcileAsync(clientPath, changeId).ConfigureAwait(false);
        }
        else
        {
            Progress("Reconciling {0} targeted path(s) in {1}...", reconcilePathSpecs.Count, workspaceName);
            foreach (string pathSpec in reconcilePathSpecs)
            {
                await service.ReconcileAsync(pathSpec, changeId).ConfigureAwait(false);
            }
        }

        await ReopenMalformedUtf16FilesAsBinaryAsync(service, workspaceName, workspaceRoot, changeId).ConfigureAwait(false);
        string? submitOutput = await service.SubmitAsync(changeId).ConfigureAwait(false);
        string? submittedChangeId = ExtractSubmittedChangeId(submitOutput, changeId);
        if (string.IsNullOrWhiteSpace(submittedChangeId))
        {
            return;
        }

        Progress("Submitted changelist {0} for {1}.", submittedChangeId, ShortSha(metadata.CommitSha));
        await service.UpdateSubmittedChangeMetadataAsync(submittedChangeId, perforceUser, workspaceName, metadata.AuthoredAtUtc, description).ConfigureAwait(false);
        manifest.SubmittedChanges.Add(submittedChangeId);
        if (recordReplayEntry)
        {
            manifest.ReplayedCommits.Add(
                new ReplayedCommitManifestEntry
                {
                    CommitSha = metadata.CommitSha,
                    ShortSha = metadata.CommitSha[..Math.Min(12, metadata.CommitSha.Length)],
                    Message = metadata.Subject,
                    GitAuthorName = metadata.AuthorName,
                    PerforceUser = perforceUser,
                    CommittedAtUtc = metadata.AuthoredAtUtc,
                    SubmittedChangeId = submittedChangeId,
                    ChangedPathCount = changedPathCount
                });
        }
    }

    private void Progress(string message)
    {
        Logger.Information("{Message}", message);
        Console.WriteLine($"[{DateTimeOffset.Now:HH:mm:ss}] {message}");
    }

    private void Progress(string format, params object[] args)
    {
        Progress(string.Format(CultureInfo.InvariantCulture, format, args));
    }

    private static void EnsureSpecSaveSucceeded(SpecSaveResult result, string specType, string specName)
    {
        if (result.Success || IsEmptySpecSaveConfirmation(result.Message))
        {
            return;
        }

        throw new InvalidOperationException($"Failed to save {specType} spec '{specName}': {NormalizePerforceMessage(result.Message)}");
    }

    private static void EnsureWorkspaceSaveSucceeded(WorkspaceSaveResult result, string workspaceName)
    {
        if (result.Success)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Failed to save workspace spec '{workspaceName}': {NormalizePerforceMessage(result.Message)} " +
            "If this happened while creating a new workspace, check the Perforce client license quota and delete stale seed clients.");
    }

    private static string NormalizePerforceMessage(string message) =>
        string.IsNullOrWhiteSpace(message)
            ? "No response from Perforce."
            : message.Replace(Environment.NewLine, " ", StringComparison.Ordinal).Trim();

    private static bool IsEmptySpecSaveConfirmation(string message) =>
        message.StartsWith("No response returned while saving ", StringComparison.OrdinalIgnoreCase);

    private static string FormatElapsed(Stopwatch stopwatch) =>
        $"{stopwatch.Elapsed.TotalSeconds:F1}s";

    private static string ShortSha(string commitSha) =>
        commitSha[..Math.Min(12, commitSha.Length)];

    private static IReadOnlyList<string> BuildExportPaths(IReadOnlyList<GitChangedPath> changedPaths)
    {
        var paths = new List<string>(changedPaths.Count);
        foreach (GitChangedPath changedPath in changedPaths)
        {
            if (changedPath.Status == 'D')
            {
                continue;
            }

            paths.Add(changedPath.NewPath);
        }

        return paths;
    }

    private static IReadOnlyList<string> BuildReconcilePathSpecs(string workspaceName, IReadOnlyList<GitChangedPath>? changedPaths)
    {
        if (changedPaths is null || changedPaths.Count == 0 || changedPaths.Count > 250)
        {
            return [];
        }

        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (GitChangedPath changedPath in changedPaths)
        {
            string? deletedPath = changedPath.OldPath ?? (changedPath.Status == 'D' ? changedPath.NewPath : null);
            if (!string.IsNullOrWhiteSpace(deletedPath) && changedPath.Status is 'D' or 'R')
            {
                paths.Add($"//{workspaceName}/{deletedPath.Replace('\\', '/')}");
            }

            if (changedPath.Status != 'D')
            {
                paths.Add($"//{workspaceName}/{changedPath.NewPath.Replace('\\', '/')}");
            }
        }

        return paths.ToList();
    }

    private static void ApplyDeletedPaths(string workspaceRoot, IReadOnlyList<GitChangedPath> changedPaths)
    {
        foreach (GitChangedPath changedPath in changedPaths)
        {
            string? deletedPath = changedPath.OldPath ?? (changedPath.Status == 'D' ? changedPath.NewPath : null);
            if (changedPath.Status is not ('D' or 'R') || string.IsNullOrWhiteSpace(deletedPath))
            {
                continue;
            }

            string localPath = Path.Combine(workspaceRoot, deletedPath.Replace('/', Path.DirectorySeparatorChar));
            DeleteLocalPath(localPath);
        }

        DeleteEmptyDirectories(workspaceRoot);
    }

    private static void DeleteLocalPath(string localPath)
    {
        if (File.Exists(localPath))
        {
            EnsureWritable(localPath);
            File.Delete(localPath);
            return;
        }

        if (Directory.Exists(localPath))
        {
            EnsureDirectoryWritable(localPath);
            Directory.Delete(localPath, recursive: true);
        }
    }

    private static void DeleteEmptyDirectories(string rootPath)
    {
        if (!Directory.Exists(rootPath))
        {
            return;
        }

        foreach (string directoryPath in Directory.EnumerateDirectories(rootPath, "*", SearchOption.AllDirectories).OrderByDescending(path => path.Length))
        {
            if (!Directory.EnumerateFileSystemEntries(directoryPath).Any())
            {
                Directory.Delete(directoryPath, recursive: false);
            }
        }
    }

    private static List<SeedAuthorMapping> BuildAuthorMappings(IReadOnlyList<GitCommitMetadata> replayMetadata)
    {
        var mappings = new List<SeedAuthorMapping>();
        var usernames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (GitCommitMetadata metadata in replayMetadata)
        {
            if (mappings.Any(existing =>
                string.Equals(existing.GitAuthorName, metadata.AuthorName, StringComparison.Ordinal) &&
                string.Equals(existing.GitAuthorEmail, metadata.AuthorEmail, StringComparison.Ordinal)))
            {
                continue;
            }

            string baseUserName = NormalizeUserName(metadata.AuthorName);
            string userName = baseUserName;
            int suffix = 2;
            while (!usernames.Add(userName))
            {
                userName = $"{baseUserName}{suffix++:00}";
            }

            mappings.Add(
                new SeedAuthorMapping
                {
                    GitAuthorName = metadata.AuthorName,
                    GitAuthorEmail = metadata.AuthorEmail,
                    PerforceUser = userName
                });
        }

        return mappings;
    }

    private static string NormalizeUserName(string value)
    {
        Span<char> buffer = stackalloc char[value.Length];
        int written = 0;
        foreach (char c in value.ToLowerInvariant())
        {
            if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
            {
                buffer[written++] = c;
            }
            else if (written == 0 || buffer[written - 1] != '-')
            {
                buffer[written++] = '-';
            }
        }

        string normalized = new string(buffer[..written]).Trim('-');
        return string.IsNullOrWhiteSpace(normalized) ? "seed-user" : normalized;
    }

    private static void EnsureAuthorMapping(SeedManifest manifest, GitCommitMetadata metadata)
    {
        if (manifest.AuthorMappings.Any(mapping =>
            string.Equals(mapping.GitAuthorName, metadata.AuthorName, StringComparison.Ordinal) &&
            string.Equals(mapping.GitAuthorEmail, metadata.AuthorEmail, StringComparison.Ordinal)))
        {
            return;
        }

        string normalizedUser = NormalizeUserName(metadata.AuthorName);
        string userName = normalizedUser;
        int suffix = 2;
        HashSet<string> existingUsers = manifest.AuthorMappings.Select(mapping => mapping.PerforceUser).ToHashSet(StringComparer.OrdinalIgnoreCase);
        while (!existingUsers.Add(userName))
        {
            userName = $"{normalizedUser}{suffix++:00}";
        }

        manifest.AuthorMappings.Add(
            new SeedAuthorMapping
            {
                GitAuthorName = metadata.AuthorName,
                GitAuthorEmail = metadata.AuthorEmail,
                PerforceUser = userName
            });

        if (!manifest.Users.Contains(userName, StringComparer.OrdinalIgnoreCase))
        {
            manifest.Users.Add(userName);
        }
    }

    private static string? ExtractSubmittedChangeId(string? submitOutput, string? fallbackChangeId)
    {
        if (!string.IsNullOrWhiteSpace(submitOutput))
        {
            Match match = Regex.Match(submitOutput, @"Change\s+(\d+)\s+submitted", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }

            match = Regex.Match(submitOutput, @"Change\s+(\d+)\s+created", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }
        }

        return fallbackChangeId;
    }

    private async Task ReopenMalformedUtf16FilesAsBinaryAsync(
        PerforceService service,
        string workspaceName,
        string workspaceRoot,
        string changeId)
    {
        if (string.IsNullOrWhiteSpace(workspaceRoot))
        {
            return;
        }

        IReadOnlyList<OpenedFileRecord> openedFiles = await service.OpenedAsync(changeId).ConfigureAwait(false);
        if (openedFiles.Count == 0)
        {
            return;
        }

        var clientFilesToReopen = new List<string>();
        foreach (OpenedFileRecord opened in openedFiles)
        {
            if (!SeedFileTranslationGuard.TryMapClientFileToLocalPath(
                    workspaceName,
                    workspaceRoot,
                    opened.ClientFile,
                    out string localPath))
            {
                continue;
            }

            if (!SeedFileTranslationGuard.ShouldReopenAsBinary(opened.Type, localPath))
            {
                continue;
            }

            clientFilesToReopen.Add(opened.ClientFile);
        }

        if (clientFilesToReopen.Count == 0)
        {
            return;
        }

        _ = await service.ReopenAsTypeAsync(changeId, "binary", clientFilesToReopen).ConfigureAwait(false);
        Logger.Warning(
            "Reopened {Count} malformed UTF-16 file(s) as binary in changelist {ChangeId}",
            clientFilesToReopen.Count,
            changeId);
    }

    private static void EnsureWritable(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        FileAttributes attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReadOnly) != 0)
        {
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        }
    }

    private static void EnsureDirectoryWritable(string rootPath)
    {
        foreach (string filePath in Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories))
        {
            EnsureWritable(filePath);
        }
    }
}
