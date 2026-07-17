using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Service for launching external merge applications during resolve operations.
/// Fetches base and theirs files to temp locations and launches the merge tool.
/// </summary>
public class ExternalMergeService : IExternalMergeService
{
    private readonly ILogger _logger;
    private readonly UserSettings _userSettings;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;

    private string _originalFileContent = string.Empty;

    public ExternalMergeService(
        ILogger logger,
        UserSettings userSettings,
        PerforceService perforceService,
        INotificationService notificationService,
        IDialogService dialogService)
    {
        _logger = logger;
        _userSettings = userSettings;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _dialogService = dialogService;
    }

    /// <inheritdoc />
    public bool IsConfigured
    {
        get
        {
            ExternalMergeSettings settings = _userSettings.ExternalMerge;
            if (settings.UseP4Merge)
            {
                return true;
            }

            return !string.IsNullOrWhiteSpace(settings.Application) &&
                   File.Exists(settings.Application);
        }
    }

    /// <inheritdoc />
    public bool IsUsingP4Merge => _userSettings.ExternalMerge.UseP4Merge;

    /// <inheritdoc />
    public async Task<bool> LaunchMergeToolFromSpecsAsync(
        string depotFile,
        string baseSpec,
        string theirsSpec,
        string localPath,
        string? changeId = null)
    {
        // Validate connection details are available
        if (string.IsNullOrWhiteSpace(_perforceService.Port) ||
            string.IsNullOrWhiteSpace(_perforceService.User) ||
            string.IsNullOrWhiteSpace(_perforceService.Client))
        {
            await _notificationService.NotifyWarning(
                "Perforce connection not established. Please connect first.",
                "External Merge");
            return false;
        }

        if (string.IsNullOrWhiteSpace(depotFile) || string.IsNullOrWhiteSpace(baseSpec) ||
            string.IsNullOrWhiteSpace(theirsSpec) || string.IsNullOrWhiteSpace(localPath))
        {
            _logger.Warning(
                "Missing file specs for merge: depot={DepotFile}, base={BaseSpec}, theirs={TheirsSpec}, local={LocalPath}",
                depotFile, baseSpec, theirsSpec, localPath);
            await _notificationService.NotifyWarning(
                "Missing file information for merge operation.",
                "External Merge");
            return false;
        }

        // Get configured merge tool path for P4MERGE env var
        string? mergeToolPath = GetConfiguredMergeToolPath();

        // Save original workspace file content to temp location for merge base
        string originalContent = await File.ReadAllTextAsync(localPath);
        string tempOriginalPath = Path.Combine(Path.GetTempPath(), "B4U_Merge", 
            $"{Path.GetFileNameWithoutExtension(localPath)}_ORIGINAL{Path.GetExtension(localPath)}");
        Directory.CreateDirectory(Path.GetDirectoryName(tempOriginalPath)!);
        await File.WriteAllTextAsync(tempOriginalPath, originalContent);


        try
        {
            _logger.Information(
                "Starting interactive resolve session for {DepotFile} with merge tool",
                depotFile);

            // Create interactive resolve session using CLI
            await using var session = new InteractiveResolveSession(
                depotFile,
                "p4",
                _perforceService.Port,
                _perforceService.User,
                _perforceService.Client,
                _perforceService.Password,
                mergeToolPath,
                _logger);

            // Wire up events for logging
            session.DiffChunksReceived += (_, info) =>
                _logger.Information("Diff chunks for {DepotFile}: {Info}", depotFile, info);
            session.StateChanged += (_, state) =>
                _logger.Debug("Session state for {DepotFile}: {State}", depotFile, state);
            session.OutputReceived += (_, line) =>
                _logger.Verbose("p4 resolve output: {Line}", line);

            // Start session
            if (!await session.StartAsync())
            {
                string errorMsg = session.ErrorMessage ?? "Failed to start resolve session";
                _logger.Warning("Failed to start interactive resolve: {Error}", errorMsg);
                await _notificationService.NotifyError(errorMsg, "Merge Failed");
                return false;
            }

            _logger.Information("Interactive session ready, launching merge tool");

            // Launch merge tool via 'm' command
            if (!await session.SendMergeAsync())
            {
                _logger.Warning("Merge tool was cancelled or failed");
                await _notificationService.NotifyWarning(
                    "Merge was cancelled",
                    "Merge Cancelled");
                return false;
            }

            _logger.Information("Merge tool exited, accepting edited result");

            // Accept the edited result via 'ae' command
            if (!await session.SendAcceptEditAsync())
            {
                string errorMsg = session.ErrorMessage ?? "Failed to accept merge result";
                _logger.Warning("Failed to accept merge: {Error}", errorMsg);
                await _notificationService.NotifyError(errorMsg, "Merge Failed");
                return false;
            }

            string fileName = Path.GetFileName(localPath);
            _logger.Information("Merge completed successfully for {DepotFile}", depotFile);
            await _notificationService.NotifySuccess(
                $"Merged and resolved: {fileName}",
                "Merge Complete");
            return true;
        }
        catch (Exception ex)
        {
            // Restore original file content that could have been overwritten back to the workspace file
            if (File.Exists(tempOriginalPath))
            {
                await File.WriteAllTextAsync(localPath, originalContent);
                File.Delete(tempOriginalPath);
                _logger.Information("Restored original workspace file content for {LocalPath}", localPath);
            }

            _logger.Error(ex, "Failed to launch merge tool for {LocalPath}", localPath);
            await _notificationService.NotifyError(ex, "Failed to launch merge tool");
            return false;
        }
    }

