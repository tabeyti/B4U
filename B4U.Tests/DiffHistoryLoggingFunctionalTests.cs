using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Tools;
using Serilog;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class DiffHistoryLoggingFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_DIFF_HISTORY_TEST";

    [Fact]
    public async Task DiffAsync_WithOpenedEdit_ReturnsWorkspaceDiff()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file was found under the current client root.");
            return;
        }

        string? changeId = null;
        FileAttributes? originalAttributes = null;
        try
        {
            changeId = await service.CreatePendingChangeAsync(
                "B4U diff functional test: workspace edit",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            IReadOnlyList<EditRecord> editRecords = await service.EditAsync(
                [trackedFile.Value.localPath],
                changeId,
                TestContext.Current.CancellationToken);
            Assert.NotEmpty(editRecords);

            originalAttributes = File.GetAttributes(trackedFile.Value.localPath);
            File.SetAttributes(trackedFile.Value.localPath, originalAttributes.Value & ~FileAttributes.ReadOnly);
            await File.AppendAllTextAsync(
                trackedFile.Value.localPath,
                $"{Environment.NewLine}B4U diff functional test {DateTimeOffset.UtcNow:O}",
                TestContext.Current.CancellationToken);

            IReadOnlyList<FileDiff> diffs = await service.DiffAsync(
                trackedFile.Value.localPath,
                numContext: 5,
                TestContext.Current.CancellationToken);
            FileDiff diff = Assert.Single(diffs);
            Assert.False(string.IsNullOrWhiteSpace(diff.RightFile));
            Assert.Contains("B4U diff functional test", diff.Text, StringComparison.Ordinal);
        }
        finally
        {
            await CleanupChangeAsync(service, changeId, trackedFile is null ? [] : [trackedFile.Value.localPath]);
            if (originalAttributes.HasValue && trackedFile is not null && File.Exists(trackedFile.Value.localPath))
            {
                File.SetAttributes(trackedFile.Value.localPath, originalAttributes.Value);
            }
        }
    }

    [Fact]
    public async Task Diff2Async_WithShelvedEditAgainstHave_ReturnsShelvedDiff()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file was found under the current client root.");
            return;
        }

        string? changeId = null;
        FileAttributes? originalAttributes = null;
        try
        {
            IReadOnlyList<FStatRecord> fstat = await service.FstatAsync(
                trackedFile.Value.localPath,
                TestContext.Current.CancellationToken);
            FStatRecord fileState = Assert.Single(fstat);
            Assert.True(fileState.HaveRev > 0);

            changeId = await service.CreatePendingChangeAsync(
                "B4U diff functional test: shelved edit",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            IReadOnlyList<EditRecord> editRecords = await service.EditAsync(
                [trackedFile.Value.localPath],
                changeId,
                TestContext.Current.CancellationToken);
            Assert.NotEmpty(editRecords);

            originalAttributes = File.GetAttributes(trackedFile.Value.localPath);
            File.SetAttributes(trackedFile.Value.localPath, originalAttributes.Value & ~FileAttributes.ReadOnly);
            await File.AppendAllTextAsync(
                trackedFile.Value.localPath,
                $"{Environment.NewLine}B4U shelved diff functional test {DateTimeOffset.UtcNow:O}",
                TestContext.Current.CancellationToken);

            IReadOnlyList<ShelveRecord> shelved = await service.ShelveAsync(
                changeId!,
                [trackedFile.Value.localPath],
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Contains(shelved, file => string.Equals(file.DepotFile, trackedFile.Value.depotPath, StringComparison.OrdinalIgnoreCase));

            IReadOnlyList<FileDiff> diffs = await service.Diff2Async(
                $"{trackedFile.Value.depotPath}#{fileState.HaveRev}",
                $"{trackedFile.Value.depotPath}@={changeId}",
                numContext: 5,
                TestContext.Current.CancellationToken);
            FileDiff diff = Assert.Single(diffs);
            Assert.True(diff.IsDiff2);
            Assert.Contains("B4U shelved diff functional test", diff.Text, StringComparison.Ordinal);
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(changeId) && trackedFile is not null)
            {
                try
                {
                    _ = await service.DeleteShelvedFilesAsync(
                        changeId,
                        [trackedFile.Value.depotPath],
                        TestContext.Current.CancellationToken);
                }
                catch
                {
                    // Best-effort cleanup only.
                }
            }

            await CleanupChangeAsync(service, changeId, trackedFile is null ? [] : [trackedFile.Value.localPath]);
            if (originalAttributes.HasValue && trackedFile is not null && File.Exists(trackedFile.Value.localPath))
            {
                File.SetAttributes(trackedFile.Value.localPath, originalAttributes.Value);
            }
        }
    }

    [Fact]
    public async Task ShelvedEditAgainstWorkspace_ResolvesDistinctShelvedAndWorkspaceContent()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file was found under the current client root.");
            return;
        }

        string? changeId = null;
        FileAttributes? originalAttributes = null;
        string shelvedMarker = $"B4U shelved baseline functional test {DateTimeOffset.UtcNow:O}";
        string workspaceMarker = $"B4U workspace-after-shelve functional test {DateTimeOffset.UtcNow:O}";
        try
        {
            changeId = await service.CreatePendingChangeAsync(
                "B4U diff functional test: shelved against workspace",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            IReadOnlyList<EditRecord> editRecords = await service.EditAsync(
                [trackedFile.Value.localPath],
                changeId,
                TestContext.Current.CancellationToken);
            Assert.NotEmpty(editRecords);

            originalAttributes = File.GetAttributes(trackedFile.Value.localPath);
            File.SetAttributes(trackedFile.Value.localPath, originalAttributes.Value & ~FileAttributes.ReadOnly);
            await File.AppendAllTextAsync(
                trackedFile.Value.localPath,
                $"{Environment.NewLine}{shelvedMarker}",
                TestContext.Current.CancellationToken);

            IReadOnlyList<ShelveRecord> shelved = await service.ShelveAsync(
                changeId!,
                [trackedFile.Value.localPath],
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Contains(shelved, file => string.Equals(file.DepotFile, trackedFile.Value.depotPath, StringComparison.OrdinalIgnoreCase));

            await File.AppendAllTextAsync(
                trackedFile.Value.localPath,
                $"{Environment.NewLine}{workspaceMarker}",
                TestContext.Current.CancellationToken);

            string shelvedSpec = $"{trackedFile.Value.depotPath}@={changeId}";
            string? shelvedContent = await service.PrintToStringAsync(
                shelvedSpec,
                TestContext.Current.CancellationToken);
            string workspaceContent = await File.ReadAllTextAsync(
                trackedFile.Value.localPath,
                TestContext.Current.CancellationToken);

            Assert.NotNull(shelvedContent);
            Assert.Contains(shelvedMarker, shelvedContent!, StringComparison.Ordinal);
            Assert.DoesNotContain(workspaceMarker, shelvedContent!, StringComparison.Ordinal);
            Assert.Contains(shelvedMarker, workspaceContent, StringComparison.Ordinal);
            Assert.Contains(workspaceMarker, workspaceContent, StringComparison.Ordinal);

            IReadOnlyList<FileDiff> diffs = await service.DiffAsync(
                shelvedSpec,
                numContext: 5,
                TestContext.Current.CancellationToken);
            Assert.NotEmpty(diffs);
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(changeId) && trackedFile is not null)
            {
                try
                {
                    _ = await service.DeleteShelvedFilesAsync(
                        changeId,
                        [trackedFile.Value.depotPath],
                        TestContext.Current.CancellationToken);
                }
                catch
                {
                    // Best-effort cleanup only.
                }
            }

            await CleanupChangeAsync(service, changeId, trackedFile is null ? [] : [trackedFile.Value.localPath]);
            if (originalAttributes.HasValue && trackedFile is not null && File.Exists(trackedFile.Value.localPath))
            {
                File.SetAttributes(trackedFile.Value.localPath, originalAttributes.Value);
            }
        }
    }

    [Fact]
    public async Task Diff2Async_WithSubmittedHistoryRevisions_ReturnsSubmittedDiff()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file was found under the current client root.");
            return;
        }

        FileLogRecord? fileLog = await service.FileLogAsync(
            trackedFile.Value.depotPath,
            maxNumRevisions: 3,
            TestContext.Current.CancellationToken);
        if (fileLog == null || fileLog.Changes.Count < 2)
        {
            Console.WriteLine($"SKIP: '{trackedFile.Value.depotPath}' does not have enough submitted history for a revision diff.");
            return;
        }

        long newerChange = fileLog.Changes[0];
        long olderChange = fileLog.Changes[1];
        if (olderChange > newerChange)
        {
            (olderChange, newerChange) = (newerChange, olderChange);
        }

        IReadOnlyList<FileDiff> diffs = await service.Diff2Async(
            $"{fileLog.DepotFile}@{olderChange}",
            $"{fileLog.DepotFile}@{newerChange}",
            numContext: 5,
            TestContext.Current.CancellationToken);
        if (diffs.Count == 0)
        {
            Console.WriteLine($"SKIP: '{fileLog.DepotFile}' submitted revisions {olderChange} and {newerChange} are identical.");
            return;
        }

        FileDiff diff = Assert.Single(diffs);
        Assert.True(diff.IsDiff2);
        Assert.Equal($"{fileLog.DepotFile}@{olderChange}", diff.LeftFile);
        Assert.Equal($"{fileLog.DepotFile}@{newerChange}", diff.RightFile);
        Assert.False(string.IsNullOrWhiteSpace(diff.Text));
    }

    [Fact]
    public async Task HistoryApis_ReturnFileUserAndSubmittedChangeDetails()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file was found under the current client root.");
            return;
        }

        FileLogRecord? fileLog = await service.FileLogAsync(
            trackedFile.Value.depotPath,
            maxNumRevisions: 2,
            TestContext.Current.CancellationToken);
        Assert.NotNull(fileLog);
        Assert.Equal(trackedFile.Value.depotPath, fileLog!.DepotFile);
        Assert.NotEmpty(fileLog.Changes);

        string pathRoot = GetDepotRoot(trackedFile.Value.depotPath);
        IReadOnlyList<ChangeRecord> recentChanges = await service.GetRecentChanges(
            pathRoot,
            maxResults: 10,
            TestContext.Current.CancellationToken);
        ChangeRecord submitted = Assert.Single(recentChanges.Take(1));
        Assert.False(string.IsNullOrWhiteSpace(submitted.Change));
        Assert.False(string.IsNullOrWhiteSpace(submitted.User));

        IReadOnlyList<ChangeRecord> userChanges = await service.GetRecentChangesByUser(
            submitted.User,
            maxResults: 10,
            TestContext.Current.CancellationToken);
        Assert.Contains(userChanges, change => string.Equals(change.User, submitted.User, StringComparison.OrdinalIgnoreCase));

        IReadOnlyList<DescribeRecord> described = await service.DescribeAsync(
            [submitted.Change],
            numFiles: 25,
            cancellationToken: TestContext.Current.CancellationToken);
        DescribeRecord describe = Assert.Single(described);
        Assert.Equal(submitted.Change, describe.Change);
    }

    [Fact]
    public async Task CommandLogService_CapturesLivePerforceCommandTelemetry()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        var commandLog = new CommandLogService(new LoggerConfiguration().CreateLogger(), service);

        InfoRecord? info = await service.GetInfo();
        IReadOnlyList<UserRecord> users = await service.UsersAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(info);
        Assert.NotEmpty(users);
        Assert.Equal(0, commandLog.ActiveCommandCount);

        IReadOnlyList<CommandLogEntry> entries = commandLog.GetEntriesSnapshot();
        Assert.Contains(entries, entry =>
            entry.Status == "Success"
            && entry.CommandText.Equals("p4 info", StringComparison.OrdinalIgnoreCase)
            && entry.HasDetail
            && entry.DetailText.Contains("Status: Success", StringComparison.Ordinal));
        Assert.Contains(entries, entry =>
            entry.Status == "Success"
            && entry.CommandText.Equals("p4 users", StringComparison.OrdinalIgnoreCase));
    }

    private static string GetDepotRoot(string depotPath)
    {
        string[] segments = depotPath[2..].Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= 2
            ? $"//{segments[0]}/{segments[1]}/..."
            : $"{depotPath}/...";
    }

    private static async Task CleanupChangeAsync(PerforceService service, string? changeId, IReadOnlyList<string> paths)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            return;
        }

        try
        {
            if (paths.Count > 0)
            {
                List<string> args = ["-c", changeId];
                args.AddRange(paths);
                _ = await service.RunRawAsync("revert", args.ToArray());
            }

            _ = await service.DeleteChangesDetailedAsync([changeId], TestContext.Current.CancellationToken);
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }
}
