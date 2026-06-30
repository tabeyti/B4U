using System;
using System.IO;
using B4U.Models;

namespace B4U.Services.ExternalTools;

/// <summary>
/// Windows process start-info factory for external tools.
/// </summary>
public sealed class WindowsExternalToolProcessStartInfoFactory : ExternalToolProcessStartInfoFactoryBase
{
    /// <inheritdoc />
    protected override (string FileName, string Arguments) ResolveLaunchTarget(
        ExternalToolDefinition tool,
        string resolvedApplication,
        string resolvedArguments)
    {
        string extension = Path.GetExtension(resolvedApplication);
        if (extension.Equals(".ps1", StringComparison.OrdinalIgnoreCase))
        {
            string noExit = tool.RunInBackground || tool.CloseOnCompletion ? string.Empty : "-NoExit ";
            return ("powershell.exe", $"{noExit}-NoLogo -NoProfile -ExecutionPolicy Bypass -File {QuoteArgument(resolvedApplication)} {resolvedArguments}".TrimEnd());
        }

        if (extension.Equals(".cmd", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".bat", StringComparison.OrdinalIgnoreCase))
        {
            string mode = tool.RunInBackground || tool.CloseOnCompletion ? "/c" : "/k";
            return ("cmd.exe", $"{mode} {QuoteCommandForCmd(resolvedApplication, resolvedArguments)}");
        }

        if (!tool.RunInBackground && !tool.CloseOnCompletion)
        {
            return ("cmd.exe", $"/k {QuoteCommandForCmd(resolvedApplication, resolvedArguments)}");
        }

        return (resolvedApplication, resolvedArguments);
    }

    private static string QuoteCommandForCmd(string application, string arguments)
    {
        string quotedApplication = $"\"{application.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        return string.IsNullOrWhiteSpace(arguments)
            ? $"\"{quotedApplication}\""
            : $"\"{quotedApplication} {arguments}\"";
    }
}
