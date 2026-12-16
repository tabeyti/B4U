using B4U.Perforce;
using B4U.Perforce.Records;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class ShelvingFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_SHELVING_TEST";

    [Fact]
    public async Task ShelveUnshelveAndDeleteShelvedFile_RoundTripsNumberedChange()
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

        string scratchDirectory = Path.Combine(clientRoot, "b4u-shelving-functional");
        Directory.CreateDirectory(scratchDirectory);
        string localPath = Path.Combine(scratchDirectory, $"shelve-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(
            localPath,
            $"B4U shelving functional test {DateTimeOffset.UtcNow:O}",
            TestContext.Current.CancellationToken);

        string? sourceChangeId = null;
        string? targetChangeId = null;
        string? depotFile = null;
        try
        {
            sourceChangeId = await service.CreatePendingChangeAsync(
                "B4U shelving functional test: source",
                TestContext.Current.CancellationToken);
            targetChangeId = await service.CreatePendingChangeAsync(
                "B4U shelving functional test: target",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(sourceChangeId));
            Assert.False(string.IsNullOrWhiteSpace(targetChangeId));

            string? addOutput = await service.RunRawAsync("add", ["-c", sourceChangeId!, localPath]);
            Assert.False(string.IsNullOrWhiteSpace(addOutput));

            IReadOnlyList<ShelveRecord> shelved = await service.ShelveAsync(
                sourceChangeId!,
                [localPath],
                cancellationToken: TestContext.Current.CancellationToken);
            ShelveRecord shelvedFile = Assert.Single(shelved, file =>
                string.Equals(file.Action, "add", StringComparison.OrdinalIgnoreCase));
            depotFile = shelvedFile.DepotFile;
            Assert.False(string.IsNullOrWhiteSpace(depotFile));

            IReadOnlyList<DescribeFile> described = await service.DescribeShelvedFilesAsync(
                sourceChangeId!,
                TestContext.Current.CancellationToken);
            Assert.Contains(described, file => string.Equals(file.DepotFile, depotFile, StringComparison.OrdinalIgnoreCase));

            _ = await service.RunRawAsync("revert", ["-c", sourceChangeId!, localPath]);
            if (File.Exists(localPath))
            {
                File.Delete(localPath);
            }

            IReadOnlyList<UnshelveRecord> unshelved = await service.UnshelveAsync(
                sourceChangeId!,
                targetChangeId!,
                [depotFile!],
                TestContext.Current.CancellationToken);
            Assert.NotEmpty(unshelved);
            Assert.True(File.Exists(localPath));

            IReadOnlyList<OpenedFileRecord> targetOpened = await service.OpenedAsync(
                targetChangeId!,
                TestContext.Current.CancellationToken);
            Assert.Contains(targetOpened, file =>
                string.Equals(file.Action, "add", StringComparison.OrdinalIgnoreCase)
                && string.Equals(file.DepotFile, depotFile, StringComparison.OrdinalIgnoreCase));

            _ = await service.DeleteShelvedFilesAsync(
                sourceChangeId!,
                [depotFile!],
                TestContext.Current.CancellationToken);

            IReadOnlyList<DescribeFile> afterDelete = await service.DescribeShelvedFilesAsync(
                sourceChangeId!,
                TestContext.Current.CancellationToken);
            Assert.DoesNotContain(afterDelete, file => string.Equals(file.DepotFile, depotFile, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            await CleanupChangeAsync(service, targetChangeId, [localPath]);
            await CleanupChangeAsync(service, sourceChangeId, [localPath]);
            if (!string.IsNullOrWhiteSpace(sourceChangeId) && !string.IsNullOrWhiteSpace(depotFile))
            {
                try
                {
                    _ = await service.DeleteShelvedFilesAsync(sourceChangeId, [depotFile], TestContext.Current.CancellationToken);
                }
                catch
                {
                    // Best-effort cleanup only.
                }
            }

            if (File.Exists(localPath))
            {
                File.Delete(localPath);
            }
        }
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
