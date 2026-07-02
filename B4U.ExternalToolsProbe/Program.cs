using System.Text.Json;

namespace B4U.ExternalToolsProbe;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            ProbeOptions options = ProbeOptions.Parse(args);
            ProbeReport report = RunProbe(options);
            WriteReport(report, options);
            return ResolveExitCode(report, options);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine();
            Console.Error.WriteLine(ProbeOptions.Usage);
            return 1;
        }
    }

    private static ProbeReport RunProbe(ProbeOptions options)
    {
        var report = new ProbeReport
        {
            TimestampUtc = DateTimeOffset.UtcNow,
            CurrentDirectory = Directory.GetCurrentDirectory(),
            RawArgs = options.RawArgs
        };

        ValidateRequired(options, report);
        ValidateContext(options, report);
        ValidateExpectations(options, report);
        ValidateConsistency(options, report);
        ValidateFileSystem(options, report);
        ValidateForcedOutcome(options, report);
        return report;
    }

    private static int ResolveExitCode(ProbeReport report, ProbeOptions options)
    {
        if (options.ForceSuccess && options.ForceFailure)
        {
            return 1;
        }

        if (options.ForceSuccess)
        {
            return 0;
        }

        if (options.ForceFailure)
        {
            return 2;
        }

        return report.IsValid ? 0 : 2;
    }

    private static void ValidateRequired(ProbeOptions options, ProbeReport report)
    {
        foreach (string required in options.Required)
        {
            RequireField(options, report, required);
        }
    }

    private static void ValidateContext(ProbeOptions options, ProbeReport report)
    {
        if (string.IsNullOrWhiteSpace(options.Context))
        {
            return;
        }

        string context = options.Context.Trim().ToLowerInvariant();
        switch (context)
        {
            case "any":
                break;
            case "submit-override":
            case "submit":
                RequireFields(options, report, "changelist", "pending", "user", "client", "port");
                break;
            case "opened-files":
            case "shelved-files":
            case "file-selection":
                RequireFields(options, report, "depot-files", "local-files", "user", "client", "port");
                break;
            case "pending-changelist":
                RequireFields(options, report, "changelist", "pending", "user", "client", "port");
                break;
            case "submitted-change":
                RequireFields(options, report, "changelist", "submitted", "user", "client", "port");
                break;
            case "depot-tree":
            case "history-grid":
                RequireFields(options, report, "depot-files", "user", "client", "port");
                break;
            default:
                report.Errors.Add($"Unknown context '{options.Context}'.");
                break;
        }
    }

    private static void RequireFields(ProbeOptions options, ProbeReport report, params string[] requiredFields)
    {
        foreach (string requiredField in requiredFields)
        {
            RequireField(options, report, requiredField);
        }
    }

    private static void RequireField(ProbeOptions options, ProbeReport report, string required)
    {
        bool present = required switch
        {
            "depot-files" => options.DepotFiles.Count > 0,
            "local-files" => options.LocalFiles.Count > 0,
            "changelist" => !string.IsNullOrWhiteSpace(options.Changelist),
            "pending" => !string.IsNullOrWhiteSpace(options.Pending),
            "submitted" => !string.IsNullOrWhiteSpace(options.Submitted),
            "user" => !string.IsNullOrWhiteSpace(options.User),
            "revision" => !string.IsNullOrWhiteSpace(options.Revision),
            "client" => !string.IsNullOrWhiteSpace(options.Client),
            "port" => !string.IsNullOrWhiteSpace(options.Port),
            "workspace-root" => !string.IsNullOrWhiteSpace(options.WorkspaceRoot),
            "percent-literal" => options.PercentLiteral == "%",
            "dollar-literal" => options.DollarLiteral == "$",
            _ => throw new InvalidOperationException($"Unknown required field '{required}'.")
        };

        if (!present)
        {
            report.Errors.Add($"Required field '{required}' is missing or empty.");
        }
    }

    private static void ValidateExpectations(ProbeOptions options, ProbeReport report)
    {
        CheckExpected("changelist", options.ExpectedChangelist, options.Changelist, report);
        CheckExpected("pending", options.ExpectedPending, options.Pending, report);
        CheckExpected("submitted", options.ExpectedSubmitted, options.Submitted, report);
        CheckExpected("user", options.ExpectedUser, options.User, report);
        CheckExpected("revision", options.ExpectedRevision, options.Revision, report);
        CheckExpected("client", options.ExpectedClient, options.Client, report);
        CheckExpected("port", options.ExpectedPort, options.Port, report);
        CheckExpected("workspace-root", options.ExpectedWorkspaceRoot, options.WorkspaceRoot, report);
        CheckExpected("percent-literal", options.ExpectedPercentLiteral, options.PercentLiteral, report);
        CheckExpected("dollar-literal", options.ExpectedDollarLiteral, options.DollarLiteral, report);

        if (options.ExpectedSelectionCount is int expectedSelectionCount)
        {
            int actualCount = options.DepotFiles.Count;
            if (actualCount != expectedSelectionCount)
            {
                report.Errors.Add(
                    $"Expected selection count {expectedSelectionCount}, but actual depot file count was {actualCount}.");
            }
        }
    }

    private static void ValidateConsistency(ProbeOptions options, ProbeReport report)
    {
        if (options.Strict)
        {
            if (string.IsNullOrWhiteSpace(options.Changelist)
                || string.IsNullOrWhiteSpace(options.Pending)
                || string.IsNullOrWhiteSpace(options.Submitted))
            {
                report.Errors.Add("Strict mode requires changelist, pending, and submitted values.");
            }
        }

        if (!string.IsNullOrWhiteSpace(options.Changelist)
            && !string.IsNullOrWhiteSpace(options.Pending)
            && !string.Equals(options.Changelist, options.Pending, StringComparison.Ordinal))
        {
            report.Errors.Add($"%c ('{options.Changelist}') did not match %p ('{options.Pending}').");
        }

        if (!string.IsNullOrWhiteSpace(options.Changelist)
            && !string.IsNullOrWhiteSpace(options.Submitted)
            && !string.Equals(options.Changelist, options.Submitted, StringComparison.Ordinal))
        {
            report.Errors.Add($"%c ('{options.Changelist}') did not match %s ('{options.Submitted}').");
        }
    }

    private static void ValidateFileSystem(ProbeOptions options, ProbeReport report)
    {
        if (!options.VerifyLocalFilesExist)
        {
            return;
        }

        foreach (string localFile in options.LocalFiles)
        {
            if (!File.Exists(localFile))
            {
                report.Errors.Add($"Local file does not exist: {localFile}");
            }
        }
    }

    private static void ValidateForcedOutcome(ProbeOptions options, ProbeReport report)
    {
        if (options.ForceSuccess && options.ForceFailure)
        {
            report.Errors.Add("Cannot use both --force-success and --force-failure.");
            return;
        }

        if (options.ForceFailure)
        {
            report.Errors.Add("Forced failure requested.");
        }
    }

    private static void WriteReport(ProbeReport report, ProbeOptions options)
    {
        string status = options.ForceSuccess && options.ForceFailure
            ? "INVALID"
            : options.ForceSuccess
            ? "FORCED PASS"
            : report.IsValid ? "PASS" : "FAIL";
        Console.WriteLine($"External tools probe: {status}");
        Console.WriteLine($"CurrentDirectory: {report.CurrentDirectory}");
        Console.WriteLine($"TimestampUtc: {report.TimestampUtc:O}");
        Console.WriteLine($"Context: {options.Context ?? "<none>"}");

        if (report.Errors.Count > 0)
        {
            Console.WriteLine("Errors:");
            foreach (string error in report.Errors)
            {
                Console.WriteLine($"- {error}");
            }
        }

        if (options.EmitJsonPath is not null)
        {
            string? directory = Path.GetDirectoryName(options.EmitJsonPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(options.EmitJsonPath, json);
            Console.WriteLine($"ReportJson: {options.EmitJsonPath}");
        }
    }

    private static void CheckExpected(string name, string? expected, string? actual, ProbeReport report)
    {
        if (expected is null)
        {
            return;
        }

        if (!string.Equals(expected, actual, StringComparison.Ordinal))
        {
            report.Errors.Add($"Expected {name}='{expected}', actual was '{actual ?? "<null>"}'.");
        }
    }
}

