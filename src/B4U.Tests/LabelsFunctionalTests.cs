using B4U.Perforce;
using B4U.Perforce.Records;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class LabelsFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_LABELS_TEST";

    [Fact]
    public async Task LabelLifecycle_CreateTagListAndDelete_WorksAgainstLiveServer()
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

        string labelName = $"b4u-func-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}"[..40];
        LabelSpecRecord spec = new()
        {
            Label = labelName,
            Owner = environment.AdminUser,
            Description = "B4U functional label lifecycle test",
            Options = "unlocked noautoreload",
            ViewText = "//..."
        };

        LabelOperationResult saveResult = await service.SaveLabelSpecAsync(spec, cancellationToken: TestContext.Current.CancellationToken);
        if (!saveResult.Success)
        {
            Assert.Fail($"Could not create test label '{labelName}': {saveResult.Message}");
        }

        try
        {
            LabelOperationResult previewTag = await service.TagFilesWithLabelAsync(
                labelName,
                [trackedFile.Value.depotPath],
                new LabelTagOptions { PreviewOnly = true },
                TestContext.Current.CancellationToken);
            Assert.True(previewTag.Success);

            LabelOperationResult applyTag = await service.TagFilesWithLabelAsync(
                labelName,
                [trackedFile.Value.depotPath],
                new LabelTagOptions(),
                TestContext.Current.CancellationToken);
            Assert.True(applyTag.Success);

            IReadOnlyList<FilesFileRecord> files = await service.LabelFilesAsync(
                labelName,
                maxFiles: 500,
                TestContext.Current.CancellationToken);
            Assert.Contains(files, file => string.Equals(file.DepotFile, trackedFile.Value.depotPath, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _ = await service.DeleteLabelAsync(labelName, cancellationToken: TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task SyncToLabel_PathScoped_SucceedsAgainstLiveServer()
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

        string labelName = $"b4u-sync-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}"[..40];
        LabelSpecRecord spec = new()
        {
            Label = labelName,
            Owner = environment.AdminUser,
            Description = "B4U functional sync-to-label test",
            Options = "unlocked noautoreload",
            ViewText = "//..."
        };

        LabelOperationResult saveResult = await service.SaveLabelSpecAsync(spec, cancellationToken: TestContext.Current.CancellationToken);
        if (!saveResult.Success)
        {
            Assert.Fail($"Could not create test label '{labelName}': {saveResult.Message}");
        }

        try
        {
            LabelOperationResult tagResult = await service.TagFilesWithLabelAsync(
                labelName,
                [trackedFile.Value.depotPath],
                new LabelTagOptions(),
                TestContext.Current.CancellationToken);
            Assert.True(tagResult.Success);

            IReadOnlyList<SyncRecord> syncResult = await service.SyncAsync(
                [trackedFile.Value.depotPath],
                $"@{labelName}",
                options: null,
                progress: null,
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(syncResult);
        }
        finally
        {
            _ = await service.DeleteLabelAsync(labelName, cancellationToken: TestContext.Current.CancellationToken);
        }
    }
}
