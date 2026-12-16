using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Launches the out-of-process diagnostics viewer.
/// </summary>
public sealed class DiagnosticsToolLauncher : IDiagnosticsToolLauncher
{
    private const string DiagnosticsExecutableName = "B4U.Diagnostics.exe";
    private readonly UserSettings _userSettings;
    private readonly DiagnosticsTelemetryService _telemetryService;
    private readonly INotificationService _notificationService;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="DiagnosticsToolLauncher"/> class.
    /// </summary>
    public DiagnosticsToolLauncher(
        UserSettings userSettings,
        DiagnosticsTelemetryService telemetryService,
        INotificationService notificationService,
        ILogger logger)
    {
        _userSettings = userSettings;
        _telemetryService = telemetryService;
        _notificationService = notificationService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task LaunchAsync()
    {
        try
        {
            if (!_userSettings.Diagnostics.EnableUdpTelemetry)
            {
                _userSettings.Diagnostics.EnableUdpTelemetry = true;
                _userSettings.Save();
            }

            _telemetryService.Start();

            string? executablePath = FindDiagnosticsExecutable();
            if (executablePath is null)
            {
                await _notificationService.NotifyWarning(
                    "B4U.Diagnostics.exe was not found next to B4U or in the diagnostics build output.",
                    "Diagnostics");
                return;
            }

            ProcessStartInfo startInfo = new(executablePath)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(executablePath) ?? AppContext.BaseDirectory
            };
            Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to launch B4U diagnostics viewer");
            await _notificationService.NotifyError(ex, "Failed to launch diagnostics");
        }
    }

    private static string? FindDiagnosticsExecutable()
    {
        string appDirectory = AppContext.BaseDirectory;
        string isolatedCompanionPath = Path.Combine(appDirectory, "Diagnostics", DiagnosticsExecutableName);
        if (File.Exists(isolatedCompanionPath))
        {
            return isolatedCompanionPath;
        }

        string localPath = Path.Combine(appDirectory, DiagnosticsExecutableName);
        if (File.Exists(localPath))
        {
            return localPath;
        }

        DirectoryInfo appOutputDirectory = new(appDirectory.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar));
        DirectoryInfo? binDirectory = appOutputDirectory.Parent?.Parent;
        if (binDirectory is null)
        {
            return null;
        }

        string siblingBuildPath = Path.Combine(
            binDirectory.FullName,
            "..", "..", "B4U.Diagnostics", "bin",
            appOutputDirectory.Name,
            DiagnosticsExecutableName);

        return File.Exists(siblingBuildPath) ? siblingBuildPath : null;
    }
}