internal sealed class ProbeOptions
{
    public static string Usage =>
        """
        Usage:
          b4u-external-tools-probe [options]

        Input options (values provided by external tool variable substitution):
          --depot-files <value...>      Value(s) from %d or %D (repeatable group)
          --local-files <value...>      Value(s) from %f or %F (repeatable group)
          --changelist <value>          Value from %c or %C
          --pending <value>             Value from %p or %P
          --submitted <value>           Value from %s or %S
          --user <value>                Value from %u or $u
          --revision <value>            Value from %r
          --client <value>              Value from $c
          --port <value>                Value from $p
          --workspace-root <value>      Value from $r
          --percent-literal <value>     Value from %% or $%
          --dollar-literal <value>      Value from $$

        Validation options:
          --context <name>              Apply context preset. Supported names:
                                        any, submit-override, opened-files, shelved-files,
                                        pending-changelist, submitted-change, depot-tree,
                                        history-grid, file-selection
          --strict
          --verify-local-files-exist
          --require <name>              Require field (repeatable). Supported names:
                                        depot-files, local-files, changelist, pending, submitted,
                                        user, revision, client, port, workspace-root,
                                        percent-literal, dollar-literal

        Expectation options:
          --expect-changelist <value>
          --expect-pending <value>
          --expect-submitted <value>
          --expect-user <value>
          --expect-revision <value>
          --expect-client <value>
          --expect-port <value>
          --expect-workspace-root <value>
          --expect-selection-count <int>
          --expect-percent-literal <value>
          --expect-dollar-literal <value>

        Reporting options:
          --emit-json <path>            Write machine-readable report to disk.
          --force-success, --succeed    Exit 0 even when validation reports errors.
          --force-failure, --fail       Add a forced failure error and exit 2.
          --help
        """;

