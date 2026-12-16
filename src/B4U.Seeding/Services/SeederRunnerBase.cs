using System.Text.Json;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using Serilog;

namespace B4U.Seeding.Services;

internal abstract class SeederRunnerBase
{
    protected SeederRunnerBase(SeedSettings settings, ILogger logger)
    {
        Settings = settings;
        Logger = logger;
        Factory = new SeederPerforceClientFactory(settings, logger);
    }

    protected SeedSettings Settings { get; }
    protected ILogger Logger { get; }
    protected SeederPerforceClientFactory Factory { get; }
    protected string ManifestPath => Path.Combine(Settings.Output.Directory, "seed-manifest.json");

    protected SeedReport CreateReport(string verb)
    {
        Directory.CreateDirectory(Settings.Output.Directory);
        return new SeedReport
        {
            Verb = verb,
            NamespaceId = Settings.Namespace.Id,
            StartedAtUtc = DateTimeOffset.UtcNow,
            ManifestPath = ManifestPath,
            ReportPath = Path.Combine(Settings.Output.Directory, $"{verb.ToLowerInvariant()}-report.json")
        };
    }

    protected async Task WriteReportAsync(SeedReport report)
    {
        report.CompletedAtUtc = DateTimeOffset.UtcNow;
        string json = JsonSerializer.Serialize(report, JsonOptions);
        await File.WriteAllTextAsync(report.ReportPath, json).ConfigureAwait(false);
    }

    protected async Task WriteManifestAsync(SeedManifest manifest)
    {
        string json = JsonSerializer.Serialize(manifest, JsonOptions);
        await File.WriteAllTextAsync(ManifestPath, json).ConfigureAwait(false);
    }

    protected async Task<SeedManifest?> LoadManifestAsync()
    {
        if (!File.Exists(ManifestPath))
        {
            return null;
        }

        string json = await File.ReadAllTextAsync(ManifestPath).ConfigureAwait(false);
        return JsonSerializer.Deserialize<SeedManifest>(json, JsonOptions);
    }

    protected static JsonSerializerOptions JsonOptions { get; } = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };
}
