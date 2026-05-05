using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using Serilog;

namespace B4U.Seeding.Services;

internal sealed class ResolveFixtureRunner : SeederRunnerBase
{
    public ResolveFixtureRunner(SeedSettings settings, ILogger logger)
        : base(settings, logger)
    {
    }

    public async Task<SeedReport> RunAsync(bool dryRun)
    {
        SeedReport report = CreateReport("resolve-fixture");

        try
        {
            ResolveFixtureManifest manifest = BuildManifest();
            report.Metrics.Add(new SeedMetric { Name = "Depot", Value = manifest.DepotName });
            report.Metrics.Add(new SeedMetric { Name = "Conflict client", Value = manifest.ConflictClient });
            report.Metrics.Add(new SeedMetric { Name = "Functional admin user", Value = manifest.FunctionalAdminUser });

            if (dryRun)
            {
                report.Issues.Add(new SeedIssue { Severity = "info", Message = "Dry run completed without mutating the server." });
                await WriteReportAsync(report).ConfigureAwait(false);
                return report;
            }

            await SeedAsync(manifest).ConfigureAwait(false);
            await WriteResolveFixtureManifestAsync(manifest).ConfigureAwait(false);

            report.Metrics.Add(new SeedMetric { Name = "Conflict changelist", Value = manifest.ConflictChangeId });
            report.Metrics.Add(new SeedMetric { Name = "Depot file", Value = manifest.DepotFile });
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Resolve fixture seed run failed");
            report.Issues.Add(new SeedIssue { Severity = "error", Message = ex.Message });
        }

        await WriteReportAsync(report).ConfigureAwait(false);
        return report;
    }