    public required string[] RawArgs { get; init; }
    public List<string> DepotFiles { get; } = [];
    public List<string> LocalFiles { get; } = [];
    public string? Changelist { get; set; }
    public string? Pending { get; set; }
    public string? Submitted { get; set; }
    public string? User { get; set; }
    public string? Revision { get; set; }
    public string? Client { get; set; }
    public string? Port { get; set; }
    public string? WorkspaceRoot { get; set; }
    public string? PercentLiteral { get; set; }
    public string? DollarLiteral { get; set; }
    public string? Context { get; set; }
    public bool Strict { get; set; }
    public bool VerifyLocalFilesExist { get; set; }
    public bool ForceSuccess { get; set; }
    public bool ForceFailure { get; set; }
    public string? EmitJsonPath { get; set; }
    public List<string> Required { get; } = [];
    public string? ExpectedChangelist { get; set; }
    public string? ExpectedPending { get; set; }
    public string? ExpectedSubmitted { get; set; }
    public string? ExpectedUser { get; set; }
    public string? ExpectedRevision { get; set; }
    public string? ExpectedClient { get; set; }
    public string? ExpectedPort { get; set; }
    public string? ExpectedWorkspaceRoot { get; set; }
    public int? ExpectedSelectionCount { get; set; }
    public string? ExpectedPercentLiteral { get; set; }
    public string? ExpectedDollarLiteral { get; set; }

