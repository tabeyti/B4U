using System.Diagnostics;
using System.Text.RegularExpressions;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using Serilog;

namespace B4U.Seeding.Services;

internal sealed class ProjectFixtureRunner : SeederRunnerBase
{
    private const string BranchingFileRelativePath = "Game/Source/AI/TraversalPolicy.cs";

    private readonly List<FixtureStream> _streams;

    public ProjectFixtureRunner(SeedSettings settings, ILogger logger)
        : base(settings, logger)
    {
        string depotName = Settings.Topology.StreamDepotName;
        _streams =
        [
            new FixtureStream($"//{depotName}/main", "main", "mainline", "none", "Shared project trunk."),
            new FixtureStream($"//{depotName}/dev", "dev", "development", $"//{depotName}/main", "Primary development stream."),
            new FixtureStream($"//{depotName}/release-1.0", "release-1.0", "release", $"//{depotName}/main", "Current release stabilization stream."),
            new FixtureStream($"//{depotName}/qa", "qa", "development", $"//{depotName}/main", "QA validation stream."),
            new FixtureStream($"//{depotName}/feature-ai", "feature-ai", "development", $"//{depotName}/dev", "AI gameplay feature stream."),
            new FixtureStream($"//{depotName}/feature-ui", "feature-ui", "development", $"//{depotName}/dev", "Metro UI feature stream."),
            new FixtureStream($"//{depotName}/hotfix-1.0.1", "hotfix-1.0.1", "development", $"//{depotName}/release-1.0", "Release hotfix stream."),
            new FixtureStream($"//{depotName}/tools", "tools", "development", $"//{depotName}/main", "Shared tools stream for stream graph coverage.")
        ];
    }

