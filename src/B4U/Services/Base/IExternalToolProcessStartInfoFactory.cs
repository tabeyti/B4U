using System.Diagnostics;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Creates platform-specific process launch settings for external tools.
/// </summary>
public interface IExternalToolProcessStartInfoFactory
{
    /// <summary>
    /// Creates the process start information for an external tool launch.
    /// </summary>
    ProcessStartInfo CreateStartInfo(
        ExternalToolDefinition tool,
        string resolvedApplication,
        string resolvedArguments,
        string resolvedDirectory);
}
