using System;
using B4U.Services.Base;

namespace B4U.Services.ExternalTools;

/// <summary>
/// Selects the process start-info factory for the current platform.
/// </summary>
public static class ExternalToolProcessStartInfoFactories
{
    /// <summary>
    /// Creates the process start-info factory for the current platform.
    /// </summary>
    public static IExternalToolProcessStartInfoFactory CreateCurrent()
    {
        return OperatingSystem.IsWindows()
            ? new WindowsExternalToolProcessStartInfoFactory()
            : new DefaultExternalToolProcessStartInfoFactory();
    }
}
