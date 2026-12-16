using System.Diagnostics;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Seeding.Models;
using Serilog;

namespace B4U.Seeding.Services;

internal sealed class RevisionGraphFixtureRunner : SeederRunnerBase
{
    private const int RevisionCount = 200;
    private const string FixtureRelativePath = "RevisionGraphPerf/history-200.txt";

    public RevisionGraphFixtureRunner(Configuration.SeedSettings settings, ILogger logger)
        : base(settings, logger)
    {
    }

    public async Task<SeedReport> RunAsync(bool dryRun)
    {
        SeedReport report = CreateReport("revision-graph-fixture");
        Stopwatch watch = Stopwatch.StartNew();
        string safeNamespace = NormalizeName(Settings.Namespace.Id);
        string depotName = $"{safeNamespace}-revgraph-stream";
        string streamName = $"//{depotName}/main";
        string workspaceName = $"{safeNamespace}-revgraph-stream-ws";
        string workspaceRoot = Path.Combine(Settings.Namespace.WorkspaceRootBase, workspaceName);
        string depotFile = $"{streamName}/{FixtureRelativePath}";
        string clientFile = $"//{workspaceName}/{FixtureRelativePath}";
        string localFile = Path.Combine(workspaceRoot, FixtureRelativePath.Replace('/', Path.DirectorySeparatorChar));

        try
        {
            report.Metrics.Add(new SeedMetric { Name = "Depot", Value = depotName });
            report.Metrics.Add(new SeedMetric { Name = "Stream", Value = streamName });
            report.Metrics.Add(new SeedMetric { Name = "Workspace", Value = workspaceName });
            report.Metrics.Add(new SeedMetric { Name = "Depot file", Value = depotFile });
            report.Metrics.Add(new SeedMetric { Name = "Requested revisions", Value = RevisionCount.ToString() });

            if (dryRun)
            {
                report.Success = true;
                report.Issues.Add(new SeedIssue { Severity = "info", Message = "Dry run completed without mutating the server." });
                return report;
            }

            Directory.CreateDirectory(workspaceRoot);
            PerforceService bootstrap = await Factory.CreateBootstrapAsync().ConfigureAwait(false);
            await EnsureDepotStreamAndWorkspaceAsync(bootstrap, depotName, streamName, workspaceName, workspaceRoot).ConfigureAwait(false);

            PerforceService service = await Factory.CreateAuthenticatedAsync(workspaceName).ConfigureAwait(false);
            await service.RevertAsync([clientFile]).ConfigureAwait(false);

            int existingRevisionCount = await GetExistingRevisionCountAsync(service, depotFile).ConfigureAwait(false);
            if (existingRevisionCount >= RevisionCount)
            {
                report.Metrics.Add(new SeedMetric { Name = "Existing revisions", Value = existingRevisionCount.ToString() });
                report.Success = true;
                return report;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(localFile)!);
            for (int revision = existingRevisionCount + 1; revision <= RevisionCount; revision++)
            {
                await SubmitRevisionAsync(service, workspaceName, clientFile, localFile, revision).ConfigureAwait(false);
                if (revision % 25 == 0 || revision == RevisionCount)
                {
                    Logger.Information(
                        "Revision graph fixture submitted {Revision}/{RevisionCount} revisions for {DepotFile}",
                        revision,
                        RevisionCount,
                        depotFile);
                }
            }

            int finalRevisionCount = await GetExistingRevisionCountAsync(service, depotFile).ConfigureAwait(false);
            report.Metrics.Add(new SeedMetric { Name = "Final revisions", Value = finalRevisionCount.ToString() });
            report.Success = finalRevisionCount >= RevisionCount;
            if (!report.Success)
            {
                report.Issues.Add(new SeedIssue
                {
                    Severity = "error",
                    Message = $"Expected at least {RevisionCount} revisions for {depotFile}; found {finalRevisionCount}."
                });
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Revision graph fixture failed");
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

    private async Task EnsureDepotStreamAndWorkspaceAsync(
        PerforceService bootstrap,
        string depotName,
        string streamName,
        string workspaceName,
        string workspaceRoot)
    {
        SpecSaveResult depotResult = await bootstrap.SaveDepotSpecAsync(
            new DepotSpecRecord
            {
                Depot = depotName,
                Owner = Settings.Connection.AdminUser,
                Description = $"B4U revision graph performance fixture stream depot for namespace {Settings.Namespace.Id}",
                Type = "stream",
                Map = $"{depotName}/...",
                StreamDepth = "1"
            }).ConfigureAwait(false);
        EnsureSpecSaveSucceeded(depotResult, "depot", depotName);

        SpecSaveResult streamResult = await bootstrap.SaveStreamSpecAsync(
            new StreamSpecRecord
            {
                Stream = streamName,
                Owner = Settings.Connection.AdminUser,
                Name = "main",
                Parent = "none",
                Type = "mainline",
                Description = $"Revision graph performance fixture stream for namespace {Settings.Namespace.Id}",
                PathsText = "share ..."
            }).ConfigureAwait(false);
        EnsureSpecSaveSucceeded(streamResult, "stream", streamName);

        WorkspaceSaveResult workspaceResult = await bootstrap.SaveWorkspaceSpecAsync(
            new WorkspaceSpecRecord
            {
                Client = workspaceName,
                Owner = Settings.Connection.AdminUser,
                Root = workspaceRoot,
                Host = string.Empty,
                Stream = streamName,
                Description = $"Seed workspace {Settings.Namespace.Id} revision graph performance fixture",
                Options = "noallwrite clobber nocompress unlocked nomodtime rmdir",
                SubmitOptions = "submitunchanged",
                LineEnd = "local",
                ViewText = string.Empty
            }).ConfigureAwait(false);
        EnsureWorkspaceSaveSucceeded(workspaceResult, workspaceName);
    }

    private async Task SubmitRevisionAsync(
        PerforceService service,
        string workspaceName,
        string clientFile,
        string localFile,
        int revision)
    {
        string description = $"Revision graph performance fixture revision {revision:D3}";
        string? changeId = await service.CreatePendingChangeForAsync(
            Settings.Connection.AdminUser,
            workspaceName,
            description).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(changeId))
        {
            throw new InvalidOperationException($"Failed to create pending changelist for fixture revision {revision}.");
        }

        if (revision == 1)
        {
            await WriteFixtureFileAsync(localFile, revision).ConfigureAwait(false);
            await service.RunRawAsync("add", ["-c", changeId, clientFile]).ConfigureAwait(false);
        }
        else
        {
            await service.EditAsync([clientFile], changeId).ConfigureAwait(false);
            EnsureWritable(localFile);
            await WriteFixtureFileAsync(localFile, revision).ConfigureAwait(false);
        }

        string? submitOutput = await service.SubmitAsync(changeId).ConfigureAwait(false);
        if (!IsSubmitted(submitOutput, changeId))
        {
            throw new InvalidOperationException($"Fixture revision {revision} submit did not complete. Output: {submitOutput}");
        }
    }

    private static async Task WriteFixtureFileAsync(string localFile, int revision)
    {
        var lines = new List<string>(revision + 4)
        {
            "B4U revision graph performance fixture",
            $"Current revision: {revision:D3}",
            $"Updated at UTC: {DateTimeOffset.UtcNow:O}",
            string.Empty
        };

        for (int i = 1; i <= revision; i++)
        {
            lines.Add($"history-line-{i:D3}");
        }

        await File.WriteAllTextAsync(localFile, string.Join(Environment.NewLine, lines)).ConfigureAwait(false);
    }

    private static async Task<int> GetExistingRevisionCountAsync(PerforceService service, string depotFile)
    {
        IReadOnlyList<FileLogRecord> records = await service.FileLogAsync(
            depotFile,
            new B4U.Perforce.Models.PerforceFileLogQueryOptions(RevisionCount)
            {
                IncludeLongDescriptions = false,
                IncludeFileTypes = false,
                FollowBranches = false,
                ContentHistory = false
            }).ConfigureAwait(false);
        FileLogRecord? fileLog = records.FirstOrDefault();
        return fileLog?.Revisions.Count ?? 0;
    }

    private static bool IsSubmitted(string? submitOutput, string changeId) =>
        !string.IsNullOrWhiteSpace(submitOutput)
        && (submitOutput.Contains($"Change {changeId} submitted", StringComparison.OrdinalIgnoreCase)
            || submitOutput.Contains($"\"submittedChange\":\"{changeId}\"", StringComparison.OrdinalIgnoreCase)
            || submitOutput.Contains($"\"submittedChange\":{changeId}", StringComparison.OrdinalIgnoreCase));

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

    private static string NormalizeName(string value)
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
        return string.IsNullOrWhiteSpace(normalized) ? "b4u-revgraph-fixture" : normalized;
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
}
