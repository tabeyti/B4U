using System;
using System.Collections.Generic;

namespace B4U.Models;

/// <summary>
/// Provides runtime context for external tool variable substitution.
/// </summary>
public class ExternalToolExecutionContext
{
    /// <summary>
    /// Selected depot file paths.
    /// </summary>
    public IReadOnlyList<string> DepotFiles { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Selected local file paths.
    /// </summary>
    public IReadOnlyList<string> LocalFiles { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Selected depot directory path.
    /// </summary>
    public string? DepotDirectory { get; init; }

    /// <summary>
    /// Selected local directory path.
    /// </summary>
    public string? LocalDirectory { get; init; }

    /// <summary>
    /// Selected changelist number.
    /// </summary>
    public string? ChangelistNumber { get; init; }

    /// <summary>
    /// Selected file revision.
    /// </summary>
    public string? Revision { get; init; }

    /// <summary>
    /// Current Perforce user.
    /// </summary>
    public string? User { get; init; }

    /// <summary>
    /// Current Perforce server port.
    /// </summary>
    public string? Port { get; init; }

    /// <summary>
    /// Current workspace/client name.
    /// </summary>
    public string? Client { get; init; }

    /// <summary>
    /// Creates an empty context.
    /// </summary>
    public static ExternalToolExecutionContext Empty => new();
}

/// <summary>
/// Result of an external tool execution.
/// </summary>
public class ExternalToolResult
{
    /// <summary>
    /// Whether the tool executed successfully (exit code 0).
    /// </summary>
    public bool Success { get; init; }

    /// <summary>
    /// Process exit code.
    /// </summary>
    public int ExitCode { get; init; }

    /// <summary>
    /// Standard output from the process.
    /// </summary>
    public string? StandardOutput { get; init; }

    /// <summary>
    /// Standard error from the process.
    /// </summary>
    public string? StandardError { get; init; }

    /// <summary>
    /// Error message if execution failed before process started.
    /// </summary>
    public string? ErrorMessage { get; init; }

    /// <summary>
    /// Creates a successful result.
    /// </summary>
    public static ExternalToolResult Succeeded(int exitCode = 0, string? stdout = null, string? stderr = null)
    {
        return new ExternalToolResult
        {
            Success = exitCode == 0,
            ExitCode = exitCode,
            StandardOutput = stdout,
            StandardError = stderr
        };
    }

    /// <summary>
    /// Creates a failed result.
    /// </summary>
    public static ExternalToolResult Failed(string errorMessage, int exitCode = -1)
    {
        return new ExternalToolResult
        {
            Success = false,
            ExitCode = exitCode,
            ErrorMessage = errorMessage
        };
    }
}
