using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using Serilog;
using System.Text.Json;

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

            if (dryRun)
            {
                report.Metrics.Add(new SeedMetric { Name = "Functional admin user", Value = manifest.FunctionalAdminUser });
                report.Issues.Add(new SeedIssue { Severity = "info", Message = "Dry run completed without mutating the server." });
                await WriteReportAsync(report).ConfigureAwait(false);
                return report;
            }

            await SeedAsync(manifest).ConfigureAwait(false);
            await WriteResolveFixtureManifestAsync(manifest).ConfigureAwait(false);

            report.Metrics.Add(new SeedMetric { Name = "Functional admin user", Value = manifest.FunctionalAdminUser });
            report.Metrics.Add(new SeedMetric { Name = "Conflict changelist", Value = manifest.ConflictChangeId });
            report.Metrics.Add(new SeedMetric { Name = "Unresolved file count", Value = manifest.Files.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            foreach (ResolveFixtureFile file in manifest.Files)
            {
                report.Metrics.Add(new SeedMetric { Name = "Depot file", Value = file.DepotFile });
            }

            report.Success = true;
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

        foreach (ResolveFixtureFile file in manifest.Files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file.MainLocalPath)!);
            await File.WriteAllTextAsync(file.MainLocalPath, file.BaseContent).ConfigureAwait(false);
        }

        string? baseChange = await main.CreatePendingChangeForAsync(
            manifest.FunctionalAdminUser,
            manifest.MainClient,
            "Seed resolve fixture base revision.").ConfigureAwait(false);
        EnsureChangeCreated(baseChange, "base");
        foreach (ResolveFixtureFile file in manifest.Files)
        {
            await main.RunRawAsync("add", ["-c", baseChange!, file.MainLocalPath]).ConfigureAwait(false);
        }
        await main.SubmitAsync(baseChange!).ConfigureAwait(false);
        manifest.BaseChangeId = baseChange!;

        await conflict.SyncAsync($"//{manifest.DepotName}/...#head", force: true).ConfigureAwait(false);

        string? conflictChange = await conflict.CreatePendingChangeForAsync(
            manifest.FunctionalAdminUser,
            manifest.ConflictClient,
            "Seed unresolved edit/edit conflict for functional resolve validation.").ConfigureAwait(false);
        EnsureChangeCreated(conflictChange, "conflict");

        foreach (ResolveFixtureFile file in manifest.Files)
        {
            await conflict.RunRawAsync("edit", ["-c", conflictChange!, file.ConflictLocalPath]).ConfigureAwait(false);
            Directory.CreateDirectory(Path.GetDirectoryName(file.ConflictLocalPath)!);
            await File.WriteAllTextAsync(file.ConflictLocalPath, file.YoursContent).ConfigureAwait(false);
        }

        string? theirsChange = await main.CreatePendingChangeForAsync(
            manifest.FunctionalAdminUser,
            manifest.MainClient,
            "Seed resolve fixture theirs revision.").ConfigureAwait(false);
        EnsureChangeCreated(theirsChange, "theirs");
        foreach (ResolveFixtureFile file in manifest.Files)
        {
            await main.RunRawAsync("edit", ["-c", theirsChange!, file.MainLocalPath]).ConfigureAwait(false);
            await File.WriteAllTextAsync(file.MainLocalPath, file.TheirsContent).ConfigureAwait(false);
        }
        await main.SubmitAsync(theirsChange!).ConfigureAwait(false);
        manifest.TheirsChangeId = theirsChange!;

        foreach (ResolveFixtureFile file in manifest.Files)
        {
            await conflict.SyncAsync($"{file.DepotFile}#head").ConfigureAwait(false);
        }

        IReadOnlyList<FStatRecord> unresolved = await conflict.GetUnresolvedFilesInChangeAsync(conflictChange!).ConfigureAwait(false);
        foreach (ResolveFixtureFile file in manifest.Files)
        {
            if (!unresolved.Any(record => string.Equals(record.DepotFile, file.DepotFile, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"Resolve fixture did not create an unresolved record for '{file.DepotFile}'.");
            }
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

        string form = BuildWorkspaceSpecForm(spec);
        IReadOnlyList<JsonElement> response = await service.RunWithInputAsync(
            "client",
            ["-i"],
            () => form).ConfigureAwait(false);
        string responseText = string.Join(
            Environment.NewLine,
            response
                .Where(element => element.ValueKind == JsonValueKind.String)
                .Select(element => element.GetString())
                .Where(message => !string.IsNullOrWhiteSpace(message)));
        if (!string.IsNullOrWhiteSpace(responseText)
            && (responseText.Contains("error", StringComparison.OrdinalIgnoreCase)
            || responseText.Contains("can't", StringComparison.OrdinalIgnoreCase)
            || responseText.Contains("failed", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Failed to save workspace '{client}': {responseText}");
        }

        IReadOnlyList<WorkspaceRecord> workspaces = await service.WorkspacesAsync(workspaceNameFilter: client).ConfigureAwait(false);
        if (!workspaces.Any(record => string.Equals(record.Client, client, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Workspace '{client}' was reported saved but could not be found. Save response: {responseText}");
        }
    }

    private static string BuildWorkspaceSpecForm(WorkspaceSpecRecord spec) =>
        $"""
        Client: {spec.Client}

        Owner: {spec.Owner}

        Host: {spec.Host}

        Description:
        {IndentFormBlock(spec.Description)}

        Root: {spec.Root}

        Options: {spec.Options}

        SubmitOptions: {spec.SubmitOptions}

        LineEnd: {spec.LineEnd}

        View:
        {IndentFormBlock(spec.ViewText)}
        """;

    private static string IndentFormBlock(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "\t";
        }

        string normalized = value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        string[] lines = normalized.Split('\n', StringSplitOptions.None);
        return string.Join(Environment.NewLine, lines.Select(line => $"\t{line}"));
    }

    private static void EnsureChangeCreated(string? changeId, string purpose)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            throw new InvalidOperationException($"Failed to create {purpose} fixture changelist.");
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
        List<ResolveFixtureFile> files = BuildFixtureFiles(depotName, mainRoot, conflictRoot);
        ResolveFixtureFile primaryFile = files[0];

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
            DepotFile = primaryFile.DepotFile,
            ConflictLocalPath = primaryFile.ConflictLocalPath,
            Files = files
        };
    }

    private static List<ResolveFixtureFile> BuildFixtureFiles(
        string depotName,
        string mainRoot,
        string conflictRoot)
    {
        (string RelativePath, string BaseContent, string YoursContent, string TheirsContent)[] definitions =
        [
            (
                "Source/Gameplay/InventoryRules.txt",
                "inventory:\n  max-slots: 24\n  stack-limit: 99\n",
                "inventory:\n  max-slots: 32\n  stack-limit: 99\n",
                "inventory:\n  max-slots: 24\n  stack-limit: 120\n"),
            (
                "Source/UI/HudLayout.txt",
                "hud:\n  minimap: left\n  action-bar: bottom\n",
                "hud:\n  minimap: right\n  action-bar: bottom\n",
                "hud:\n  minimap: left\n  action-bar: compact-bottom\n"),
            (
                "Config/Balance/CombatTuning.txt",
                "combat:\n  light-damage: 10\n  heavy-damage: 24\n",
                "combat:\n  light-damage: 12\n  heavy-damage: 24\n",
                "combat:\n  light-damage: 10\n  heavy-damage: 30\n")
        ];

        var files = new List<ResolveFixtureFile>(definitions.Length);
        foreach ((string relativePath, string baseContent, string yoursContent, string theirsContent) in definitions)
        {
            files.Add(new ResolveFixtureFile
            {
                RelativePath = relativePath,
                DepotFile = $"//{depotName}/{relativePath.Replace('\\', '/')}",
                MainLocalPath = Path.Combine(mainRoot, relativePath),
                ConflictLocalPath = Path.Combine(conflictRoot, relativePath),
                BaseContent = baseContent,
                YoursContent = yoursContent,
                TheirsContent = theirsContent
            });
        }

        return files;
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