    public static ProbeOptions Parse(string[] args)
    {
        var options = new ProbeOptions { RawArgs = args };

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "--help":
                case "-h":
                    throw new InvalidOperationException("Help requested.");
                case "--strict":
                    options.Strict = true;
                    break;
                case "--verify-local-files-exist":
                    options.VerifyLocalFilesExist = true;
                    break;
                case "--force-success":
                case "--succeed":
                    options.ForceSuccess = true;
                    break;
                case "--force-failure":
                case "--fail":
                    options.ForceFailure = true;
                    break;
                case "--context":
                    options.Context = ReadSingleValue(args, ref i, "--context");
                    break;
                case "--depot-files":
                    ReadMultiValue(args, ref i, options.DepotFiles, "--depot-files");
                    break;
                case "--local-files":
                    ReadMultiValue(args, ref i, options.LocalFiles, "--local-files");
                    break;
                case "--changelist":
                    options.Changelist = ReadSingleValue(args, ref i, "--changelist");
                    break;
                case "--pending":
                    options.Pending = ReadSingleValue(args, ref i, "--pending");
                    break;
                case "--submitted":
                    options.Submitted = ReadSingleValue(args, ref i, "--submitted");
                    break;
                case "--user":
                    options.User = ReadSingleValue(args, ref i, "--user");
                    break;
                case "--revision":
                    options.Revision = ReadSingleValue(args, ref i, "--revision");
                    break;
                case "--client":
                    options.Client = ReadSingleValue(args, ref i, "--client");
                    break;
                case "--port":
                    options.Port = ReadSingleValue(args, ref i, "--port");
                    break;
                case "--workspace-root":
                    options.WorkspaceRoot = ReadSingleValue(args, ref i, "--workspace-root");
                    break;
                case "--percent-literal":
                    options.PercentLiteral = ReadSingleValue(args, ref i, "--percent-literal");
                    break;
                case "--dollar-literal":
                    options.DollarLiteral = ReadSingleValue(args, ref i, "--dollar-literal");
                    break;
                case "--emit-json":
                    options.EmitJsonPath = ReadSingleValue(args, ref i, "--emit-json");
                    break;
                case "--require":
                    options.Required.Add(ReadSingleValue(args, ref i, "--require"));
                    break;
                case "--expect-changelist":
                    options.ExpectedChangelist = ReadSingleValue(args, ref i, "--expect-changelist");
                    break;
                case "--expect-pending":
                    options.ExpectedPending = ReadSingleValue(args, ref i, "--expect-pending");
                    break;
                case "--expect-submitted":
                    options.ExpectedSubmitted = ReadSingleValue(args, ref i, "--expect-submitted");
                    break;
                case "--expect-user":
                    options.ExpectedUser = ReadSingleValue(args, ref i, "--expect-user");
                    break;
                case "--expect-revision":
                    options.ExpectedRevision = ReadSingleValue(args, ref i, "--expect-revision");
                    break;
                case "--expect-client":
                    options.ExpectedClient = ReadSingleValue(args, ref i, "--expect-client");
                    break;
                case "--expect-port":
                    options.ExpectedPort = ReadSingleValue(args, ref i, "--expect-port");
                    break;
                case "--expect-workspace-root":
                    options.ExpectedWorkspaceRoot = ReadSingleValue(args, ref i, "--expect-workspace-root");
                    break;
                case "--expect-selection-count":
                    options.ExpectedSelectionCount = ReadIntegerValue(args, ref i, "--expect-selection-count");
                    break;
                case "--expect-percent-literal":
                    options.ExpectedPercentLiteral = ReadSingleValue(args, ref i, "--expect-percent-literal");
                    break;
                case "--expect-dollar-literal":
                    options.ExpectedDollarLiteral = ReadSingleValue(args, ref i, "--expect-dollar-literal");
                    break;
                default:
                    throw new InvalidOperationException($"Unknown argument '{arg}'.");
            }
        }

        return options;
    }

    private static void ReadMultiValue(string[] args, ref int index, List<string> values, string optionName)
    {
        int start = index + 1;
        if (start >= args.Length || args[start].StartsWith("--", StringComparison.Ordinal))
        {
            return;
        }

        int current = start;
        while (current < args.Length && !args[current].StartsWith("--", StringComparison.Ordinal))
        {
            values.Add(args[current]);
            current++;
        }

        index = current - 1;
    }

    private static string ReadSingleValue(string[] args, ref int index, string optionName)
    {
        int next = index + 1;
        if (next >= args.Length || args[next].StartsWith("--", StringComparison.Ordinal))
        {
            return string.Empty;
        }

        index = next;
        return args[next];
    }

    private static int ReadIntegerValue(string[] args, ref int index, string optionName)
    {
        string value = ReadSingleValue(args, ref index, optionName);
        if (!int.TryParse(value, out int parsedValue) || parsedValue < 0)
        {
            throw new InvalidOperationException($"{optionName} must be a non-negative integer.");
        }

        return parsedValue;
    }
}

internal sealed class ProbeReport
{
    public DateTimeOffset TimestampUtc { get; set; }
    public string CurrentDirectory { get; set; } = string.Empty;
    public string[] RawArgs { get; set; } = [];
    public List<string> Errors { get; } = [];
    public bool IsValid => Errors.Count == 0;
}
