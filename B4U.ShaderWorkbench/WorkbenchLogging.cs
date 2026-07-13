using Serilog;
using Serilog.Events;

namespace B4U.ShaderWorkbench;

/// <summary>Configures persistent diagnostics for the shader workbench.</summary>
public static class WorkbenchLogging
{
    public static string LogsDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".b4u",
        "shader-workbench",
        "logs");

    public static void Configure()
    {
        Directory.CreateDirectory(LogsDirectory);
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                Path.Combine(LogsDirectory, "log.txt"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                restrictedToMinimumLevel: LogEventLevel.Debug,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} - {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
        Log.Information("Shader workbench logging initialized at {LogsDirectory}", LogsDirectory);
    }
}
