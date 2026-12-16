using System.Text.Json;
using B4U.Perforce;
using Serilog;

namespace B4U.Tests;

internal sealed class FunctionalTestEnvironment
{
    private FunctionalTestEnvironment(
        string repoRoot,
        string port,
        string adminUser,
        string adminClient,
        string? password,
        string namespaceId)
    {
        RepoRoot = repoRoot;
        Port = port;
        AdminUser = adminUser;
        AdminClient = adminClient;
        Password = password;
        NamespaceId = namespaceId;
    }

    public string RepoRoot { get; }
    public string Port { get; }
    public string AdminUser { get; }
    public string AdminClient { get; }
    public string? Password { get; }
    public string NamespaceId { get; }

    public static bool TryLoad(string environmentPrefix, out FunctionalTestEnvironment? environment, out string? reason)
    {
        environment = null;
        reason = null;

        if (TryLoadFromEnvironment(environmentPrefix, out environment))
        {
            return true;
        }

        if (TryLoadFromSeedSettings(environmentPrefix, out environment, out reason))
        {
            return true;
        }

        return false;
    }

    public async Task<PerforceService> CreateAdminServiceAsync()
    {
        PerforceService service = CreateService(AdminUser, AdminClient, Password);
        if (!string.IsNullOrWhiteSpace(Password))
        {
            _ = await service.LoginAsync(Password).ConfigureAwait(false);
        }
        else
        {
            string? ticket = await service.GetLoginTicketAsync().ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(ticket))
            {
                service.Password = ticket;
            }
        }

