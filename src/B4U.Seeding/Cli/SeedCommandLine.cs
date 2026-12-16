using B4U.Seeding.Configuration;

namespace B4U.Seeding.Cli;

internal static class SeedCommandLine
{
    public static SeedCommandLineOptions Parse(string[] args)
    {
        if (args.Length == 0)
        {
            throw new InvalidOperationException(BuildUsage());
        }

        string verbValue = args[0].Replace("-", string.Empty, StringComparison.Ordinal);
        if (!Enum.TryParse<SeedVerb>(verbValue, ignoreCase: true, out SeedVerb verb))
        {
            throw new InvalidOperationException(BuildUsage());
        }

        var options = new SeedCommandLineOptions { Verb = verb };

        for (int i = 1; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "--config":
                    options.ConfigPath = ReadValue(args, ref i, "--config");
                    break;
                case "--port":
                    options.Port = ReadValue(args, ref i, "--port");
                    break;
                case "--admin-user":
                    options.AdminUser = ReadValue(args, ref i, "--admin-user");
                    break;
                case "--admin-client":
                    options.AdminClient = ReadValue(args, ref i, "--admin-client");
                    break;
                case "--git-repo":
                    options.GitRepositoryPath = ReadValue(args, ref i, "--git-repo");
                    break;
                case "--namespace":
                    options.NamespaceId = ReadValue(args, ref i, "--namespace");
                    break;
                case "--lower-tag":
                    options.LowerTag = ReadValue(args, ref i, "--lower-tag");
                    break;
                case "--upper-tag":
                    options.UpperTag = ReadValue(args, ref i, "--upper-tag");
                    break;
                case "--history-mode":
                    string historyModeValue = ReadValue(args, ref i, "--history-mode");
                    if (!Enum.TryParse<SeedHistoryMode>(historyModeValue, ignoreCase: true, out SeedHistoryMode historyMode))
                    {
                        throw new InvalidOperationException($"Unknown history mode '{historyModeValue}'.");
                    }

                    options.HistoryMode = historyMode;
                    break;
                case "--max-replay-commits":
                    string maxReplayCommitCountValue = ReadValue(args, ref i, "--max-replay-commits");
                    if (!int.TryParse(maxReplayCommitCountValue, out int maxReplayCommitCount) || maxReplayCommitCount <= 0)
                    {
                        throw new InvalidOperationException("--max-replay-commits must be a positive integer.");
                    }

                    options.MaxReplayCommitCount = maxReplayCommitCount;
                    break;
                case "--profile":
                    string profileValue = ReadValue(args, ref i, "--profile");
                    if (!Enum.TryParse<SeedProfile>(profileValue, ignoreCase: true, out SeedProfile profile))
                    {
                        throw new InvalidOperationException($"Unknown profile '{profileValue}'.");
                    }

                    options.Profile = profile;
                    break;
                case "--dry-run":
                    options.DryRun = true;
                    break;
                case "--help":
                case "-h":
                    throw new InvalidOperationException(BuildUsage());
                default:
                    throw new InvalidOperationException($"Unknown argument '{arg}'.{Environment.NewLine}{BuildUsage()}");
            }
        }

        if (string.IsNullOrWhiteSpace(options.ConfigPath))
        {
            throw new InvalidOperationException("--config is required.");
        }

        return options;
    }

    private static string ReadValue(string[] args, ref int index, string optionName)
    {
        int nextIndex = index + 1;
        if (nextIndex >= args.Length)
        {
            throw new InvalidOperationException($"Missing value for {optionName}.");
        }

        index = nextIndex;
        return args[nextIndex];
    }

    private static string BuildUsage() =>
        """
        Usage:
          b4u-seed seed --config seedsettings.json [--profile smoke|full] [--namespace value] [--git-repo path] [--lower-tag value] [--upper-tag value] [--history-mode SampledReplay|FullReplay] [--max-replay-commits value] [--port value] [--admin-user value] [--admin-client value] [--dry-run]
          b4u-seed verify --config seedsettings.json [--dry-run]
          b4u-seed cleanup --config seedsettings.json [--dry-run]
          b4u-seed resolve-fixture --config seedsettings.json [--namespace value] [--port value] [--admin-user value] [--admin-client value] [--dry-run]
          b4u-seed revision-graph-fixture --config seedsettings.json [--namespace value] [--port value] [--admin-user value] [--admin-client value] [--dry-run]
          b4u-seed project-fixture --config seedsettings.json [--namespace value] [--port value] [--admin-user value] [--admin-client value] [--dry-run]
        """;
}

internal sealed class SeedCommandLineOptions
{
    public SeedVerb Verb { get; set; }
    public string ConfigPath { get; set; } = string.Empty;
    public string? Port { get; set; }
    public string? AdminUser { get; set; }
    public string? AdminClient { get; set; }
    public string? GitRepositoryPath { get; set; }
    public string? NamespaceId { get; set; }
    public string? LowerTag { get; set; }
    public string? UpperTag { get; set; }
    public SeedHistoryMode? HistoryMode { get; set; }
    public int? MaxReplayCommitCount { get; set; }
    public SeedProfile? Profile { get; set; }
    public bool DryRun { get; set; }
}
