using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Service for launching external diff applications.
/// Handles variable substitution and temp file management for depot file comparisons.
/// </summary>
public class ExternalDiffService : IExternalDiffService
{
    private readonly ILogger _logger;
    private readonly UserSettings _userSettings;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;

    public ExternalDiffService(
        ILogger logger,
        UserSettings userSettings,
        PerforceService perforceService,
        INotificationService notificationService)
    {
        _logger = logger;
        _userSettings = userSettings;
        _perforceService = perforceService;
        _notificationService = notificationService;
    }

    /// <inheritdoc />
    public bool IsConfigured =>
        _userSettings.ExternalDiff.UseExternalDiff &&
        !string.IsNullOrWhiteSpace(_userSettings.ExternalDiff.Application) &&
        File.Exists(_userSettings.ExternalDiff.Application);

    /// <inheritdoc />
    public async Task<bool> LaunchDiffAsync(
        string leftFile,
        string rightFile,
        string? leftLabel = null,
        string? rightLabel = null)
    {
        if (!IsConfigured)
        {
            await _notificationService.NotifyWarning(
                "External diff application is not configured. Configure it in Settings â†’ Diff.",
                "External Diff");
            return false;
        }

        try
        {
            string arguments = SubstituteVariables(
                _userSettings.ExternalDiff.Arguments,
                leftFile,
                rightFile,
                leftLabel ?? Path.GetFileName(leftFile),
                rightLabel ?? Path.GetFileName(rightFile));

            _logger.Information(
                "Launching external diff: {Application} {Arguments}",
                _userSettings.ExternalDiff.Application,
                arguments);

            ProcessStartInfo startInfo = new()
            {
                FileName = _userSettings.ExternalDiff.Application,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            Process.Start(startInfo);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to launch external diff application");
            await _notificationService.NotifyError(ex, "Failed to launch external diff");
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<bool> LaunchWorkspaceDiffAsync(string depotSpec, string localFile)
    {
        if (!IsConfigured)
        {
            await _notificationService.NotifyWarning(
                "External diff application is not configured. Configure it in Settings â†’ Diff.",
                "External Diff");
            return false;
        }

        try
        {
            // Fetch the depot file to a temp location
            string? tempFile = await FetchDepotFileToTempAsync(depotSpec);
            if (tempFile == null)
            {
                await _notificationService.NotifyWarning(
                    $"Failed to fetch depot file: {depotSpec}",
                    "External Diff");
                return false;
            }

            string depotLabel = ExtractFileLabel(depotSpec);
            string localLabel = Path.GetFileName(localFile) + " (workspace)";

            return await LaunchDiffAsync(tempFile, localFile, depotLabel, localLabel);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to launch workspace diff for {DepotSpec}", depotSpec);
            await _notificationService.NotifyError(ex, "Failed to launch external diff");
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<bool> LaunchDepotDiffAsync(string leftSpec, string rightSpec)
    {
        if (!IsConfigured)
        {
            await _notificationService.NotifyWarning(
                "External diff application is not configured. Configure it in Settings â†’ Diff.",
                "External Diff");
            return false;
        }

        try
        {
            // Fetch both depot files to temp locations
            string? leftTemp = await FetchDepotFileToTempAsync(leftSpec);
            string? rightTemp = await FetchDepotFileToTempAsync(rightSpec);

            if (leftTemp == null || rightTemp == null)
            {
                await _notificationService.NotifyWarning(
                    "Failed to fetch one or both depot files for comparison.",
                    "External Diff");
                return false;
            }

            string leftLabel = ExtractFileLabel(leftSpec);
            string rightLabel = ExtractFileLabel(rightSpec);

            return await LaunchDiffAsync(leftTemp, rightTemp, leftLabel, rightLabel);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to launch depot diff for {LeftSpec} vs {RightSpec}", leftSpec, rightSpec);
            await _notificationService.NotifyError(ex, "Failed to launch external diff");
            return false;
        }
    }

    /// <summary>
    /// Fetches a depot file to a temporary location using p4 print.
    /// </summary>
    private async Task<string?> FetchDepotFileToTempAsync(string depotSpec)
    {
        try
        {
            // Extract filename and revision for temp file naming
            string fileName = Path.GetFileName(depotSpec.Split('#')[0].Split('@')[0]);
            string revision = ExtractRevision(depotSpec);
            string tempFileName = $"{Path.GetFileNameWithoutExtension(fileName)}_{revision}{Path.GetExtension(fileName)}";
            string tempPath = Path.Combine(Path.GetTempPath(), "B4U_Diff", tempFileName);

            // Ensure temp directory exists
            Directory.CreateDirectory(Path.GetDirectoryName(tempPath)!);

            // Use p4 print to fetch the file
            string? result = await _perforceService.RunRawAsync("print", ["-q", "-o", tempPath, depotSpec]);
            
            if (File.Exists(tempPath))
            {
                _logger.Debug("Fetched depot file {DepotSpec} to {TempPath}", depotSpec, tempPath);
                return tempPath;
            }

            _logger.Warning("p4 print did not create expected file for {DepotSpec}", depotSpec);
            return null;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to fetch depot file {DepotSpec}", depotSpec);
            return null;
        }
    }

    /// <summary>
    /// Extracts a human-readable label from a depot spec.
    /// </summary>
    private static string ExtractFileLabel(string depotSpec)
    {
        // //depot/path/file.txt#5 -> file.txt#5
        string fileName = Path.GetFileName(depotSpec.Split('#')[0].Split('@')[0]);
        string revision = ExtractRevision(depotSpec);
        return string.IsNullOrEmpty(revision) ? fileName : $"{fileName}#{revision}";
    }

    /// <summary>
    /// Extracts the revision number from a depot spec.
    /// </summary>
    private static string ExtractRevision(string depotSpec)
    {
        // Handle #rev format
        int hashIndex = depotSpec.LastIndexOf('#');
        if (hashIndex >= 0 && hashIndex < depotSpec.Length - 1)
        {
            return depotSpec[(hashIndex + 1)..];
        }

        // Handle @change format
        int atIndex = depotSpec.LastIndexOf('@');
        if (atIndex >= 0 && atIndex < depotSpec.Length - 1)
        {
            return "c" + depotSpec[(atIndex + 1)..];
        }

        return "head";
    }

    /// <summary>
    /// Substitutes variables in the arguments string.
    /// </summary>
    /// <param name="arguments">The arguments template.</param>
    /// <param name="leftFile">Path to the left file.</param>
    /// <param name="rightFile">Path to the right file.</param>
    /// <param name="leftLabel">Label for the left file.</param>
    /// <param name="rightLabel">Label for the right file.</param>
    private static string SubstituteVariables(
        string arguments,
        string leftFile,
        string rightFile,
        string leftLabel,
        string rightLabel)
    {
        if (string.IsNullOrEmpty(arguments))
        {
            // Default to just passing the two files
            return $"\"{leftFile}\" \"{rightFile}\"";
        }

        StringBuilder result = new(arguments.Length * 2);

        for (int i = 0; i < arguments.Length; i++)
        {
            if (arguments[i] == '%' && i + 1 < arguments.Length)
            {
                char next = arguments[i + 1];
                string? replacement = next switch
                {
                    '1' => QuoteIfNeeded(leftFile),
                    '2' => QuoteIfNeeded(rightFile),
                    'n' => QuoteIfNeeded(Path.GetFileName(leftFile)),
                    'm' => QuoteIfNeeded(Path.GetFileName(rightFile)),
                    't' => QuoteIfNeeded(leftLabel),
                    'T' => QuoteIfNeeded(rightLabel),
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
}