    public async Task<SeedReport> RunAsync(bool dryRun)
    {
        SeedReport report = CreateReport("project-fixture");
        Stopwatch watch = Stopwatch.StartNew();
        SeedManifest manifest = CreateManifest();

        try
        {
            report.Metrics.Add(new SeedMetric { Name = "Depot", Value = Settings.Topology.StreamDepotName });
            report.Metrics.Add(new SeedMetric { Name = "Streams requested", Value = _streams.Count.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Workspaces requested", Value = manifest.Workspaces.Count.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Revision graph file", Value = $"{_streams[0].Path}/{BranchingFileRelativePath}" });

            if (dryRun)
            {
                report.Success = true;
                report.Issues.Add(new SeedIssue { Severity = "info", Message = "Dry run completed without mutating the server." });
                await WriteManifestAsync(manifest).ConfigureAwait(false);
                return report;
            }

            Directory.CreateDirectory(Settings.Namespace.WorkspaceRootBase);
            PerforceService bootstrap = await Factory.CreateBootstrapAsync().ConfigureAwait(false);
            await EnsureDepotStreamsAndWorkspacesAsync(bootstrap, manifest).ConfigureAwait(false);

            PerforceService mainService = await Factory.CreateAuthenticatedAsync(Settings.Topology.ReplayWorkspaceName).ConfigureAwait(false);
            string mainDepotFile = $"{_streams[0].Path}/{BranchingFileRelativePath}";
            string graphFileWildcard = $"//{Settings.Topology.StreamDepotName}/.../{BranchingFileRelativePath}";
            int existingIntegratedFileCount = await CountIntegratedRecordsAsync(mainService, graphFileWildcard).ConfigureAwait(false);
            if (existingIntegratedFileCount >= 4)
            {
                report.Metrics.Add(new SeedMetric { Name = "Existing integrated file records", Value = existingIntegratedFileCount.ToString() });
                report.Success = true;
                await WriteManifestAsync(manifest).ConfigureAwait(false);
                return report;
            }

            await mainService.RevertAsync([$"//{Settings.Topology.ReplayWorkspaceName}/..."]).ConfigureAwait(false);
            await SubmitAddAsync(
                mainService,
                Settings.Topology.ReplayWorkspaceName,
                manifest.StreamDepot.WorkspaceRoot,
                BranchingFileRelativePath,
                BuildTraversalPolicy("main", "Initial trunk policy", 1),
                "Project fixture: add traversal policy on main",
                manifest).ConfigureAwait(false);
            await SubmitEditAsync(
                mainService,
                Settings.Topology.ReplayWorkspaceName,
                manifest.StreamDepot.WorkspaceRoot,
                BranchingFileRelativePath,
                BuildTraversalPolicy("main", "Trunk revision before branch fan-out", 2),
                "Project fixture: prepare main before branch fan-out",
                manifest).ConfigureAwait(false);

            PerforceService devService = await Factory.CreateAuthenticatedAsync(Settings.Topology.DevelopmentWorkspaceName).ConfigureAwait(false);
            await MergeDownStreamAsync(
                devService,
                Settings.Topology.DevelopmentWorkspaceName,
                _streams[1].Path,
                "Project fixture: merge main into dev",
                manifest).ConfigureAwait(false);

            PerforceService releaseService = await Factory.CreateAuthenticatedAsync(Settings.Topology.ReleaseWorkspaceName).ConfigureAwait(false);
            await MergeDownStreamAsync(
                releaseService,
                Settings.Topology.ReleaseWorkspaceName,
                _streams[2].Path,
                "Project fixture: merge main into release-1.0",
                manifest).ConfigureAwait(false);

            await SubmitEditAsync(
                mainService,
                Settings.Topology.ReplayWorkspaceName,
                manifest.StreamDepot.WorkspaceRoot,
                BranchingFileRelativePath,
                BuildTraversalPolicy("main", "Mainline continues after child streams branch", 3),
                "Project fixture: continue main after branch fan-out",
                manifest).ConfigureAwait(false);

            await devService.SyncAsync($"//{Settings.Topology.DevelopmentWorkspaceName}/...", force: true).ConfigureAwait(false);
            await SubmitEditAsync(
                devService,
                Settings.Topology.DevelopmentWorkspaceName,
                GetWorkspaceRoot(manifest, Settings.Topology.DevelopmentWorkspaceName),
                BranchingFileRelativePath,
                BuildTraversalPolicy("dev", "Development branch tunes navmesh costs", 4),
                "Project fixture: dev lane policy change",
                manifest).ConfigureAwait(false);

            await releaseService.SyncAsync($"//{Settings.Topology.ReleaseWorkspaceName}/...", force: true).ConfigureAwait(false);
            await SubmitEditAsync(
                releaseService,
                Settings.Topology.ReleaseWorkspaceName,
                GetWorkspaceRoot(manifest, Settings.Topology.ReleaseWorkspaceName),
                BranchingFileRelativePath,
                BuildTraversalPolicy("release-1.0", "Release branch locks conservative traversal", 5),
                "Project fixture: release lane stabilization change",
                manifest).ConfigureAwait(false);

            PerforceService taskService = await Factory.CreateAuthenticatedAsync(Settings.Topology.TaskWorkspaceName).ConfigureAwait(false);
            await SwitchWorkspaceStreamAsync(
                bootstrap,
                Settings.Topology.TaskWorkspaceName,
                GetWorkspaceRoot(manifest, Settings.Topology.TaskWorkspaceName),
                _streams[4].Path).ConfigureAwait(false);
            await MergeDownStreamAsync(
                taskService,
                Settings.Topology.TaskWorkspaceName,
                _streams[4].Path,
                "Project fixture: merge dev into feature-ai",
                manifest).ConfigureAwait(false);
            await taskService.SyncAsync($"//{Settings.Topology.TaskWorkspaceName}/...", force: true).ConfigureAwait(false);
            await SubmitEditAsync(
                taskService,
                Settings.Topology.TaskWorkspaceName,
                GetWorkspaceRoot(manifest, Settings.Topology.TaskWorkspaceName),
                BranchingFileRelativePath,
                BuildTraversalPolicy("feature-ai", "Feature AI lane adds squad context", 6),
                "Project fixture: feature-ai lane change",
                manifest).ConfigureAwait(false);

            await SwitchWorkspaceStreamAsync(
                bootstrap,
                Settings.Topology.TaskWorkspaceName,
                GetWorkspaceRoot(manifest, Settings.Topology.TaskWorkspaceName),
                _streams[5].Path).ConfigureAwait(false);
            await MergeDownStreamAsync(
                taskService,
                Settings.Topology.TaskWorkspaceName,
                _streams[5].Path,
                "Project fixture: merge dev into feature-ui",
                manifest).ConfigureAwait(false);
            await taskService.SyncAsync($"//{Settings.Topology.TaskWorkspaceName}/...", force: true).ConfigureAwait(false);
            await SubmitEditAsync(
                taskService,
                Settings.Topology.TaskWorkspaceName,
                GetWorkspaceRoot(manifest, Settings.Topology.TaskWorkspaceName),
                BranchingFileRelativePath,
                BuildTraversalPolicy("feature-ui", "Feature UI lane exposes graph debug labels", 7),
                "Project fixture: feature-ui lane change",
                manifest).ConfigureAwait(false);

            await SwitchWorkspaceStreamAsync(
                bootstrap,
                Settings.Topology.TaskWorkspaceName,
                GetWorkspaceRoot(manifest, Settings.Topology.TaskWorkspaceName),
                _streams[6].Path).ConfigureAwait(false);
            await MergeDownStreamAsync(
                taskService,
                Settings.Topology.TaskWorkspaceName,
                _streams[6].Path,
                "Project fixture: merge release into hotfix-1.0.1",
                manifest).ConfigureAwait(false);
            await taskService.SyncAsync($"//{Settings.Topology.TaskWorkspaceName}/...", force: true).ConfigureAwait(false);
            await SubmitEditAsync(
                taskService,
                Settings.Topology.TaskWorkspaceName,
                GetWorkspaceRoot(manifest, Settings.Topology.TaskWorkspaceName),
                BranchingFileRelativePath,
                BuildTraversalPolicy("hotfix-1.0.1", "Hotfix lane patches fallback traversal", 8),
                "Project fixture: hotfix lane change",
                manifest).ConfigureAwait(false);

            int streamCount = (await bootstrap.StreamsAsync($"//{Settings.Topology.StreamDepotName}/...", includeDeleted: false).ConfigureAwait(false)).Count;
            int integratedFileCount = await CountIntegratedRecordsAsync(mainService, graphFileWildcard).ConfigureAwait(false);
            int revisionCount = await CountRevisionRecordsAsync(mainService, mainDepotFile).ConfigureAwait(false);

            report.Metrics.Add(new SeedMetric { Name = "Streams created", Value = streamCount.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Submitted changes", Value = manifest.SubmittedChanges.Count.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Integrated file records", Value = integratedFileCount.ToString() });
            report.Metrics.Add(new SeedMetric { Name = "Main file revisions", Value = revisionCount.ToString() });
            AddCheck(report, "Stream graph topology", streamCount >= 8, $"Expected at least 8 streams; found {streamCount}.");
            AddCheck(report, "Revision graph branches", integratedFileCount >= 4, $"Expected at least 4 integrated file records; found {integratedFileCount}.");
            AddCheck(report, "Main revision history", revisionCount >= 3, $"Expected at least 3 main revisions; found {revisionCount}.");
            report.Success = report.Checks.All(static check => check.Success);
            await WriteManifestAsync(manifest).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Project fixture failed");
            report.Issues.Add(new SeedIssue { Severity = "error", Message = ex.Message });
            report.Success = false;
        }
        finally
        {
            report.Metrics.Add(new SeedMetric { Name = "Elapsed seconds", Value = watch.Elapsed.TotalSeconds.ToString("F1") });
            await WriteReportAsync(report).ConfigureAwait(false);
        }

        return report;
    }

