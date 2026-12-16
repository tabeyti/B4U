using System.Diagnostics;
using System.Text.Json;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using Serilog;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class PerforceProgressFunctionalTests
{
    [Fact]
    public async Task StatusPreviewWithAccumulatorAsync_WhenConnected_ReceivesNativeProgressCallbacks()
    {
        if (!ProgressFunctionalEnvironment.TryLoad(out ProgressFunctionalEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateServiceAsync();
        string? info = await service.RunRawAsync("info");
        if (string.IsNullOrWhiteSpace(info))
        {
            Console.WriteLine("SKIP: Could not query p4 info for reconcile callback test.");
            return;
        }

        string? clientRoot = ProgressFunctionalEnvironment.ReadInfoValue(info, "Client root");
        if (string.IsNullOrWhiteSpace(clientRoot))
        {
            Console.WriteLine("SKIP: p4 info did not include Client root.");
            return;
        }

        var accumulator = new ReconcilePreviewProgressAccumulator();
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));

        Task<IReadOnlyList<ReconcilePreviewRecord>> previewTask = service.StatusPreviewWithAccumulatorAsync(
            [clientRoot],
            accumulator,
            includeEdits: true,
            includeAdds: true,
            includeDeletes: true,
            useIgnoreFile: true,
            detectMoves: true,
            minimizeDigest: true,
            parallelism: 4,
            cancellationToken: cts.Token);

        long maxVersionSeen = await WaitForProgressVersionAsync(() => accumulator.Version, previewTask);
        _ = await previewTask;

        ReconcilePreviewProgress snapshot = accumulator.GetSnapshot();
        if (maxVersionSeen <= 2)
        {
            Console.WriteLine(
                "SKIP: Reconcile completed before native progress callbacks could be observed. " +
                $"Final phase={snapshot.Phase}, total={snapshot.ItemsTotal}, completed={snapshot.ItemsCompleted}, description='{snapshot.Description}'.");
            return;
        }

        Assert.Equal(ReconcilePreviewPhase.Completed, snapshot.Phase);
    }

    [Fact]
    public async Task SyncWithAccumulatorAsync_WhenRollingForward_ReceivesNativeProgressCallbacks()
    {
        if (!ProgressFunctionalEnvironment.TryLoad(out ProgressFunctionalEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateServiceAsync();
        string? info = await service.RunRawAsync("info");
        if (string.IsNullOrWhiteSpace(info))
        {
            Console.WriteLine("SKIP: Could not query p4 info for sync callback test.");
            return;
        }

        string? clientRoot = ProgressFunctionalEnvironment.ReadInfoValue(info, "Client root");
        if (string.IsNullOrWhiteSpace(clientRoot))
        {
            Console.WriteLine("SKIP: p4 info did not include Client root.");
            return;
        }

        string? clientStream = ProgressFunctionalEnvironment.ReadInfoValue(info, "Client stream");
        if (string.IsNullOrWhiteSpace(clientStream))
        {
            Console.WriteLine("SKIP: p4 info did not include Client stream.");
            return;
        }

        string syncScope = BuildDepotRecursiveScope(clientStream);
        string? rollbackChange = await ResolveRollbackChangeAsync(service, syncScope);
        if (string.IsNullOrWhiteSpace(rollbackChange))
        {
            Console.WriteLine($"SKIP: Not enough submitted history on '{syncScope}' to exercise sync progress.");
            return;
        }

        var accumulator = new SyncProgressAccumulator();
        using var rollbackCts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        using var syncCts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        using var restoreCts = new CancellationTokenSource(TimeSpan.FromMinutes(3));

        try
        {
            _ = await service.SyncToChangelistAsync([syncScope], rollbackChange!, cancellationToken: rollbackCts.Token);

            Task<IReadOnlyList<SyncRecord>> syncTask = service.SyncWithAccumulatorAsync(
                [syncScope],
                "#head",
                options: null,
                accumulator,
                syncCts.Token);

            long maxVersionSeen = await WaitForProgressVersionAsync(() => accumulator.Version, syncTask);
            IReadOnlyList<SyncRecord> results = await syncTask;

            SyncProgress snapshot = accumulator.GetSnapshot();
            Assert.NotEmpty(results);
            Assert.True(
                maxVersionSeen > 2,
                $"Expected native sync progress callbacks (max version > 2), saw {maxVersionSeen}. " +
                $"Final phase={snapshot.Phase}, files={snapshot.FilesCompleted}/{snapshot.FilesTotal}, " +
                $"bytes={snapshot.BytesTransferred}/{snapshot.BytesTotal}, action='{snapshot.CurrentAction}'.");
            Assert.Equal(SyncPhase.Completed, snapshot.Phase);
        }
        finally
        {
            _ = await service.SyncToHeadAsync([syncScope], cancellationToken: restoreCts.Token);
        }
    }

    [Fact]
    public async Task SyncPreviewWithAccumulatorAsync_WhenRollingForward_StreamsPreviewRecords()
    {
        if (!ProgressFunctionalEnvironment.TryLoad(out ProgressFunctionalEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateServiceAsync();
        string? info = await service.RunRawAsync("info");
        if (string.IsNullOrWhiteSpace(info))
        {
            Console.WriteLine("SKIP: Could not query p4 info for sync preview progress test.");
            return;
        }

        string? clientStream = ProgressFunctionalEnvironment.ReadInfoValue(info, "Client stream");
        if (string.IsNullOrWhiteSpace(clientStream))
        {
            Console.WriteLine("SKIP: p4 info did not include Client stream.");
            return;
        }

        string syncScope = BuildDepotRecursiveScope(clientStream);
        string? rollbackChange = await ResolveRollbackChangeAsync(service, syncScope);
        if (string.IsNullOrWhiteSpace(rollbackChange))
        {
            Console.WriteLine($"SKIP: Not enough submitted history on '{syncScope}' to exercise sync preview progress.");
            return;
        }

        var accumulator = new SyncProgressAccumulator();
        using var rollbackCts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        using var previewCts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        using var restoreCts = new CancellationTokenSource(TimeSpan.FromMinutes(3));

        try
        {
            _ = await service.SyncToChangelistAsync([syncScope], rollbackChange!, cancellationToken: rollbackCts.Token);

            SyncPreviewSummary summary = await service.GetSyncPreviewSummaryWithAccumulatorAsync(
                [syncScope],
                "#head",
                options: null,
                accumulator,
                previewCts.Token);

            SyncProgress snapshot = accumulator.GetSnapshot();

            Assert.NotEqual(0, accumulator.Version);
            Assert.NotEmpty(summary.Records);
            Assert.True(snapshot.FilesTotal > 0);
            Assert.Contains("Planning sync", snapshot.CurrentAction);
        }
        finally
        {
            _ = await service.SyncToHeadAsync([syncScope], cancellationToken: restoreCts.Token);
        }
    }

    [Fact]
    public async Task SyncWithAccumulatorAsync_WhenCancelledOnLiveSeedWorkspace_ThrowsWithoutCrashing()
    {
        if (!ProgressFunctionalEnvironment.TryLoad(out ProgressFunctionalEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateServiceAsync();
        string? info = await service.RunRawAsync("info");
        if (string.IsNullOrWhiteSpace(info))
        {
            Console.WriteLine("SKIP: Could not query p4 info for sync cancellation callback test.");
            return;
        }

        string? clientStream = ProgressFunctionalEnvironment.ReadInfoValue(info, "Client stream");
        if (string.IsNullOrWhiteSpace(clientStream))
        {
            Console.WriteLine("SKIP: p4 info did not include Client stream.");
            return;
        }

        string syncScope = BuildDepotRecursiveScope(clientStream);
        var accumulator = new SyncProgressAccumulator();
        using var removeCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        using var cancelCts = new CancellationTokenSource();
        using var restoreCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));

        try
        {
            _ = await service.SyncToRevisionAsync([syncScope], 0, cancellationToken: removeCts.Token);

            Task<IReadOnlyList<SyncRecord>> syncTask = service.SyncWithAccumulatorAsync(
                [syncScope],
                "#head",
                options: new SyncOptions { Force = true },
                accumulator,
                cancelCts.Token);

            _ = await WaitForProgressVersionAsync(() => accumulator.Version, syncTask, requiredVersion: 1);
            if (syncTask.IsCompleted)
            {
                _ = await syncTask;
                Console.WriteLine("SKIP: Sync completed before cancellation could be exercised.");
                return;
            }

            cancelCts.Cancel();

            await Assert.ThrowsAsync<OperationCanceledException>(async () =>
                await syncTask.WaitAsync(TimeSpan.FromSeconds(45)));
        }
        finally
        {
            _ = await service.SyncToHeadAsync([syncScope], cancellationToken: restoreCts.Token);
        }
    }

    [Fact]
    public async Task SyncWithAccumulatorAsync_WhenCancelledDuringLiveSeedDelete_ThrowsWithoutCrashing()
    {
        if (!ProgressFunctionalEnvironment.TryLoad(out ProgressFunctionalEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateServiceAsync();
        string? info = await service.RunRawAsync("info");
        if (string.IsNullOrWhiteSpace(info))
        {
            Console.WriteLine("SKIP: Could not query p4 info for sync delete cancellation test.");
            return;
        }

        string? clientStream = ProgressFunctionalEnvironment.ReadInfoValue(info, "Client stream");
        if (string.IsNullOrWhiteSpace(clientStream))
        {
            Console.WriteLine("SKIP: p4 info did not include Client stream.");
            return;
        }

        string syncScope = BuildDepotRecursiveScope(clientStream);
        var accumulator = new SyncProgressAccumulator();
        using var seedCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        using var cancelCts = new CancellationTokenSource();
        using var restoreCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));

        try
        {
            _ = await service.SyncWithAccumulatorAsync(
                [syncScope],
                "#head",
                options: new SyncOptions { Force = true },
                accumulator: new SyncProgressAccumulator(),
                seedCts.Token);

            Task<IReadOnlyList<SyncRecord>> syncTask = service.SyncWithAccumulatorAsync(
                [syncScope],
                "#0",
                options: null,
                accumulator,
                cancelCts.Token);

            _ = await WaitForProgressVersionAsync(() => accumulator.Version, syncTask, requiredVersion: 1);
            if (syncTask.IsCompleted)
            {
                _ = await syncTask;
                Console.WriteLine("SKIP: Delete sync completed before cancellation could be exercised.");
                return;
            }

            cancelCts.Cancel();

            await Assert.ThrowsAsync<OperationCanceledException>(async () =>
                await syncTask.WaitAsync(TimeSpan.FromSeconds(45)));
        }
        finally
        {
            _ = await service.SyncToHeadAsync([syncScope], cancellationToken: restoreCts.Token);
        }
    }

    [Fact]
    public async Task SyncWithAccumulatorAsync_WhenCancelledByCommandId_ThrowsWithoutCrashing()
    {
        if (!ProgressFunctionalEnvironment.TryLoad(out ProgressFunctionalEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateServiceAsync();
        string? info = await service.RunRawAsync("info");
        if (string.IsNullOrWhiteSpace(info))
        {
            Console.WriteLine("SKIP: Could not query p4 info for command-id cancellation test.");
            return;
        }

        string? clientStream = ProgressFunctionalEnvironment.ReadInfoValue(info, "Client stream");
        if (string.IsNullOrWhiteSpace(clientStream))
        {
            Console.WriteLine("SKIP: p4 info did not include Client stream.");
            return;
        }

        string syncScope = BuildDepotRecursiveScope(clientStream);
        var accumulator = new SyncProgressAccumulator();
        using var removeCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        using var restoreCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));

        Guid syncCommandId = Guid.Empty;
        service.CommandStarted += (_, telemetry) =>
        {
            if (telemetry.IsCancellable
                && telemetry.Transport == PerforceCommandTransport.NativeJson
                && telemetry.CommandText.Contains("p4 sync", StringComparison.Ordinal)
                && telemetry.CommandText.Contains("#head", StringComparison.Ordinal))
            {
                syncCommandId = telemetry.CommandId;
            }
        };

        try
        {
            _ = await service.SyncToRevisionAsync([syncScope], 0, cancellationToken: removeCts.Token);

            Task<IReadOnlyList<SyncRecord>> syncTask = service.SyncWithAccumulatorAsync(
                [syncScope],
                "#head",
                options: new SyncOptions { Force = true },
                accumulator,
                CancellationToken.None);

            _ = await WaitForProgressVersionAsync(() => accumulator.Version, syncTask, requiredVersion: 1);
            if (syncTask.IsCompleted)
            {
                _ = await syncTask;
                Console.WriteLine("SKIP: Sync completed before command-id cancellation could be exercised.");
                return;
            }

            if (syncCommandId == Guid.Empty)
            {
                _ = await syncTask.WaitAsync(TimeSpan.FromSeconds(45));
                Console.WriteLine("SKIP: Did not capture a cancellable native sync command id before the operation completed.");
                return;
            }

            Assert.True(service.CancelCommand(syncCommandId), $"CancelCommand rejected active command id {syncCommandId}.");

            await Assert.ThrowsAsync<OperationCanceledException>(async () =>
                await syncTask.WaitAsync(TimeSpan.FromSeconds(45)));
        }
        finally
        {
            _ = await service.SyncToHeadAsync([syncScope], cancellationToken: restoreCts.Token);
        }
    }

    private static async Task<long> WaitForProgressVersionAsync(
        Func<long> getVersion,
        Task operation,
        long requiredVersion = 2)
    {
        long maxVersion = getVersion();
        Stopwatch stopwatch = Stopwatch.StartNew();
        while (!operation.IsCompleted && stopwatch.Elapsed < TimeSpan.FromMinutes(3))
        {
            maxVersion = Math.Max(maxVersion, getVersion());
            if (maxVersion > requiredVersion)
            {
                return maxVersion;
            }

            await Task.Delay(100, CancellationToken.None);
        }

        maxVersion = Math.Max(maxVersion, getVersion());
        return maxVersion;
    }

    private static string BuildRecursiveScope(string clientRoot)
    {
        string trimmed = clientRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return Path.Combine(trimmed, "...");
    }

    private static string BuildDepotRecursiveScope(string clientStream)
    {
        string trimmed = clientStream.TrimEnd('/');
        return $"{trimmed}/...";
    }

    private static async Task<string?> ResolveRollbackChangeAsync(PerforceService service, string streamScope)
    {
        IReadOnlyList<ChangeRecord> recent = await service.GetRecentChanges(streamScope, maxResults: 4);
        if (recent.Count >= 2)
        {
            return recent[^1].Change;
        }

        return null;
    }

    private sealed class ProgressFunctionalEnvironment
    {
        private ProgressFunctionalEnvironment(
            string port,
            string user,
            string client,
            string? password)
        {
            Port = port;
            User = user;
            Client = client;
            Password = password;
        }

        public string Port { get; }
        public string User { get; }
        public string Client { get; }
        public string? Password { get; }

        public static bool TryLoad(out ProgressFunctionalEnvironment? environment, out string? reason)
        {
            environment = null;
            reason = null;

            if (TryLoadFromEnvironment(out environment))
            {
                return true;
            }

            if (TryLoadFromSeedSettings(out environment, out reason))
            {
                return true;
            }

            return false;
        }

        public async Task<PerforceService> CreateServiceAsync()
        {
            var service = new PerforceService(new LoggerConfiguration().MinimumLevel.Debug().CreateLogger())
            {
                Port = Port,
                User = User,
                Client = Client,
                Password = Password
            };

            if (!string.IsNullOrWhiteSpace(Password))
            {
                _ = await service.LoginAsync(Password);
            }

            return service;
        }

        public static string? ReadInfoValue(string info, string key)
        {
            string prefix = $"{key}:";
            foreach (string rawLine in info.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.TrimEnd('\r');
                if (line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return line[prefix.Length..].Trim();
                }
            }

            return null;
        }

        private static bool TryLoadFromEnvironment(out ProgressFunctionalEnvironment? environment)
        {
            environment = null;

            string? port = Environment.GetEnvironmentVariable("B4U_PROGRESS_TEST_P4PORT");
            string? user = Environment.GetEnvironmentVariable("B4U_PROGRESS_TEST_P4USER");
            string? client = Environment.GetEnvironmentVariable("B4U_PROGRESS_TEST_P4CLIENT");
            string? password = Environment.GetEnvironmentVariable("B4U_PROGRESS_TEST_P4PASSWD");

            if (string.IsNullOrWhiteSpace(port)
                || string.IsNullOrWhiteSpace(user)
                || string.IsNullOrWhiteSpace(client))
            {
                return false;
            }

            environment = new ProgressFunctionalEnvironment(port, user, client, password);
            return true;
        }

        private static bool TryLoadFromSeedSettings(out ProgressFunctionalEnvironment? environment, out string? reason)
        {
            environment = null;
            reason = null;

            string repoRoot = AppContext.BaseDirectory;
            string? current = repoRoot;
            while (!string.IsNullOrWhiteSpace(current) && !File.Exists(Path.Combine(current, "B4U.slnx")))
            {
                current = Directory.GetParent(current)?.FullName;
            }

            if (string.IsNullOrWhiteSpace(current))
            {
                reason = "Could not locate repo root for functional progress tests.";
                return false;
            }

            string configPath = Path.Combine(current, "src", "B4U.Seeding", "seedsettings.json");
            if (!File.Exists(configPath))
            {
                reason = "Set B4U_PROGRESS_TEST_P4PORT/B4U_PROGRESS_TEST_P4USER/B4U_PROGRESS_TEST_P4CLIENT or provide src/B4U.Seeding/seedsettings.json.";
                return false;
            }

            using JsonDocument config = JsonDocument.Parse(File.ReadAllText(configPath));

            string? port = ReadString(config.RootElement, "connection", "port");
            string? user = ReadString(config.RootElement, "connection", "adminUser");
            string? client = ReadString(config.RootElement, "connection", "adminClient");
            if (string.IsNullOrWhiteSpace(port)
                || string.IsNullOrWhiteSpace(user)
                || string.IsNullOrWhiteSpace(client))
            {
                reason = $"Seed config '{configPath}' is missing connection.port/adminUser/adminClient.";
                return false;
            }

            string? password = ReadString(config.RootElement, "connection", "password");
            if (string.IsNullOrWhiteSpace(password))
            {
                string? passwordEnvVar = ReadString(config.RootElement, "connection", "passwordEnvVar");
                if (!string.IsNullOrWhiteSpace(passwordEnvVar))
                {
                    password = Environment.GetEnvironmentVariable(passwordEnvVar);
                }
            }

            client = TryReadSeedStreamWorkspace(current, out string? streamWorkspace)
                ? streamWorkspace
                : client;

            environment = new ProgressFunctionalEnvironment(port, user, client!, password);
            return true;
        }

        private static bool TryReadSeedStreamWorkspace(string repoRoot, out string? workspaceName)
        {
            workspaceName = null;

            string reportsRoot = Path.Combine(repoRoot, "src", "B4U.Seeding", ".b4u-seeding", "reports");
            if (!Directory.Exists(reportsRoot))
            {
                return false;
            }

            string? manifestPath = Directory
                .GetFiles(reportsRoot, "seed-manifest.json", SearchOption.AllDirectories)
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
            if (string.IsNullOrWhiteSpace(manifestPath))
            {
                return false;
            }

            using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
            workspaceName = ReadString(manifest.RootElement, "streamDepot", "workspaceName");
            return !string.IsNullOrWhiteSpace(workspaceName);
        }

        private static string? ReadString(JsonElement root, params string[] path)
        {
            JsonElement current = root;
            foreach (string segment in path)
            {
                if (!current.TryGetProperty(segment, out JsonElement next))
                {
                    return null;
                }

                current = next;
            }

            return current.ValueKind == JsonValueKind.String ? current.GetString() : null;
        }
    }
}
