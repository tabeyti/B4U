using B4U.Configuration;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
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

    [Fact]
    public async Task SubmitOverrideModes_ExerciseReplacementAndSubmitOnSuccess()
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

        string settingsPath = Path.Combine(Path.GetTempPath(), $"b4u-submit-override-modes-{Guid.NewGuid():N}.json");
        string replacementMarkerPath = Path.Combine(Path.GetTempPath(), $"b4u-submit-replace-{Guid.NewGuid():N}.txt");
        string conditionalMarkerPath = Path.Combine(Path.GetTempPath(), $"b4u-submit-conditional-{Guid.NewGuid():N}.txt");
        string scratchDirectory = Path.Combine(clientRoot, "b4u-externaltools-functional");
        string localPath = Path.Combine(scratchDirectory, $"submit-success-{Guid.NewGuid():N}.txt");

        string? replacementChangeId = null;
        string? submitChangeId = null;
        string? cleanupChangeId = null;
        using var toolService = new ExternalToolService(Serilog.Log.Logger, new ExternalToolSettings(settingsPath));
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));

        try
        {
            replacementChangeId = await service.CreatePendingChangeAsync(
                $"B4U external tools replacement override functional test {Guid.NewGuid():N}",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(replacementChangeId));

            var replacementTool = new ExternalToolDefinition
            {
                Id = "submit-replacement-tool",
                Name = "Submit Replacement Tool",
                Application = "cmd.exe",
                Arguments = $"/c echo replace %c $c $u $p > \"{replacementMarkerPath}\"",
                RunInBackground = true,
                IsEnabled = true
            };
            toolService.AddTool(replacementTool);
            toolService.SetSubmitOverrideTool(replacementTool.Id);
            toolService.SetSubmitOverrideBehavior(ExternalToolOverrideBehavior.ReplaceNativeOperation);

            ExternalToolResult replacementResult = await toolService.ExecuteSubmitOverrideAsync(
                replacementChangeId!,
                BuildSubmitContext(environment));

            Assert.True(replacementResult.Success, replacementResult.ErrorMessage ?? replacementResult.StandardError);
            string replacementMarker = await File.ReadAllTextAsync(replacementMarkerPath, TestContext.Current.CancellationToken);
            Assert.Contains($"replace {replacementChangeId}", replacementMarker);
            Assert.Contains(environment.AdminClient, replacementMarker);
            Assert.Contains(environment.AdminUser, replacementMarker);
            Assert.Contains(environment.Port, replacementMarker);

            IReadOnlyList<ChangeRecord> pendingAfterReplacement =
                await service.GetPendingChangesForUserAsync(environment.AdminUser);
            Assert.Contains(pendingAfterReplacement, change =>
                string.Equals(change.Change, replacementChangeId, StringComparison.OrdinalIgnoreCase));

            Directory.CreateDirectory(scratchDirectory);
            await File.WriteAllTextAsync(
                localPath,
                $"B4U submit-on-success functional test {DateTimeOffset.UtcNow:O}",
                TestContext.Current.CancellationToken);

            submitChangeId = await service.CreatePendingChangeAsync(
                $"B4U external tools submit-on-success functional test {Guid.NewGuid():N}",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(submitChangeId));

            string? addOutput = await service.RunRawAsync("add", ["-c", submitChangeId!, localPath]);
            Assert.False(string.IsNullOrWhiteSpace(addOutput));

            var conditionalTool = new ExternalToolDefinition
            {
                Id = "submit-conditional-tool",
                Name = "Submit Conditional Tool",
                Application = "cmd.exe",
                Arguments = $"/c echo conditional %c $c $u $p > \"{conditionalMarkerPath}\"",
                RunInBackground = true,
                IsEnabled = true
            };
            toolService.AddTool(conditionalTool);
            toolService.SetSubmitOverrideTool(conditionalTool.Id);
            toolService.SetSubmitOverrideBehavior(ExternalToolOverrideBehavior.RunThenContinueOnSuccess);
            Assert.Equal(ExternalToolOverrideBehavior.RunThenContinueOnSuccess, toolService.SubmitOverrideBehavior);

            ExternalToolResult conditionalResult = await toolService.ExecuteSubmitOverrideAsync(
                submitChangeId!,
                BuildSubmitContext(environment));
            Assert.True(conditionalResult.Success, conditionalResult.ErrorMessage ?? conditionalResult.StandardError);

            string conditionalMarker = await File.ReadAllTextAsync(conditionalMarkerPath, TestContext.Current.CancellationToken);
            Assert.Contains($"conditional {submitChangeId}", conditionalMarker);
            Assert.Contains(environment.AdminClient, conditionalMarker);
            Assert.Contains(environment.AdminUser, conditionalMarker);
            Assert.Contains(environment.Port, conditionalMarker);

            var accumulator = new SubmitProgressAccumulator();
            SubmitResult submitResult = await service.SubmitWithAccumulatorAsync(submitChangeId!, accumulator, cts.Token);

            Assert.True(submitResult.Success);
            Assert.False(string.IsNullOrWhiteSpace(submitResult.SubmittedChangeId));
            Assert.Equal(SubmitPhase.Completed, accumulator.GetSnapshot().Phase);
            submitChangeId = null;

            cleanupChangeId = await service.CreatePendingChangeAsync(
                $"B4U external tools submit-on-success cleanup {Guid.NewGuid():N}",
                TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(cleanupChangeId));

            string? deleteOutput = await service.RunRawAsync("delete", ["-c", cleanupChangeId!, localPath]);
            Assert.False(string.IsNullOrWhiteSpace(deleteOutput));

            var cleanupAccumulator = new SubmitProgressAccumulator();
            SubmitResult cleanupResult = await service.SubmitWithAccumulatorAsync(cleanupChangeId!, cleanupAccumulator, cts.Token);
            Assert.True(cleanupResult.Success);
            cleanupChangeId = null;
        }
        finally
        {
            await CleanupChangeAsync(service, replacementChangeId, []);
            await CleanupChangeAsync(service, submitChangeId, [localPath]);
            await CleanupChangeAsync(service, cleanupChangeId, [localPath]);

            if (File.Exists(settingsPath))
            {
                File.Delete(settingsPath);
            }

            if (File.Exists(replacementMarkerPath))
            {
                File.Delete(replacementMarkerPath);
            }

            if (File.Exists(conditionalMarkerPath))
            {
                File.Delete(conditionalMarkerPath);
            }
        }
    }

    private static ExternalToolExecutionContext BuildSubmitContext(FunctionalTestEnvironment environment) =>
        new()
        {
            User = environment.AdminUser,
            Port = environment.Port,
            Client = environment.AdminClient
        };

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
                List<string> revertArgs = ["-c", changeId];
                revertArgs.AddRange(paths);
                _ = await service.RunRawAsync("revert", revertArgs.ToArray());
            }

            _ = await service.DeleteChangesDetailedAsync([changeId], TestContext.Current.CancellationToken);
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }
}
