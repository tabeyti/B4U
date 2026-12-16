using System.Text.Json;
using B4U.Perforce;
using B4U.Perforce.Models;
using Serilog;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class PerforceSubmitFunctionalTests
{
    [Fact]
    public async Task SubmitWithAccumulatorAsync_WhenSeedWorkspaceAvailable_SubmitsNumberedChange()
    {
        if (!SubmitFunctionalEnvironment.TryLoad(out SubmitFunctionalEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateServiceAsync();
        string? info = await service.RunRawAsync("info");
        if (string.IsNullOrWhiteSpace(info))
        {
            Console.WriteLine("SKIP: Could not query p4 info for submit functional test.");
            return;
        }

        string? clientRoot = SubmitFunctionalEnvironment.ReadInfoValue(info, "Client root");
        if (string.IsNullOrWhiteSpace(clientRoot) || !Directory.Exists(clientRoot))
        {
            Console.WriteLine("SKIP: p4 info did not expose an existing Client root.");
            return;
        }

        string scratchDirectory = Path.Combine(clientRoot, "b4u-submit-functional");
        Directory.CreateDirectory(scratchDirectory);
        string localPath = Path.Combine(scratchDirectory, $"submit-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(localPath, $"B4U submit functional test {DateTimeOffset.UtcNow:O}");

        string? changeId = null;
        string? cleanupChangeId = null;
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));

        try
        {
            changeId = await service.CreatePendingChangeAsync("B4U submit functional test");
            if (string.IsNullOrWhiteSpace(changeId))
            {
                Assert.Fail("Failed to create a numbered changelist for submit functional test.");
            }

            string? addOutput = await service.RunRawAsync("add", ["-c", changeId!, localPath]);
            Assert.False(string.IsNullOrWhiteSpace(addOutput));

            var accumulator = new SubmitProgressAccumulator();
            SubmitResult result = await service.SubmitWithAccumulatorAsync(changeId!, accumulator, cts.Token);

            Assert.True(result.Success);
            Assert.False(string.IsNullOrWhiteSpace(result.SubmittedChangeId));
            Assert.Equal(SubmitPhase.Completed, accumulator.GetSnapshot().Phase);
            Assert.True(accumulator.Version > 0);
            changeId = null;

            cleanupChangeId = await service.CreatePendingChangeAsync("B4U submit functional cleanup");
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
            if (!string.IsNullOrWhiteSpace(cleanupChangeId))
            {
                try
                {
                    _ = await service.RunRawAsync("revert", ["-c", cleanupChangeId!, localPath]);
                    _ = await service.DeleteChangesDetailedAsync([cleanupChangeId!]);
                }
                catch
                {
                    // Best-effort cleanup only.
                }
            }

            if (!string.IsNullOrWhiteSpace(changeId))
            {
                try
                {
                    _ = await service.RunRawAsync("revert", ["-c", changeId!, localPath]);
                    _ = await service.DeleteChangesDetailedAsync([changeId!]);
                }
                catch
                {
                    // Best-effort cleanup only; successful submit moves the change out of pending.
                }
            }
        }
    }

    private sealed class SubmitFunctionalEnvironment
    {
        private SubmitFunctionalEnvironment(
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

        public static bool TryLoad(out SubmitFunctionalEnvironment? environment, out string? reason)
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

        private static bool TryLoadFromEnvironment(out SubmitFunctionalEnvironment? environment)
        {
            environment = null;

            string? port = Environment.GetEnvironmentVariable("B4U_SUBMIT_TEST_P4PORT");
            string? user = Environment.GetEnvironmentVariable("B4U_SUBMIT_TEST_P4USER");
            string? client = Environment.GetEnvironmentVariable("B4U_SUBMIT_TEST_P4CLIENT");
            string? password = Environment.GetEnvironmentVariable("B4U_SUBMIT_TEST_P4PASSWD");

            if (string.IsNullOrWhiteSpace(port)
                || string.IsNullOrWhiteSpace(user)
                || string.IsNullOrWhiteSpace(client))
            {
                return false;
            }

            environment = new SubmitFunctionalEnvironment(port, user, client, password);
            return true;
        }

        private static bool TryLoadFromSeedSettings(out SubmitFunctionalEnvironment? environment, out string? reason)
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
                reason = "Could not locate repo root for submit functional tests.";
                return false;
            }

            string configPath = Path.Combine(current, "src", "B4U.Seeding", "seedsettings.json");
            if (!File.Exists(configPath))
            {
                reason = "Set B4U_SUBMIT_TEST_P4PORT/B4U_SUBMIT_TEST_P4USER/B4U_SUBMIT_TEST_P4CLIENT or provide src/B4U.Seeding/seedsettings.json.";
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

            environment = new SubmitFunctionalEnvironment(port, user, client, password);
            return true;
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
