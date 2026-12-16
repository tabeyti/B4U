using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class ReconcileFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_RECONCILE_TEST";

    [Fact]
    public async Task StatusPreviewAndReconcileApply_LocalAddToNumberedChange()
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

        string scratchDirectory = Path.Combine(clientRoot, "b4u-reconcile-functional");
        Directory.CreateDirectory(scratchDirectory);
        string localPath = Path.Combine(scratchDirectory, $"reconcile-add-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(
            localPath,
            $"B4U reconcile add functional test {DateTimeOffset.UtcNow:O}",
            TestContext.Current.CancellationToken);

        string? changeId = null;
        try
        {
            IReadOnlyList<ReconcilePreviewRecord> preview = await service.StatusPreviewAsync(
                [localPath],
                includeEdits: false,
                includeAdds: true,
                includeDeletes: false,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Contains(preview, item => item.Category == "Add" && PathsEqual(item.LocalPath, localPath));

            changeId = await service.CreatePendingChangeAsync(
                "B4U reconcile functional test: add",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            string? output = await service.ReconcileAsync(
                [localPath],
                includeEdits: false,
                includeAdds: true,
                includeDeletes: false,
                changeId: changeId,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(output));

            IReadOnlyList<OpenedFileRecord> opened = await service.OpenedAsync(changeId!, TestContext.Current.CancellationToken);
            Assert.Contains(opened, file => string.Equals(file.Action, "add", StringComparison.OrdinalIgnoreCase));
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
    public async Task StatusPreviewAndReconcileApply_OfflineEditToNumberedChange()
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
        FileAttributes? originalAttributes = null;
        try
        {
            originalAttributes = File.GetAttributes(trackedFile.Value.localPath);
            File.SetAttributes(trackedFile.Value.localPath, originalAttributes.Value & ~FileAttributes.ReadOnly);
            await File.AppendAllTextAsync(
                trackedFile.Value.localPath,
                $"{Environment.NewLine}B4U reconcile edit functional test {DateTimeOffset.UtcNow:O}",
                TestContext.Current.CancellationToken);

            IReadOnlyList<ReconcilePreviewRecord> preview = await service.StatusPreviewAsync(
                [trackedFile.Value.localPath],
                includeEdits: true,
                includeAdds: false,
                includeDeletes: false,
                cancellationToken: TestContext.Current.CancellationToken);
            if (preview.Count == 0)
            {
                Console.WriteLine($"SKIP: p4 status did not report an offline edit for '{trackedFile.Value.localPath}'.");
                return;
            }

            Assert.Contains(preview, item =>
                item.Category == "Edit"
                && string.Equals(item.DepotFile, trackedFile.Value.depotPath, StringComparison.OrdinalIgnoreCase));

            changeId = await service.CreatePendingChangeAsync(
                "B4U reconcile functional test: edit",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            string? output = await service.ReconcileAsync(
                [trackedFile.Value.localPath],
                includeEdits: true,
                includeAdds: false,
                includeDeletes: false,
                changeId: changeId,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(output));

            IReadOnlyList<OpenedFileRecord> opened = await service.OpenedAsync(changeId!, TestContext.Current.CancellationToken);
            Assert.Contains(opened, file =>
                string.Equals(file.Action, "edit", StringComparison.OrdinalIgnoreCase)
                && string.Equals(file.DepotFile, trackedFile.Value.depotPath, StringComparison.OrdinalIgnoreCase));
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
    public async Task StatusPreviewAndReconcileApply_LocalDeleteToNumberedChange()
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
        FileAttributes? originalAttributes = null;
        try
        {
            originalAttributes = File.GetAttributes(trackedFile.Value.localPath);
            File.SetAttributes(trackedFile.Value.localPath, originalAttributes.Value & ~FileAttributes.ReadOnly);
            File.Delete(trackedFile.Value.localPath);

            IReadOnlyList<ReconcilePreviewRecord> preview = await service.StatusPreviewAsync(
                [trackedFile.Value.localPath],
                includeEdits: false,
                includeAdds: false,
                includeDeletes: true,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Contains(preview, item =>
                item.Category == "Delete"
                && string.Equals(item.DepotFile, trackedFile.Value.depotPath, StringComparison.OrdinalIgnoreCase));

            changeId = await service.CreatePendingChangeAsync(
                "B4U reconcile functional test: delete",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            string? output = await service.ReconcileAsync(
                [trackedFile.Value.localPath],
                includeEdits: false,
                includeAdds: false,
                includeDeletes: true,
                changeId: changeId,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(output));

            IReadOnlyList<OpenedFileRecord> opened = await service.OpenedAsync(changeId!, TestContext.Current.CancellationToken);
            Assert.Contains(opened, file =>
                string.Equals(file.Action, "delete", StringComparison.OrdinalIgnoreCase)
                && string.Equals(file.DepotFile, trackedFile.Value.depotPath, StringComparison.OrdinalIgnoreCase));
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
    public async Task StatusPreviewWithAccumulatorAsync_WhenCancelledBeforeStart_ThrowsOperationCanceledException()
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

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var accumulator = new ReconcilePreviewProgressAccumulator();
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            service.StatusPreviewWithAccumulatorAsync(
                [clientRoot],
                accumulator,
                cancellationToken: cts.Token));
    }

    [Fact]
    public async Task StatusPreviewAndReconcileApply_OfflineMoveToNumberedChange_WhenServerDetectsMove()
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

        string sourcePath = trackedFile.Value.localPath;
        string targetPath = Path.Combine(
            Path.GetDirectoryName(sourcePath) ?? string.Empty,
            $"{Path.GetFileNameWithoutExtension(sourcePath)}-b4u-move-{Guid.NewGuid():N}{Path.GetExtension(sourcePath)}");

        string? changeId = null;
        FileAttributes? originalAttributes = null;
        try
        {
            originalAttributes = File.GetAttributes(sourcePath);
            File.SetAttributes(sourcePath, originalAttributes.Value & ~FileAttributes.ReadOnly);
            File.Move(sourcePath, targetPath);

            IReadOnlyList<ReconcilePreviewRecord> preview = await service.StatusPreviewAsync(
                [sourcePath, targetPath],
                includeEdits: false,
                includeAdds: true,
                includeDeletes: true,
                detectMoves: true,
                cancellationToken: TestContext.Current.CancellationToken);
            if (!preview.Any(item => item.Category == "Move"))
            {
                Console.WriteLine("SKIP: p4 status did not classify the offline add/delete pair as a move.");
                return;
            }

            changeId = await service.CreatePendingChangeAsync(
                "B4U reconcile functional test: move",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(changeId));

            string? output = await service.ReconcileAsync(
                [sourcePath, targetPath],
                includeEdits: false,
                includeAdds: true,
                includeDeletes: true,
                detectMoves: true,
                changeId: changeId,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(output));

            IReadOnlyList<OpenedFileRecord> opened = await service.OpenedAsync(changeId!, TestContext.Current.CancellationToken);
            Assert.Contains(opened, file => file.Action.StartsWith("move/", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            await CleanupChangeAsync(service, changeId, [sourcePath, targetPath]);
            if (!File.Exists(sourcePath) && File.Exists(targetPath))
            {
                File.Move(targetPath, sourcePath);
            }
            else if (File.Exists(sourcePath) && File.Exists(targetPath))
            {
                File.Delete(targetPath);
            }

            if (originalAttributes.HasValue && File.Exists(sourcePath))
            {
                File.SetAttributes(sourcePath, originalAttributes.Value);
            }
        }
    }

    private static bool PathsEqual(string left, string right) =>
        string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);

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
