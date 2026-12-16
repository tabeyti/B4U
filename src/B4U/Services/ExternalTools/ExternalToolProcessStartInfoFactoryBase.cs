using System;
using System.Diagnostics;
using System.IO;
using B4U.Models;
using B4U.Services.Base;

namespace B4U.Services.ExternalTools;

/// <summary>
/// Base process start-info factory for external tools.
/// </summary>
public abstract class ExternalToolProcessStartInfoFactoryBase : IExternalToolProcessStartInfoFactory
{
    /// <inheritdoc />
    public ProcessStartInfo CreateStartInfo(
        ExternalToolDefinition tool,
        string resolvedApplication,
        string resolvedArguments,
        string resolvedDirectory)
    {
        (string fileName, string arguments) = ResolveLaunchTarget(tool, resolvedApplication, resolvedArguments);
        ProcessStartInfo startInfo = new()
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = tool.RunInBackground,
            WindowStyle = tool.RunInBackground ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal,
            RedirectStandardOutput = tool.RunInBackground,
            RedirectStandardError = tool.RunInBackground
        };

        if (!string.IsNullOrWhiteSpace(resolvedDirectory) && Directory.Exists(resolvedDirectory))
        {
            startInfo.WorkingDirectory = resolvedDirectory;
        }

        return startInfo;
    }

    /// <summary>
    /// Resolves the executable and arguments that should be passed to process start.
    /// </summary>
    protected virtual (string FileName, string Arguments) ResolveLaunchTarget(
        ExternalToolDefinition tool,
        string resolvedApplication,
        string resolvedArguments)
    {
        string extension = Path.GetExtension(resolvedApplication);
        if (extension.Equals(".ps1", StringComparison.OrdinalIgnoreCase))
        {
            string noExit = tool.RunInBackground || tool.CloseOnCompletion ? string.Empty : "-NoExit ";
            return ("pwsh", $"{noExit}-NoLogo -NoProfile -File {QuoteArgument(resolvedApplication)} {resolvedArguments}".TrimEnd());
        }

        return (resolvedApplication, resolvedArguments);
    }

    /// <summary>
    /// Quotes a single command-line argument.
    /// </summary>
    protected static string QuoteArgument(string argument)
    {
        return $"\"{argument.Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
    }
}