    private SeedManifest CreateManifest()
    {
        string mainRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, Settings.Topology.ReplayWorkspaceName);
        string devRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, Settings.Topology.DevelopmentWorkspaceName);
        string releaseRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, Settings.Topology.ReleaseWorkspaceName);
        string taskRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, Settings.Topology.TaskWorkspaceName);

        return new SeedManifest
        {
            NamespaceId = Settings.Namespace.Id,
            HistoryMode = "ProjectFixture",
            StreamDepot = new SeedDepotManifest
            {
                DepotName = Settings.Topology.StreamDepotName,
                DepotType = "stream",
                MainStream = _streams[0].Path,
                WorkspaceName = Settings.Topology.ReplayWorkspaceName,
                WorkspaceRoot = mainRoot
            },
            Workspaces =
            [
                new SeedWorkspaceInfo { Name = Settings.Topology.ReplayWorkspaceName, Owner = Settings.Connection.AdminUser, Root = mainRoot, Depot = Settings.Topology.StreamDepotName, Stream = _streams[0].Path },
                new SeedWorkspaceInfo { Name = Settings.Topology.DevelopmentWorkspaceName, Owner = Settings.Connection.AdminUser, Root = devRoot, Depot = Settings.Topology.StreamDepotName, Stream = _streams[1].Path },
                new SeedWorkspaceInfo { Name = Settings.Topology.ReleaseWorkspaceName, Owner = Settings.Connection.AdminUser, Root = releaseRoot, Depot = Settings.Topology.StreamDepotName, Stream = _streams[2].Path },
                new SeedWorkspaceInfo { Name = Settings.Topology.TaskWorkspaceName, Owner = Settings.Connection.AdminUser, Root = taskRoot, Depot = Settings.Topology.StreamDepotName, Stream = _streams[4].Path }
            ],
            Streams = _streams
                .Select(stream => new SeedStreamInfo
                {
                    Name = stream.Path,
                    Type = stream.Type,
                    Parent = stream.Parent,
                    WorkspaceName = stream.Path == _streams[0].Path ? Settings.Topology.ReplayWorkspaceName : string.Empty,
                    WorkspaceRoot = stream.Path == _streams[0].Path ? mainRoot : string.Empty
                })
                .ToList(),
            StreamFocusFile = $"{_streams[0].Path}/{BranchingFileRelativePath}",
            MergeSourcePath = $"{_streams[1].Path}/{BranchingFileRelativePath}",
            MergeTargetPath = $"{_streams[0].Path}/{BranchingFileRelativePath}"
        };
    }

    private async Task EnsureDepotStreamsAndWorkspacesAsync(PerforceService bootstrap, SeedManifest manifest)
    {
        SpecSaveResult depotResult = await bootstrap.SaveDepotSpecAsync(
            new DepotSpecRecord
            {
                Depot = Settings.Topology.StreamDepotName,
                Owner = Settings.Connection.AdminUser,
                Description = $"B4U project graph fixture stream depot for namespace {Settings.Namespace.Id}",
                Type = "stream",
                Map = $"{Settings.Topology.StreamDepotName}/...",
                StreamDepth = "1"
            }).ConfigureAwait(false);
        EnsureSpecSaveSucceeded(depotResult, "depot", Settings.Topology.StreamDepotName);

        foreach (FixtureStream stream in _streams)
        {
            SpecSaveResult streamResult = await bootstrap.SaveStreamSpecAsync(
                new StreamSpecRecord
                {
                    Stream = stream.Path,
                    Owner = Settings.Connection.AdminUser,
                    Name = stream.Name,
                    Parent = stream.Parent,
                    Type = stream.Type,
                    Description = $"{stream.Description} Namespace {Settings.Namespace.Id}.",
                    Options = "allsubmit unlocked toparent fromparent mergedown",
                    PathsText = "share ..."
                }).ConfigureAwait(false);
            EnsureSpecSaveSucceeded(streamResult, "stream", stream.Path);
        }

        foreach (SeedWorkspaceInfo workspace in manifest.Workspaces)
        {
            Directory.CreateDirectory(workspace.Root);
            WorkspaceSaveResult workspaceResult = await bootstrap.SaveWorkspaceSpecAsync(
                new WorkspaceSpecRecord
                {
                    Client = workspace.Name,
                    Owner = workspace.Owner,
                    Root = workspace.Root,
                    Host = string.Empty,
                    Stream = workspace.Stream,
                    Description = $"Seed workspace {Settings.Namespace.Id} project fixture",
                    Options = "noallwrite clobber nocompress unlocked nomodtime rmdir",
                    SubmitOptions = "submitunchanged",
                    LineEnd = "local",
                    ViewText = string.Empty
                }).ConfigureAwait(false);
            EnsureWorkspaceSaveSucceeded(workspaceResult, workspace.Name);
        }
    }

    private async Task SwitchWorkspaceStreamAsync(PerforceService bootstrap, string workspaceName, string workspaceRoot, string stream)
    {
        WorkspaceSaveResult workspaceResult = await bootstrap.SaveWorkspaceSpecAsync(
            new WorkspaceSpecRecord
            {
                Client = workspaceName,
                Owner = Settings.Connection.AdminUser,
                Root = workspaceRoot,
                Host = string.Empty,
                Stream = stream,
                Description = $"Seed workspace {Settings.Namespace.Id} project fixture",
                Options = "noallwrite clobber nocompress unlocked nomodtime rmdir",
                SubmitOptions = "submitunchanged",
                LineEnd = "local",
                ViewText = string.Empty
            }).ConfigureAwait(false);
        EnsureWorkspaceSaveSucceeded(workspaceResult, workspaceName);
    }

    private async Task SubmitAddAsync(
        PerforceService service,
        string workspaceName,
        string workspaceRoot,
        string relativePath,
        string content,
        string description,
        SeedManifest manifest)
    {
        string localPath = GetLocalPath(workspaceRoot, relativePath);
        string clientFile = $"//{workspaceName}/{relativePath}";
        Directory.CreateDirectory(Path.GetDirectoryName(localPath)!);
        await File.WriteAllTextAsync(localPath, content).ConfigureAwait(false);
        await service.RunRawAsync("add", [clientFile]).ConfigureAwait(false);
        await SubmitDefaultChangeAsync(service, clientFile, description, manifest).ConfigureAwait(false);
    }

    private async Task SubmitEditAsync(
        PerforceService service,
        string workspaceName,
        string workspaceRoot,
        string relativePath,
        string content,
        string description,
        SeedManifest manifest)
    {
        string clientFile = $"//{workspaceName}/{relativePath}";
        await service.EditAsync([clientFile]).ConfigureAwait(false);
        string localPath = GetLocalPath(workspaceRoot, relativePath);
        EnsureWritable(localPath);
        await File.WriteAllTextAsync(localPath, content).ConfigureAwait(false);
        await SubmitDefaultChangeAsync(service, clientFile, description, manifest).ConfigureAwait(false);
    }

    private async Task MergeDownStreamAsync(
        PerforceService service,
        string workspaceName,
        string stream,
        string description,
        SeedManifest manifest)
    {
        string clientPath = $"//{workspaceName}/...";
        string? mergeOutput = await service.RunRawAsync("merge", ["-S", stream, "-r"]).ConfigureAwait(false);
        IReadOnlyList<OpenedFileRecord> opened = await service.OpenedAsync([clientPath]).ConfigureAwait(false);
        if (opened.Count == 0)
        {
            string? copyOutput = await service.RunRawAsync("copy", ["-S", stream, "-r"]).ConfigureAwait(false);
            opened = await service.OpenedAsync([clientPath]).ConfigureAwait(false);
            if (opened.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Stream merge/copy opened no files for '{description}'. Merge output: {mergeOutput} Copy output: {copyOutput}");
            }
        }

        await service.RunRawAsync("resolve", ["-at", $"//{workspaceName}/..."]).ConfigureAwait(false);
        string? output = await service.RunCliTextAsync("submit", ["-d", description, clientPath]).ConfigureAwait(false);
        string? submittedChangeId = ExtractSubmittedChangeId(output, null);
        if (!string.IsNullOrWhiteSpace(submittedChangeId))
        {
            manifest.SubmittedChanges.Add(submittedChangeId);
            manifest.StreamChanges.Add(new SeedStreamChangeEntry
            {
                Stream = stream,
                WorkspaceName = service.Client ?? string.Empty,
                SubmittedChangeId = submittedChangeId,
                FilePath = $"{stream}/{BranchingFileRelativePath}",
                PerforceUser = Settings.Connection.AdminUser,
                Description = description
            });
            return;
        }

        throw new InvalidOperationException($"Stream merge submit did not complete for '{description}'. Output: {output}");
    }

    private async Task SubmitDefaultChangeAsync(PerforceService service, string clientFile, string description, SeedManifest manifest)
    {
        string? submitOutput = await service.RunCliTextAsync("submit", ["-d", description, clientFile]).ConfigureAwait(false);
        string? submittedChangeId = ExtractSubmittedChangeId(submitOutput, null);
        if (string.IsNullOrWhiteSpace(submittedChangeId))
        {
            throw new InvalidOperationException($"Submit did not complete for '{description}'. Output: {submitOutput}");
        }

        manifest.SubmittedChanges.Add(submittedChangeId);
        manifest.StreamChanges.Add(new SeedStreamChangeEntry
        {
            Stream = service.Client ?? string.Empty,
            WorkspaceName = service.Client ?? string.Empty,
            SubmittedChangeId = submittedChangeId,
            FilePath = BranchingFileRelativePath,
            PerforceUser = Settings.Connection.AdminUser,
            Description = description
        });
    }

    private static async Task<int> CountIntegratedFileRecordsAsync(PerforceService service, string depotFile)
    {
        IReadOnlyList<FileLogRecord> records = await service.FileLogAsync(
            depotFile,
            new PerforceFileLogQueryOptions(100)
            {
                FollowBranches = true,
                ContentHistory = false,
                IncludeFileTypes = false,
                IncludeLongDescriptions = false
            }).ConfigureAwait(false);
        return records.Count;
    }

    private static async Task<int> CountIntegratedRecordsAsync(PerforceService service, string depotPath)
    {
        IReadOnlyList<IntegratedRecord> records = await service.IntegratedAsync(depotPath).ConfigureAwait(false);
        return records.Count;
    }

    private static async Task<int> CountRevisionRecordsAsync(PerforceService service, string depotFile)
    {
        IReadOnlyList<FileLogRecord> records = await service.FileLogAsync(
            depotFile,
            new PerforceFileLogQueryOptions(100)
            {
                FollowBranches = false,
                ContentHistory = false,
                IncludeFileTypes = false,
                IncludeLongDescriptions = false
            }).ConfigureAwait(false);
        return records.FirstOrDefault()?.Revisions.Count ?? 0;
    }

    private static string BuildTraversalPolicy(string lane, string note, int revision) =>
        $$"""
        namespace SeededProject.AI;

        public static class TraversalPolicy
        {
            public const string Lane = "{{lane}}";
            public const int Revision = {{revision}};
            public const string Note = "{{note}}";
        }
        """;

    private static string GetWorkspaceRoot(SeedManifest manifest, string workspaceName) =>
        manifest.Workspaces.First(workspace => string.Equals(workspace.Name, workspaceName, StringComparison.OrdinalIgnoreCase)).Root;

    private static string GetLocalPath(string workspaceRoot, string relativePath) =>
        Path.Combine(workspaceRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));

    private static void AddCheck(SeedReport report, string name, bool success, string details) =>
        report.Checks.Add(new SeedCheckResult { Name = name, Success = success, Details = details });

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

        throw new InvalidOperationException($"Failed to save workspace spec '{workspaceName}': {NormalizePerforceMessage(result.Message)}");
    }

    private static bool IsEmptySpecSaveConfirmation(string message) =>
        message.StartsWith("No response returned while saving ", StringComparison.OrdinalIgnoreCase);

    private static string NormalizePerforceMessage(string message) =>
        string.IsNullOrWhiteSpace(message)
            ? "No response from Perforce."
            : message.Replace(Environment.NewLine, " ", StringComparison.Ordinal).Trim();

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

    private sealed record FixtureStream(string Path, string Name, string Type, string Parent, string Description);
}
