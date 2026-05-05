using B4U.Configuration;
using B4U.Models;
using B4U.Perforce;
using B4U.Services;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class ExternalToolsFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_EXTERNALTOOLS_TEST";

    [Fact]
    public async Task SuccessfulAndFailingTools_ReturnProcessResultsWithLiveContext()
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

        string settingsPath = Path.Combine(Path.GetTempPath(), $"b4u-external-tools-{Guid.NewGuid():N}.json");
        using var toolService = new ExternalToolService(Serilog.Log.Logger, new ExternalToolSettings(settingsPath));
        ExternalToolExecutionContext context = new()
        {
            DepotFiles = [trackedFile.Value.depotPath],
            LocalFiles = [trackedFile.Value.localPath],
            ChangelistNumber = "12345",
            User = environment.AdminUser,
            Port = environment.Port,
            Client = environment.AdminClient,
            LocalDirectory = Path.GetDirectoryName(trackedFile.Value.localPath)
        };

        try
        {
            var successTool = new ExternalToolDefinition
            {
                Id = "success-tool",
                Name = "Functional Success",
                Application = "cmd.exe",
                Arguments = "/c echo %d %f %c %u $c $p $r",
                RunInBackground = true
            };

            ExternalToolResult success = await toolService.ExecuteAsync(successTool, context);

            Assert.True(success.Success, success.ErrorMessage ?? success.StandardError);
            Assert.Equal(0, success.ExitCode);
            Assert.Contains(trackedFile.Value.depotPath, success.StandardOutput);
            Assert.Contains(trackedFile.Value.localPath, success.StandardOutput);
            Assert.Contains("12345", success.StandardOutput);
            Assert.Contains(environment.AdminUser, success.StandardOutput);
            Assert.Contains(environment.AdminClient, success.StandardOutput);
            Assert.Contains(environment.Port, success.StandardOutput);

            var failingTool = new ExternalToolDefinition
            {
                Id = "failing-tool",
                Name = "Functional Failure",
                Application = "cmd.exe",
                Arguments = "/c exit /b 7",
                RunInBackground = true
            };

            ExternalToolResult failure = await toolService.ExecuteAsync(failingTool, context);

            Assert.False(failure.Success);
            Assert.Equal(7, failure.ExitCode);
        }
        finally
        {
            if (File.Exists(settingsPath))
            {
                File.Delete(settingsPath);
            }
        }
    }

    [Fact]
    public async Task SubmitOverride_ReceivesDisposableLiveChangelistWithoutSubmitting()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        string? changeId = null;
        string settingsPath = Path.Combine(Path.GetTempPath(), $"b4u-submit-override-{Guid.NewGuid():N}.json");
        using var toolService = new ExternalToolService(Serilog.Log.Logger, new ExternalToolSettings(settingsPath));

        try
        {
            changeId = await service.CreatePendingChangeAsync(
                $"B4U external tools functional test {Guid.NewGuid():N}",
                TestContext.Current.CancellationToken);
            if (string.IsNullOrWhiteSpace(changeId))
            {
                Console.WriteLine("SKIP: Could not create a disposable pending changelist for submit override validation.");
                return;
            }

            var overrideTool = new ExternalToolDefinition
            {
                Id = "submit-override",
                Name = "Submit Override",
                Application = "cmd.exe",
                Arguments = "/c echo submit %c $c $u $p",
                RunInBackground = true,
                IsEnabled = true
            };
            toolService.AddTool(overrideTool);
            toolService.SetSubmitOverrideTool(overrideTool.Id);

            ExternalToolResult result = await toolService.ExecuteSubmitOverrideAsync(
                changeId,
                new ExternalToolExecutionContext
                {
                    User = environment.AdminUser,
                    Port = environment.Port,
                    Client = environment.AdminClient
                });

            Assert.True(result.Success, result.ErrorMessage ?? result.StandardError);
            Assert.Contains($"submit {changeId}", result.StandardOutput);
            Assert.Contains(environment.AdminClient, result.StandardOutput);
            Assert.Contains(environment.AdminUser, result.StandardOutput);
            Assert.Contains(environment.Port, result.StandardOutput);
        }
        finally
        {
            if (!string.IsNullOrWhiteSpace(changeId))
            {
                _ = await service.DeleteChangesDetailedAsync([changeId], TestContext.Current.CancellationToken);
            }

            if (File.Exists(settingsPath))
            {
                File.Delete(settingsPath);
            }
        }
    }
}