    private async Task SeedAsync(ResolveFixtureManifest manifest)
    {
        PerforceService bootstrap = await Factory.CreateBootstrapAsync().ConfigureAwait(false);

        await CleanupPreviousFixtureAsync(bootstrap, manifest).ConfigureAwait(false);
        await EnsureFunctionalAdminAccountAsync(bootstrap, manifest).ConfigureAwait(false);
        await EnsureDepotAsync(bootstrap, manifest).ConfigureAwait(false);
        await EnsureWorkspaceAsync(
            bootstrap,
            manifest.MainClient,
            manifest.MainRoot,
            manifest.DepotName,
            manifest.FunctionalAdminUser).ConfigureAwait(false);
        await EnsureWorkspaceAsync(
            bootstrap,
            manifest.ConflictClient,
            manifest.ConflictRoot,
            manifest.DepotName,
            manifest.FunctionalAdminUser).ConfigureAwait(false);
        if (!string.Equals(manifest.FunctionalAdminClient, Settings.Connection.AdminClient, StringComparison.OrdinalIgnoreCase))
        {
            await EnsureWorkspaceAsync(
                bootstrap,
                manifest.FunctionalAdminClient,
                Path.Combine(ResolveWorkspaceRootBase(), manifest.FunctionalAdminClient),
                manifest.DepotName,
                manifest.FunctionalAdminUser).ConfigureAwait(false);
        }

        PerforceService main = await CreateFunctionalAccountServiceAsync(manifest, manifest.MainClient).ConfigureAwait(false);
        PerforceService conflict = await CreateFunctionalAccountServiceAsync(manifest, manifest.ConflictClient).ConfigureAwait(false);

        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(manifest.MainRoot, "conflict.txt"))!);
        string mainFile = Path.Combine(manifest.MainRoot, "conflict.txt");
        await File.WriteAllTextAsync(
            mainFile,
            "alpha\nshared base\nomega\n").ConfigureAwait(false);

        string? baseChange = await main.CreatePendingChangeForAsync(
            manifest.FunctionalAdminUser,
            manifest.MainClient,
            "Seed resolve fixture base revision.").ConfigureAwait(false);
        EnsureChangeCreated(baseChange, "base");
        await main.RunRawAsync("add", ["-c", baseChange!, mainFile]).ConfigureAwait(false);
        await main.SubmitAsync(baseChange!).ConfigureAwait(false);
        manifest.BaseChangeId = baseChange!;

        await conflict.SyncAsync($"//{manifest.DepotName}/...#head", force: true).ConfigureAwait(false);

        string? conflictChange = await conflict.CreatePendingChangeForAsync(
            manifest.FunctionalAdminUser,
            manifest.ConflictClient,
            "Seed unresolved edit/edit conflict for functional resolve validation.").ConfigureAwait(false);
        EnsureChangeCreated(conflictChange, "conflict");

        await conflict.RunRawAsync("edit", ["-c", conflictChange!, manifest.ConflictLocalPath]).ConfigureAwait(false);
        await File.WriteAllTextAsync(
            manifest.ConflictLocalPath,
            "alpha\nshared base from yours\nomega\n").ConfigureAwait(false);

        string? theirsChange = await main.CreatePendingChangeForAsync(
            manifest.FunctionalAdminUser,
            manifest.MainClient,
            "Seed resolve fixture theirs revision.").ConfigureAwait(false);
        EnsureChangeCreated(theirsChange, "theirs");
        await main.RunRawAsync("edit", ["-c", theirsChange!, mainFile]).ConfigureAwait(false);
        await File.WriteAllTextAsync(
            mainFile,
            "alpha\nshared base from theirs\nomega\n").ConfigureAwait(false);
        await main.SubmitAsync(theirsChange!).ConfigureAwait(false);
        manifest.TheirsChangeId = theirsChange!;

        await conflict.SyncAsync($"{manifest.DepotFile}#head").ConfigureAwait(false);

        IReadOnlyList<FStatRecord> unresolved = await conflict.GetUnresolvedFilesInChangeAsync(conflictChange!).ConfigureAwait(false);
        if (!unresolved.Any(record => string.Equals(record.DepotFile, manifest.DepotFile, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Resolve fixture did not create an unresolved record for '{manifest.DepotFile}'.");
        }

        manifest.ConflictChangeId = conflictChange!;
    }

    private async Task CleanupPreviousFixtureAsync(
        PerforceService bootstrap,
        ResolveFixtureManifest manifest)
    {
        PerforceService main = await Factory.CreateAuthenticatedAsync(manifest.MainClient).ConfigureAwait(false);
        PerforceService conflict = await Factory.CreateAuthenticatedAsync(manifest.ConflictClient).ConfigureAwait(false);
        await main.RunRawAsync("revert", ["-k", $"//{manifest.MainClient}/..."]).ConfigureAwait(false);
        await conflict.RunRawAsync("revert", ["-k", $"//{manifest.ConflictClient}/..."]).ConfigureAwait(false);
        await bootstrap.RunRawAsync("obliterate", ["-y", $"//{manifest.DepotName}/..."]).ConfigureAwait(false);
        await bootstrap.DeleteWorkspaceAsync(manifest.MainClient).ConfigureAwait(false);
        await bootstrap.DeleteWorkspaceAsync(manifest.ConflictClient).ConfigureAwait(false);
        if (!string.Equals(manifest.FunctionalAdminClient, Settings.Connection.AdminClient, StringComparison.OrdinalIgnoreCase))
        {
            await bootstrap.DeleteWorkspaceAsync(manifest.FunctionalAdminClient).ConfigureAwait(false);
        }
        await bootstrap.DeleteDepotAsync(manifest.DepotName, force: true).ConfigureAwait(false);

        DeleteDirectoryIfUnderWorkspaceRoot(manifest.MainRoot);
        DeleteDirectoryIfUnderWorkspaceRoot(manifest.ConflictRoot);
        if (!string.Equals(manifest.FunctionalAdminClient, Settings.Connection.AdminClient, StringComparison.OrdinalIgnoreCase))
        {
            DeleteDirectoryIfUnderWorkspaceRoot(Path.Combine(ResolveWorkspaceRootBase(), manifest.FunctionalAdminClient));
        }
    }

    private async Task<PerforceService> CreateFunctionalAccountServiceAsync(ResolveFixtureManifest manifest, string client)
    {
        var service = new PerforceService(Logger)
        {
            Port = Settings.Connection.Port,
            User = manifest.FunctionalAdminUser,
            Client = client,
            Password = manifest.FunctionalAdminPassword
        };

        if (!string.IsNullOrWhiteSpace(manifest.FunctionalAdminPassword))
        {
            _ = await service.LoginAsync(manifest.FunctionalAdminPassword).ConfigureAwait(false);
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

    private async Task EnsureDepotAsync(PerforceService service, ResolveFixtureManifest manifest)
    {
        var depot = new DepotSpecRecord
        {
            Depot = manifest.DepotName,
            Owner = Settings.Connection.AdminUser,
            Description = "Small deterministic depot for B4U resolve functional validation.",
            Type = "local",
            Map = $"{manifest.DepotName}/..."
        };

        SpecSaveResult result = await service.SaveDepotSpecAsync(depot).ConfigureAwait(false);
        if (!result.Success)
        {
            throw new InvalidOperationException($"Failed to save depot '{manifest.DepotName}': {result.Message}");
        }
    }

    private async Task EnsureFunctionalAdminAccountAsync(PerforceService service, ResolveFixtureManifest manifest)
    {
        var user = new UserSpecRecord
        {
            User = manifest.FunctionalAdminUser,
            Email = $"{manifest.FunctionalAdminUser}@b4u.local",
            FullName = "B4U Functional Test Admin",
            Type = "standard"
        };

        SpecSaveResult result = await service.SaveUserSpecAsync(user).ConfigureAwait(false);
        if (!result.Success)
        {
            Logger.Warning(
                "Functional admin user {User} could not be saved ({Message}). Falling back to seed admin user {AdminUser}.",
                manifest.FunctionalAdminUser,
                result.Message,
                Settings.Connection.AdminUser);
            manifest.FunctionalAdminUser = Settings.Connection.AdminUser;
            manifest.FunctionalAdminClient = Settings.Connection.AdminClient;
            manifest.FunctionalAdminPassword = Settings.Connection.Password;
            return;
        }

        IReadOnlyList<UserRecord> users = await service.UsersAsync().ConfigureAwait(false);
        if (!users.Any(record => string.Equals(record.User, manifest.FunctionalAdminUser, StringComparison.OrdinalIgnoreCase)))
        {
            Logger.Warning(
                "Functional admin user {User} could not be created, likely because the server is at its license limit. Falling back to seed admin user {AdminUser}.",
                manifest.FunctionalAdminUser,
                Settings.Connection.AdminUser);
            manifest.FunctionalAdminUser = Settings.Connection.AdminUser;
            manifest.FunctionalAdminClient = Settings.Connection.AdminClient;
            manifest.FunctionalAdminPassword = Settings.Connection.Password;
            return;
        }

        bool passwordSet = await service.SetUserPasswordAsync(
            manifest.FunctionalAdminUser,
            manifest.FunctionalAdminPassword).ConfigureAwait(false);
        if (!passwordSet)
        {
            throw new InvalidOperationException($"Failed to set password for functional admin user '{manifest.FunctionalAdminUser}'.");
        }
    }

    private async Task EnsureWorkspaceAsync(
        PerforceService service,
        string client,
        string root,
        string depotName,
        string? owner = null)
    {
        Directory.CreateDirectory(root);

        var spec = new WorkspaceSpecRecord
        {
            Client = client,
            Owner = string.IsNullOrWhiteSpace(owner) ? Settings.Connection.AdminUser : owner,
            Host = string.Empty,
            Root = root,
            Description = "Small deterministic workspace for B4U resolve functional validation.",
            Options = "noallwrite noclobber nocompress unlocked nomodtime normdir",
            SubmitOptions = "submitunchanged",
            LineEnd = "local",
            ViewText = $"//{depotName}/... //{client}/..."
        };

        WorkspaceSaveResult result = await service.SaveWorkspaceSpecAsync(spec).ConfigureAwait(false);
        if (!result.Success)
        {
            throw new InvalidOperationException($"Failed to save workspace '{client}': {result.Message}");
        }

        IReadOnlyList<WorkspaceRecord> workspaces = await service.WorkspacesAsync(workspaceNameFilter: client).ConfigureAwait(false);
        if (!workspaces.Any(record => string.Equals(record.Client, client, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Workspace '{client}' was reported saved but could not be found. Save response: {result.Message}");
        }
    }

    private ResolveFixtureManifest BuildManifest()
    {
        string safeNamespace = NormalizeName(Settings.Namespace.Id);
        string depotName = $"{safeNamespace}-resolve";
        string mainClient = $"{safeNamespace}-resolve-main";
        string conflictClient = $"{safeNamespace}-resolve-conflict";
        string functionalAdminUser = string.IsNullOrWhiteSpace(Settings.FunctionalAccount.User)
            ? $"{safeNamespace}-admin"
            : NormalizeName(Settings.FunctionalAccount.User);
        string functionalAdminClient = string.IsNullOrWhiteSpace(Settings.FunctionalAccount.Client)
            ? $"{functionalAdminUser}-client"
            : NormalizeName(Settings.FunctionalAccount.Client);
        string functionalAdminPassword = string.IsNullOrWhiteSpace(Settings.FunctionalAccount.Password)
            ? "B4U-functional-admin-2026!"
            : Settings.FunctionalAccount.Password;
        string rootBase = ResolveWorkspaceRootBase();
        string mainRoot = Path.Combine(rootBase, mainClient);
        string conflictRoot = Path.Combine(rootBase, conflictClient);

        return new ResolveFixtureManifest
        {
            DepotName = depotName,
            MainClient = mainClient,
            ConflictClient = conflictClient,
            FunctionalAdminUser = functionalAdminUser,
            FunctionalAdminClient = functionalAdminClient,
            FunctionalAdminPassword = functionalAdminPassword,
            MainRoot = mainRoot,
            ConflictRoot = conflictRoot,
            DepotFile = $"//{depotName}/conflict.txt",
            ConflictLocalPath = Path.Combine(conflictRoot, "conflict.txt")
        };
    }

    private string ResolveWorkspaceRootBase()
    {
        if (!string.IsNullOrWhiteSpace(Settings.Namespace.WorkspaceRootBase))
        {
            return Path.GetFullPath(Settings.Namespace.WorkspaceRootBase);
        }

        return Path.GetFullPath(Path.Combine(Settings.Output.Directory, "workspaces"));
    }

    private async Task WriteResolveFixtureManifestAsync(ResolveFixtureManifest manifest)
    {
        string path = Path.Combine(Settings.Output.Directory, "resolve-fixture-manifest.json");
        string json = System.Text.Json.JsonSerializer.Serialize(manifest, JsonOptions);
        await File.WriteAllTextAsync(path, json).ConfigureAwait(false);
    }

    private void DeleteDirectoryIfUnderWorkspaceRoot(string path)
    {
        string rootBase = ResolveWorkspaceRootBase();
        string fullPath = Path.GetFullPath(path);
        if (!fullPath.StartsWith(rootBase, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Refusing to delete fixture path outside workspace root base: {fullPath}");
        }

        if (Directory.Exists(fullPath))
        {
            ClearReadOnlyAttributes(fullPath);
            Directory.Delete(fullPath, recursive: true);
        }
    }

    private static void ClearReadOnlyAttributes(string directory)
    {
        foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            FileAttributes attributes = File.GetAttributes(file);
            if ((attributes & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
            }
        }
    }

    private static void EnsureChangeCreated(string? changeId, string purpose)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            throw new InvalidOperationException($"Failed to create {purpose} fixture changelist.");
        }
    }

    private static string NormalizeName(string value)
    {
        Span<char> buffer = stackalloc char[value.Length];
        int written = 0;
        foreach (char c in value.ToLowerInvariant())
        {
            if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
            {
                buffer[written++] = c;
            }
            else if (written > 0 && buffer[written - 1] != '-')
            {
                buffer[written++] = '-';
            }
        }

        return new string(buffer[..written]).Trim('-');
    }
}
