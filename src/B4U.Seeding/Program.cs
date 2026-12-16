using B4U.Seeding.Cli;
using B4U.Seeding.Configuration;
using B4U.Seeding.Models;
using B4U.Seeding.Services;
using B4U.Perforce.Native;
using Serilog;

namespace B4U.Seeding;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        ILogger logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .CreateLogger();

        try
        {
            PerforceNativeLibraryResolver.Register();
            SeedCommandLineOptions options = SeedCommandLine.Parse(args);
            SeedSettings settings = SeedSettingsLoader.Load(options.ConfigPath, options);

            SeedReport report = options.Verb switch
            {
                SeedVerb.Seed => await new SeedRunner(settings, logger).RunAsync(options.DryRun).ConfigureAwait(false),
                SeedVerb.Verify => await new VerifyRunner(settings, logger).RunAsync(options.DryRun).ConfigureAwait(false),
                SeedVerb.Cleanup => await new CleanupRunner(settings, logger).RunAsync(options.DryRun).ConfigureAwait(false),
                SeedVerb.ResolveFixture => await new ResolveFixtureRunner(settings, logger).RunAsync(options.DryRun).ConfigureAwait(false),
                SeedVerb.RevisionGraphFixture => await new RevisionGraphFixtureRunner(settings, logger).RunAsync(options.DryRun).ConfigureAwait(false),
                SeedVerb.ProjectFixture => await new ProjectFixtureRunner(settings, logger).RunAsync(options.DryRun).ConfigureAwait(false),
                _ => throw new InvalidOperationException($"Unsupported verb: {options.Verb}")
            };

            Console.WriteLine(report.ToHumanText());
            return report.Success ? 0 : 1;
        }
        catch (Exception ex)
        {
            logger.Error(ex, "Seeder execution failed");
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
