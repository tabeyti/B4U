using System.Diagnostics;
using System.Text.Json;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using Serilog;
using Xunit.Sdk;
namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class PerforceSyncFunctionalTests
{
    [Fact]
    public async Task SyncToHeadAsync_WhenWorkspaceIsCurrent_CompletesWithoutAffectedFiles()
    {
        if (!SyncFunctionalEnvironment.TryRequire(out SyncFunctionalEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        (bool workspaceAvailable, string? workspaceReason) = await environment!.TryEnsureWorkspaceExistsAsync(environment.MainWorkspace);
        if (!workspaceAvailable)
        {
            Console.WriteLine($"SKIP: {workspaceReason}");
            return;
        }

        PerforceService service = await environment.CreateServiceAsync(environment.MainWorkspace);

        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        _ = await service.SyncToHeadAsync([environment.FocusFile], cancellationToken: timeoutCts.Token);

        Stopwatch stopwatch = Stopwatch.StartNew();
        IReadOnlyList<SyncRecord> results = await service.SyncToHeadAsync([environment.FocusFile], cancellationToken: timeoutCts.Token);
        stopwatch.Stop();

        Assert.Empty(results);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(20), $"No-op sync took too long: {stopwatch.Elapsed}.");
    }

    [Fact]
    public async Task SyncWithAccumulatorAsync_WhenRollingForwardAcrossDeleteBoundary_ReportsDeleteThenTransfer()
    {
        if (!SyncFunctionalEnvironment.TryRequire(out SyncFunctionalEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        if (string.IsNullOrWhiteSpace(environment!.DeletedFile))
        {
            Console.WriteLine("SKIP: Seed manifest did not expose a deleted-file path for sync regression validation.");
            return;
        }

        string deletedFile = environment.DeletedFile;
        (bool workspaceAvailable, string? workspaceReason) = await environment.TryEnsureWorkspaceExistsAsync(environment.ReleaseWorkspace);
        if (!workspaceAvailable)
        {
            Console.WriteLine($"SKIP: {workspaceReason}");
            return;
        }

        PerforceService service = await environment.CreateServiceAsync(environment.ReleaseWorkspace);
        string releaseRoot = SyncFunctionalEnvironment.GetStreamRoot(deletedFile);
        (bool canRollback, string? rollbackChange, string? rollbackReason) = await TryFindRollbackChangeBeforeDeleteAsync(service, deletedFile);
        if (!canRollback)
        {
            Console.WriteLine($"SKIP: {rollbackReason}");
            return;
        }

        using var rollbackCts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        using var restoreCts = new CancellationTokenSource(TimeSpan.FromMinutes(2));

        try
        {
            _ = await service.SyncToChangelistAsync([releaseRoot], rollbackChange!, cancellationToken: rollbackCts.Token);

            using var syncCts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            (IReadOnlyList<SyncRecord> results, IReadOnlyList<SyncPhase> phases) = await RunSyncAndCapturePhasesAsync(
                service,
                [releaseRoot],
                "#head",
                syncCts.Token);

            Assert.NotEmpty(results);
            Assert.Contains(SyncPhase.Deleting, phases);
            Assert.Contains(SyncPhase.Transferring, phases);
            Assert.Equal(SyncPhase.Completed, phases[^1]);
        }
        finally
        {
            _ = await service.SyncToHeadAsync([releaseRoot], cancellationToken: restoreCts.Token);
        }
    }

    [Fact]
    public async Task SyncWithAccumulatorAsync_WhenCancelled_DoesNotHang()
    {
        if (!SyncFunctionalEnvironment.TryRequire(out SyncFunctionalEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        (bool workspaceAvailable, string? workspaceReason) = await environment!.TryEnsureWorkspaceExistsAsync(environment.MainWorkspace);
        if (!workspaceAvailable)
        {
            Console.WriteLine($"SKIP: {workspaceReason}");
            return;
        }

        PerforceService service = await environment.CreateServiceAsync(environment.MainWorkspace);
        string streamRoot = SyncFunctionalEnvironment.GetStreamRoot(environment.FocusFile);
        (bool canRollback, string? rollbackChange, string? rollbackReason) = await TryFindRollbackChangeAsync(service, streamRoot);
        if (!canRollback)
        {
            Console.WriteLine($"SKIP: {rollbackReason}");
            return;
        }

        using var rollbackCts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        using var restoreCts = new CancellationTokenSource(TimeSpan.FromMinutes(2));

        try
        {
            _ = await service.SyncToChangelistAsync([streamRoot], rollbackChange!, cancellationToken: rollbackCts.Token);

            var accumulator = new SyncProgressAccumulator();
            using var cancelCts = new CancellationTokenSource();
            Task<IReadOnlyList<SyncRecord>> syncTask = service.SyncWithAccumulatorAsync(
                [streamRoot],
                "#head",
                options: null,
                accumulator,
                cancelCts.Token);

            await WaitForSyncActivityAsync(accumulator, syncTask);
            cancelCts.Cancel();

            await Assert.ThrowsAsync<OperationCanceledException>(async () =>
                await syncTask.WaitAsync(TimeSpan.FromSeconds(45)));
        }
        finally
        {
            _ = await service.SyncToHeadAsync([streamRoot], cancellationToken: restoreCts.Token);
        }
    }

    private static async Task<(bool Success, string? Change, string? Reason)> TryFindRollbackChangeBeforeDeleteAsync(PerforceService service, string deletedFile)
    {
        IReadOnlyList<ChangeRecord> fileChanges = await service.GetRecentChanges(deletedFile, maxResults: 8);
        if (fileChanges.Count < 2)
        {
            return (false, null, $"Not enough submitted history for deleted file '{deletedFile}' to validate delete/transfer sync progression.");
        }

        return (true, fileChanges[1].Change, null);
    }

    private static async Task<(bool Success, string? Change, string? Reason)> TryFindRollbackChangeAsync(PerforceService service, string streamRoot)
    {
        IReadOnlyList<ChangeRecord> recentChanges = await service.GetRecentChanges(streamRoot, maxResults: 24);
        if (recentChanges.Count < 2)
        {
            return (false, null, $"Not enough submitted history for '{streamRoot}' to prepare a cancellable sync.");
        }

        return (true, recentChanges[^1].Change, null);
    }

    private static async Task<(IReadOnlyList<SyncRecord> Results, IReadOnlyList<SyncPhase> Phases)> RunSyncAndCapturePhasesAsync(
        PerforceService service,
        IReadOnlyList<string> paths,
        string revision,
        CancellationToken cancellationToken)
    {
        var accumulator = new SyncProgressAccumulator();
        var phases = new List<SyncPhase>();
        Task<IReadOnlyList<SyncRecord>> syncTask = service.SyncWithAccumulatorAsync(paths, revision, null, accumulator, cancellationToken);

        long lastVersion = -1;
        while (!syncTask.IsCompleted)
        {
            CapturePhase(accumulator, phases, ref lastVersion);
            await Task.Delay(100, CancellationToken.None);
        }

        IReadOnlyList<SyncRecord> results = await syncTask;
        CapturePhase(accumulator, phases, ref lastVersion);
        return (results, phases);
    }

    private static async Task WaitForSyncActivityAsync(SyncProgressAccumulator accumulator, Task syncTask)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        while (!syncTask.IsCompleted && stopwatch.Elapsed < TimeSpan.FromSeconds(20))
        {
            if (accumulator.Version > 1)
            {
                return;
            }

            await Task.Delay(100, CancellationToken.None);
        }

        if (syncTask.IsCompleted)
        {
            throw new XunitException("Sync completed before cancellation could be exercised.");
        }

        throw new XunitException("Timed out waiting for sync progress before cancellation.");
    }

    private static void CapturePhase(SyncProgressAccumulator accumulator, List<SyncPhase> phases, ref long lastVersion)
    {
        long currentVersion = accumulator.Version;
        if (currentVersion == lastVersion)
        {
            return;
        }

        lastVersion = currentVersion;
        SyncPhase phase = accumulator.GetSnapshot().Phase;
        if (phases.Count == 0 || phases[^1] != phase)
        {
            phases.Add(phase);
        }
    }

    private sealed class SyncFunctionalEnvironment
    {
        private readonly ILogger _logger;

        private SyncFunctionalEnvironment(
            ILogger logger,
            string port,
            string adminUser,
            string adminClient,
            string? password,
            string namespaceId,
            string focusFile,
            string? deletedFile)
        {
            _logger = logger;
            Port = port;
            AdminUser = adminUser;
            AdminClient = adminClient;
            Password = password;
            NamespaceId = namespaceId;
            FocusFile = focusFile;
            DeletedFile = deletedFile;
        }

        public string Port { get; }
        public string AdminUser { get; }
        public string AdminClient { get; }
        public string? Password { get; }
        public string NamespaceId { get; }
        public string FocusFile { get; }
        public string? DeletedFile { get; }
        public string MainWorkspace => $"{NamespaceId}-main";
        public string ReleaseWorkspace => $"{NamespaceId}-release";

        public static bool TryRequire(out SyncFunctionalEnvironment? environment, out string? reason)
        {
            if (!TryLoad(out SyncFunctionalEnvironment? loadedEnvironment, out string? loadReason))
            {
                environment = null;
                reason = loadReason;
                return false;
            }

            environment = loadedEnvironment;
            reason = null;
            return true;
        }

        public async Task<PerforceService> CreateServiceAsync(string client)
        {
            var service = new PerforceService(_logger)
            {
                Port = Port,
                User = AdminUser,
                Client = client,
                Password = Password
            };

            if (!string.IsNullOrWhiteSpace(Password))
            {
                _ = await service.LoginAsync(Password);
            }

            return service;
        }

        public async Task<(bool Exists, string? Reason)> TryEnsureWorkspaceExistsAsync(string workspaceName)
        {
            PerforceService bootstrap = await CreateServiceAsync(AdminClient);
            IReadOnlyList<B4U.Perforce.Records.WorkspaceRecord> workspaces = await bootstrap.WorkspacesAsync(
                user: AdminUser,
                workspaceNameFilter: workspaceName);

            if (!workspaces.Any(workspace => string.Equals(workspace.Client, workspaceName, StringComparison.OrdinalIgnoreCase)))
            {
                return (false, $"Seed workspace '{workspaceName}' was not found on '{Port}'. Run the seeding workflow before executing sync functional tests.");
            }

            return (true, null);
        }

        public static string GetStreamRoot(string depotPath)
        {
            if (string.IsNullOrWhiteSpace(depotPath) || !depotPath.StartsWith("//", StringComparison.Ordinal))
            {
                throw new ArgumentException("Expected a depot path.", nameof(depotPath));
            }

            string[] segments = depotPath[2..].Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length < 2)
            {
                throw new ArgumentException($"Could not determine stream root from depot path '{depotPath}'.", nameof(depotPath));
            }

            return $"//{segments[0]}/{segments[1]}/...";
        }

        private static bool TryLoad(out SyncFunctionalEnvironment? environment, out string? reason)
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
                reason = "Could not locate the repo root required for sync functional tests.";
                return false;
            }

            repoRoot = current;
            string configPath = Environment.GetEnvironmentVariable("B4U_SYNC_TEST_SEED_CONFIG")
                ?? Path.Combine(repoRoot, "src", "B4U.Seeding", "seedsettings.json");
            if (!File.Exists(configPath))
            {
                reason = $"Seed config was not found at '{configPath}'.";
                return false;
            }

            using JsonDocument config = JsonDocument.Parse(File.ReadAllText(configPath));
            if (!TryReadRequiredString(config.RootElement, out string? port, "connection", "port")
                || !TryReadRequiredString(config.RootElement, out string? adminUser, "connection", "adminUser")
                || !TryReadRequiredString(config.RootElement, out string? adminClient, "connection", "adminClient")
                || !TryReadRequiredString(config.RootElement, out string? namespaceId, "namespace", "id"))
            {
                reason = $"Seed config '{configPath}' is missing required connection or namespace settings.";
                return false;
            }

            string? password = null;
            if (TryReadString(config.RootElement, out string? inlinePassword, "connection", "password"))
            {
                password = inlinePassword;
            }
            else if (TryReadString(config.RootElement, out string? passwordEnvVar, "connection", "passwordEnvVar")
                && !string.IsNullOrWhiteSpace(passwordEnvVar))
            {
                password = Environment.GetEnvironmentVariable(passwordEnvVar);
            }

            string? manifestPath = Environment.GetEnvironmentVariable("B4U_SYNC_TEST_SEED_MANIFEST");
            if (string.IsNullOrWhiteSpace(manifestPath))
            {
                string seedingRoot = Path.Combine(repoRoot, "src", "B4U.Seeding");
                manifestPath = Directory.Exists(seedingRoot)
                    ? Directory.GetFiles(seedingRoot, "seed-manifest.json", SearchOption.AllDirectories)
                        .OrderByDescending(File.GetLastWriteTimeUtc)
                        .FirstOrDefault()
                    : null;
            }

            if (string.IsNullOrWhiteSpace(manifestPath) || !File.Exists(manifestPath))
            {
                reason = "Seed manifest was not found. Run the seeding workflow before executing sync functional tests.";
                return false;
            }

            using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
            string? focusFile =
                ReadString(manifest.RootElement, "historyFocusFile")
                ?? ReadString(manifest.RootElement, "searchFocusFile")
                ?? ReadString(manifest.RootElement, "streamFocusFile");
            if (string.IsNullOrWhiteSpace(focusFile))
            {
                reason = $"Seed manifest '{manifestPath}' does not expose a focus depot file.";
                return false;
            }

            string? deletedFile =
                ReadString(manifest.RootElement, "deletedFile")
                ?? ReadString(manifest.RootElement, "legacyFocusFile");

            environment = new SyncFunctionalEnvironment(
                new LoggerConfiguration().MinimumLevel.Debug().CreateLogger(),
                port!,
                adminUser!,
                adminClient!,
                string.IsNullOrWhiteSpace(password) ? null : password,
                namespaceId!,
                focusFile,
                deletedFile);
            return true;
        }

        private static bool TryReadRequiredString(JsonElement root, out string? value, params string[] path)
        {
            bool found = TryReadString(root, out value, path);
            return found && !string.IsNullOrWhiteSpace(value);
        }

        private static bool TryReadString(JsonElement root, out string? value, params string[] path)
        {
            value = ReadString(root, path);
            return !string.IsNullOrWhiteSpace(value);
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