    /// <summary>
    /// Gets the configured merge tool path for setting P4MERGE environment variable.
    /// </summary>
    private string? GetConfiguredMergeToolPath()
    {
        ExternalMergeSettings settings = _userSettings.ExternalMerge;

        // Priority: P4MergeToolPath > Application (if not UseP4Merge) > find P4Merge
        if (!string.IsNullOrWhiteSpace(settings.P4MergeToolPath))
        {
            return settings.P4MergeToolPath;
        }

        if (!settings.UseP4Merge && !string.IsNullOrWhiteSpace(settings.Application))
        {
            return settings.Application;
        }

        if (settings.UseP4Merge)
        {
            string p4merge = FindP4Merge();
            if (!string.IsNullOrEmpty(p4merge))
            {
                return p4merge;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<bool> LaunchMergeToolAsync(
        string baseFile,
        string theirsFile,
        string yoursFile,
        string resultFile,
        string? fileExtension = null)
    {
        // Public interface - use empty labels
        return await LaunchMergeToolInternalAsync(
            baseFile, theirsFile, yoursFile, resultFile,
            baseLabel: null, theirsLabel: null, fileExtension);
    }

    /// <summary>
    /// Internal method that launches the merge tool with optional labels for P4Merge.
    /// </summary>
    private async Task<bool> LaunchMergeToolInternalAsync(
        string baseFile,
        string theirsFile,
        string yoursFile,
        string resultFile,
        string? baseLabel,
        string? theirsLabel,
        string? fileExtension = null)
    {
        if (!IsConfigured)
        {
            await _notificationService.NotifyWarning(
                "External merge application is not configured. Configure it in Settings â†’ Merge.",
                "External Merge");
            return false;
        }

        try
        {
            ExternalMergeSettings settings = _userSettings.ExternalMerge;
            string application;
            string arguments;

            // Check for per-extension override
            ExtensionMergeOverride? extensionOverride = null;
            if (!string.IsNullOrWhiteSpace(fileExtension))
            {
                extensionOverride = settings.ExtensionOverrides
                    .FirstOrDefault(o => o.Extension.Equals(fileExtension, StringComparison.OrdinalIgnoreCase));
            }

            if (extensionOverride != null && !string.IsNullOrWhiteSpace(extensionOverride.Application))
            {
                application = extensionOverride.Application;
                arguments = SubstituteVariables(extensionOverride.Arguments, baseFile, theirsFile, yoursFile, resultFile);
                _logger.Debug("Using extension override for .{Extension}: {Application}", fileExtension, application);
            }
            else if (settings.UseP4Merge)
            {
                // Find P4Merge in common locations
                application = FindP4Merge();
                if (string.IsNullOrEmpty(application))
                {
                    await _notificationService.NotifyWarning(
                        "P4Merge not found. Please install Perforce Visual Tools or configure a custom merge application.",
                        "External Merge");
                    return false;
                }
                // Build P4Merge arguments matching P4V's format:
                // p4merge -dl -nb <base_label> -nl <theirs_label> -nr <yours_label> -nm <result_label> <base> <theirs> <yours> <result>
                arguments = BuildP4MergeArguments(baseFile, theirsFile, yoursFile, resultFile, baseLabel, theirsLabel);
            }
            else
            {
                application = settings.Application;
                arguments = SubstituteVariables(settings.Arguments, baseFile, theirsFile, yoursFile, resultFile);
            }

            _logger.Information(
                "Launching external merge: {Application} {Arguments}",
                application,
                arguments);

            ProcessStartInfo startInfo = new()
            {
                FileName = application,
                Arguments = arguments,
                UseShellExecute = true,  // Must be true to avoid stdin/stdout redirection that causes P4Merge to freeze
                CreateNoWindow = false
            };

            Process? process = Process.Start(startInfo);
            if (process == null)
            {
                _logger.Warning("Failed to start merge process");
                return false;
            }

            // Wait for the merge tool to exit
            _logger.Debug("Waiting for merge tool to exit...");
            await process.WaitForExitAsync();
            _logger.Debug("Merge tool exited with code {ExitCode}", process.ExitCode);

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to launch external merge application");
            await _notificationService.NotifyError(ex, "Failed to launch merge tool");
            return false;
        }
    }

    /// <summary>
    /// Builds P4Merge command line arguments matching P4V's format.
    /// Format: -dl -nb <base_label> -nl <theirs_label> -nr <yours_label> -nm <result_label> <base> <theirs> <yours> <result>
    /// </summary>
    private static string BuildP4MergeArguments(
        string baseFile,
        string theirsFile,
        string yoursFile,
        string resultFile,
        string? baseLabel,
        string? theirsLabel)
    {
        var sb = new StringBuilder();
        
        // -dl = diff line mode
        sb.Append("-dl ");
        
        // Labels for each pane
        // -nb = base label
        sb.Append("-nb ");
        sb.Append(QuoteIfNeeded(baseLabel ?? Path.GetFileName(baseFile)));
        sb.Append(' ');
        
        // -nl = left/theirs label  
        sb.Append("-nl ");
        sb.Append(QuoteIfNeeded(theirsLabel ?? Path.GetFileName(theirsFile)));
        sb.Append(' ');
        
        // -nr = right/yours label
        sb.Append("-nr ");
        sb.Append(QuoteIfNeeded(yoursFile));
        sb.Append(' ');
        
        // -nm = merge result label
        sb.Append("-nm ");
        sb.Append(QuoteIfNeeded("Merge result"));
        sb.Append(' ');
        
        // File paths: base theirs yours result
        sb.Append(QuoteIfNeeded(baseFile));
        sb.Append(' ');
        sb.Append(QuoteIfNeeded(theirsFile));
        sb.Append(' ');
        sb.Append(QuoteIfNeeded(yoursFile));
        sb.Append(' ');
        sb.Append(QuoteIfNeeded(resultFile));
        
        return sb.ToString();
    }


    /// <summary>
    /// Finds P4Merge in common installation locations.
    /// </summary>
    private static string FindP4Merge()
    {
        string[] commonPaths =
        [
            // Windows paths
            @"C:\Program Files\Perforce\p4merge.exe",
            @"C:\Program Files (x86)\Perforce\p4merge.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Perforce", "p4merge.exe"),
            // macOS paths
            "/Applications/p4merge.app/Contents/MacOS/p4merge",
            "/usr/local/bin/p4merge",
            // Linux paths
            "/usr/bin/p4merge",
            "/opt/perforce/bin/p4merge"
        ];

        foreach (string path in commonPaths)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        // Try to find in PATH
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (string dir in pathEnv.Split(Path.PathSeparator))
            {
                string p4mergePath = Path.Combine(dir, OperatingSystem.IsWindows() ? "p4merge.exe" : "p4merge");
                if (File.Exists(p4mergePath))
                {
                    return p4mergePath;
                }
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// Substitutes variables in the arguments string.
    /// </summary>
    private static string SubstituteVariables(
        string arguments,
        string baseFile,
        string theirsFile,
        string yoursFile,
        string resultFile)
    {
        if (string.IsNullOrEmpty(arguments))
        {
            // Default P4Merge argument order
            return $"\"{baseFile}\" \"{theirsFile}\" \"{yoursFile}\" \"{resultFile}\"";
        }

        StringBuilder result = new(arguments.Length * 2);

        for (int i = 0; i < arguments.Length; i++)
        {
            if (arguments[i] == '%' && i + 1 < arguments.Length)
            {
                char next = arguments[i + 1];
                string? replacement = next switch
                {
                    'b' => QuoteIfNeeded(baseFile),
                    '1' => QuoteIfNeeded(theirsFile),
                    '2' => QuoteIfNeeded(yoursFile),
                    'r' => QuoteIfNeeded(resultFile),
                    'n' => QuoteIfNeeded(Path.GetFileName(baseFile)),
                    'm' => QuoteIfNeeded(Path.GetFileName(theirsFile)),
                    'y' => QuoteIfNeeded(Path.GetFileName(yoursFile)),
                    '%' => "%",
                    _ => null
                };

                if (replacement != null)
                {
                    result.Append(replacement);
                    i++; // Skip the next character
                    continue;
                }
            }

            result.Append(arguments[i]);
        }

        return result.ToString();
    }

    /// <summary>
    /// Quotes a path if it contains spaces.
    /// </summary>
    private static string QuoteIfNeeded(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        return path.Contains(' ') ? $"\"{path}\"" : path;
    }

    /// <inheritdoc />
    public InteractiveResolveSession? CreateInteractiveSession(string depotFile)
    {
        if (string.IsNullOrWhiteSpace(_perforceService.Port) ||
            string.IsNullOrWhiteSpace(_perforceService.User) ||
            string.IsNullOrWhiteSpace(_perforceService.Client))
        {
            _logger.Warning("Cannot create interactive session: Perforce connection not established");
            return null;
        }

        string? mergeToolPath = GetConfiguredMergeToolPath();

        return new InteractiveResolveSession(
            depotFile,
            "p4",
            _perforceService.Port,
            _perforceService.User,
            _perforceService.Client,
            _perforceService.Password,
            mergeToolPath,
            _logger);
    }

    /// <inheritdoc />
    public async Task RevertFileAsync(string depotFile)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            return;
        }

        try
        {
            _logger.Information("Reverting file: {DepotFile}", depotFile);
            // await _perforceService.RevertAsync([depotFile]);
            // TODO: NO!
            // Actionable debt: this method is intentionally a no-op because ordinary
            // `p4 revert` can discard workspace edits during interactive-resolve cleanup.
            // Define the required cancel semantics (restore temporary merge output versus
            // preserve user edits), then cover them with a seeded functional test before
            // enabling any destructive Perforce command.
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to revert file: {DepotFile}", depotFile);
            throw;
        }
    }
}
