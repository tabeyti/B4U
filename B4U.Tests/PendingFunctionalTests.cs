using B4U.Perforce;
using B4U.Perforce.Records;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class PendingFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_PENDING_TEST";

    [Fact]
    public async Task CreatePendingChangeAsync_CreatesNumberedChangeVisibleInPendingList()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        string? changeId = null;
        try
        {
            changeId = await service.CreatePendingChangeAsync(
                "B4U pending functional test: create",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            IReadOnlyList<ChangeRecord> pending = await service.GetPendingChangesForUserAsync(environment.AdminUser);
            Assert.Contains(pending, change => string.Equals(change.Change, changeId, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            await CleanupChangeAsync(service, changeId, []);
        }
    }

    [Fact]
    public async Task AddFileToNumberedChange_AppearsInOpenedAndRevertsCleanly()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        string? clientRoot = await FunctionalTestEnvironment.ReadClientRootAsync(service);
        if (string.IsNullOrWhiteSpace(clientRoot) || !Directory.Exists(clientRoot))
        {
            Console.WriteLine("SKIP: p4 info did not expose an existing Client root.");
            return;
        }

        string scratchDirectory = Path.Combine(clientRoot, "b4u-pending-functional");
        Directory.CreateDirectory(scratchDirectory);
        string localPath = Path.Combine(scratchDirectory, $"add-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(
            localPath,
            $"B4U pending add functional test {DateTimeOffset.UtcNow:O}",
            TestContext.Current.CancellationToken);

        string? changeId = null;
        try
        {
            changeId = await service.CreatePendingChangeAsync(
                "B4U pending functional test: add",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            string? addOutput = await service.RunRawAsync("add", ["-c", changeId!, localPath]);
            Assert.False(string.IsNullOrWhiteSpace(addOutput));

            IReadOnlyList<OpenedFileRecord> opened = await service.OpenedAsync(changeId!, TestContext.Current.CancellationToken);
            OpenedFileRecord added = Assert.Single(opened, file =>
                string.Equals(file.Action, "add", StringComparison.OrdinalIgnoreCase)
                && string.Equals(file.Change, changeId, StringComparison.OrdinalIgnoreCase));
            Assert.False(string.IsNullOrWhiteSpace(added.DepotFile));

            IReadOnlyList<ChangeFileRecord> files = await service.ChangeFilesAsync(changeId!, TestContext.Current.CancellationToken);
            Assert.Contains(files, file =>
                string.Equals(file.Action, "add", StringComparison.OrdinalIgnoreCase)
                && string.Equals(file.DepotFile, added.DepotFile, StringComparison.OrdinalIgnoreCase));

            _ = await service.RunRawAsync("revert", ["-c", changeId!, localPath]);
            IReadOnlyList<OpenedFileRecord> afterRevert = await service.OpenedAsync(changeId!, TestContext.Current.CancellationToken);
            Assert.Empty(afterRevert);
        }
        finally
        {
            await CleanupChangeAsync(service, changeId, [localPath]);
            if (File.Exists(localPath))
            {
                File.Delete(localPath);
            }
        }
    }

    [Fact]
    public async Task EditTrackedFileInNumberedChange_AppearsInOpenedAndRevertsCleanly()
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
            Console.WriteLine("SKIP: No synced tracked file was found under the current client root.");
            return;
        }

        string? changeId = null;
        try
        {
            changeId = await service.CreatePendingChangeAsync(
                "B4U pending functional test: edit",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            IReadOnlyList<EditRecord> editRecords = await service.EditAsync(
                [trackedFile.Value.localPath],
                changeId,
                TestContext.Current.CancellationToken);
            Assert.NotEmpty(editRecords);

            IReadOnlyList<OpenedFileRecord> opened = await service.OpenedAsync(changeId!, TestContext.Current.CancellationToken);
            Assert.Contains(opened, file =>
                string.Equals(file.Action, "edit", StringComparison.OrdinalIgnoreCase)
                && string.Equals(file.DepotFile, trackedFile.Value.depotPath, StringComparison.OrdinalIgnoreCase));

            _ = await service.RunRawAsync("revert", ["-c", changeId!, trackedFile.Value.localPath]);
            IReadOnlyList<OpenedFileRecord> afterRevert = await service.OpenedAsync(changeId!, TestContext.Current.CancellationToken);
            Assert.Empty(afterRevert);
        }
        finally
        {
            await CleanupChangeAsync(service, changeId, trackedFile is null ? [] : [trackedFile.Value.localPath]);
        }
    }

    [Fact]
    public async Task DeleteTrackedFileInNumberedChange_AppearsInOpenedAndRevertsCleanly()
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
            Console.WriteLine("SKIP: No synced tracked file was found under the current client root.");
            return;
        }

        string? changeId = null;
        try
        {
            changeId = await service.CreatePendingChangeAsync(
                "B4U pending functional test: delete",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            string? deleteOutput = await service.DeleteAsync(
                [trackedFile.Value.localPath],
                changeId,
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(deleteOutput));

            IReadOnlyList<OpenedFileRecord> opened = await service.OpenedAsync(changeId!, TestContext.Current.CancellationToken);
            Assert.Contains(opened, file =>
                string.Equals(file.Action, "delete", StringComparison.OrdinalIgnoreCase)
                && string.Equals(file.DepotFile, trackedFile.Value.depotPath, StringComparison.OrdinalIgnoreCase));

            _ = await service.RunRawAsync("revert", ["-c", changeId!, trackedFile.Value.localPath]);
            Assert.True(File.Exists(trackedFile.Value.localPath));

            IReadOnlyList<OpenedFileRecord> afterRevert = await service.OpenedAsync(changeId!, TestContext.Current.CancellationToken);
            Assert.Empty(afterRevert);
        }
        finally
        {
            await CleanupChangeAsync(service, changeId, trackedFile is null ? [] : [trackedFile.Value.localPath]);
        }
    }

    private static async Task CleanupChangeAsync(
        PerforceService service,
        string? changeId,
        IReadOnlyList<string> paths)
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
            // Best-effort cleanup; the test assertion should remain the primary failure signal.
        }
    }
}