        return service;
    }

    public PerforceService CreateService(string user, string client, string? password = null) =>
        new(new LoggerConfiguration().MinimumLevel.Debug().CreateLogger())
        {
            Port = Port,
            User = user,
            Client = client,
            Password = password
        };

    public string CreateUniqueUserName(string purpose)
    {
        string prefix = NormalizeUserName($"{NamespaceId}-{purpose}");
        string suffix = Guid.NewGuid().ToString("N")[..8];
        return $"{prefix}-{suffix}";
    }

    public static async Task<string?> ReadClientRootAsync(PerforceService service)
    {
        string? info = await service.RunRawAsync("info").ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(info))
        {
            return null;
        }

        return ReadInfoValue(info, "Client root");
    }

    public static async Task<(string LocalPath, string DepotPath)?> TryFindTrackedWorkspaceFileAsync(
        PerforceService service,
        CancellationToken cancellationToken = default)
    {
        string? clientRoot = await ReadClientRootAsync(service).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(clientRoot) || !Directory.Exists(clientRoot))
        {
            return null;
        }

        foreach (string candidate in EnumerateCandidateFiles(clientRoot))
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<B4U.Perforce.Records.FStatRecord> records = await service.FstatAsync(
                candidate,
                cancellationToken).ConfigureAwait(false);
            B4U.Perforce.Records.FStatRecord? record = records.FirstOrDefault(item =>
                !string.IsNullOrWhiteSpace(item.DepotFile)
                && item.HaveRev > 0
                && string.IsNullOrWhiteSpace(item.Action)
                && (string.IsNullOrWhiteSpace(item.HeadType)
                    || item.HeadType.StartsWith("text", StringComparison.OrdinalIgnoreCase)
                    || item.HeadType.Contains("unicode", StringComparison.OrdinalIgnoreCase)
                    || item.HeadType.Contains("utf", StringComparison.OrdinalIgnoreCase)));
            if (record is not null)
            {
                return (candidate, record.DepotFile);
            }
        }

        return null;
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

    private static bool TryLoadFromEnvironment(string environmentPrefix, out FunctionalTestEnvironment? environment)
    {
        environment = null;

        string? port = Environment.GetEnvironmentVariable($"{environmentPrefix}_P4PORT");
        string? user = Environment.GetEnvironmentVariable($"{environmentPrefix}_P4USER");
        string? client = Environment.GetEnvironmentVariable($"{environmentPrefix}_P4CLIENT");
        string? password = Environment.GetEnvironmentVariable($"{environmentPrefix}_P4PASSWD");
        string? namespaceId = Environment.GetEnvironmentVariable($"{environmentPrefix}_NAMESPACE");

        if (string.IsNullOrWhiteSpace(port)
            || string.IsNullOrWhiteSpace(user)
            || string.IsNullOrWhiteSpace(client))
        {
            return false;
        }

        string repoRoot = FindRepoRoot() ?? AppContext.BaseDirectory;
        environment = new FunctionalTestEnvironment(
            repoRoot,
            port,
            user,
            client,
            string.IsNullOrWhiteSpace(password) ? null : password,
            string.IsNullOrWhiteSpace(namespaceId) ? "b4u-functional" : namespaceId);
        return true;
    }

    private static bool TryLoadFromSeedSettings(
        string environmentPrefix,
        out FunctionalTestEnvironment? environment,
        out string? reason)
    {
        environment = null;
        reason = null;

        string? repoRoot = FindRepoRoot();
        if (string.IsNullOrWhiteSpace(repoRoot))
        {
            reason = "Could not locate repo root for functional tests.";
            return false;
        }

        string configPath = Environment.GetEnvironmentVariable($"{environmentPrefix}_SEED_CONFIG")
            ?? Path.Combine(repoRoot, "src", "B4U.Seeding", "seedsettings.json");
        if (!File.Exists(configPath))
        {
            reason = $"Set {environmentPrefix}_P4PORT/{environmentPrefix}_P4USER/{environmentPrefix}_P4CLIENT or provide '{configPath}'.";
            return false;
        }

        using JsonDocument config = JsonDocument.Parse(File.ReadAllText(configPath));
        string? port = ReadString(config.RootElement, "connection", "port");
        string? adminUser = ReadString(config.RootElement, "connection", "adminUser");
        string? adminClient = ReadString(config.RootElement, "connection", "adminClient");
        string? namespaceId = ReadString(config.RootElement, "namespace", "id");
        if (string.IsNullOrWhiteSpace(port)
            || string.IsNullOrWhiteSpace(adminUser)
            || string.IsNullOrWhiteSpace(adminClient)
            || string.IsNullOrWhiteSpace(namespaceId))
        {
            reason = $"Seed config '{configPath}' is missing connection.port/adminUser/adminClient or namespace.id.";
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

        environment = new FunctionalTestEnvironment(
            repoRoot,
            port,
            adminUser,
            adminClient,
            string.IsNullOrWhiteSpace(password) ? null : password,
            namespaceId);
        return true;
    }

    private static string? FindRepoRoot()
    {
        string? current = AppContext.BaseDirectory;
        while (!string.IsNullOrWhiteSpace(current) && !File.Exists(Path.Combine(current, "B4U.slnx")))
        {
            current = Directory.GetParent(current)?.FullName;
        }

        return current;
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

    private static string NormalizeUserName(string value)
    {
        Span<char> buffer = stackalloc char[value.Length];
        int written = 0;
        foreach (char c in value.ToLowerInvariant())
        {
            if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
            {
                buffer[written++] = c;
            }
            else if (written == 0 || buffer[written - 1] != '-')
            {
                buffer[written++] = '-';
            }
        }

        string normalized = new(buffer[..written]);
        return normalized.Trim('-');
    }

    private static IEnumerable<string> EnumerateCandidateFiles(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        int scannedDirectories = 0;

        while (pending.Count > 0 && scannedDirectories < 5000)
        {
            string directory = pending.Pop();
            scannedDirectories++;

            string directoryName = Path.GetFileName(directory);
            if (directoryName.StartsWith(".", StringComparison.Ordinal)
                || directoryName.StartsWith("b4u-", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(directory);
            }
            catch
            {
                continue;
            }

            foreach (string file in files)
            {
                string fileName = Path.GetFileName(file);
                if (fileName.StartsWith(".", StringComparison.Ordinal)
                    || fileName.EndsWith(".p4ignore", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                yield return file;
            }

            IEnumerable<string> directories;
            try
            {
                directories = Directory.EnumerateDirectories(directory);
            }
            catch
            {
                continue;
            }

            foreach (string child in directories)
            {
                pending.Push(child);
            }
        }
    }
}
