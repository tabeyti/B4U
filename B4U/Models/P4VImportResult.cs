using System.Collections.Generic;

namespace B4U.Models;

/// <summary>
/// Result of importing tool definitions from a P4V customtools.xml file.
/// </summary>
public class P4VImportResult
{
    /// <summary>
    /// Successfully imported tool definitions.
    /// </summary>
    public IReadOnlyList<ExternalToolDefinition> ImportedTools { get; init; } = [];

    /// <summary>
    /// Warning messages for tools that were partially imported or had issues.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>
    /// Error message if the import failed entirely.
    /// </summary>
    public string? ErrorMessage { get; init; }

    /// <summary>
    /// Whether the import was successful (at least partially).
    /// </summary>
    public bool Success => ErrorMessage == null;

    /// <summary>
    /// Creates a successful result with imported tools.
    /// </summary>
    public static P4VImportResult Succeeded(
        IReadOnlyList<ExternalToolDefinition> tools,
        IReadOnlyList<string>? warnings = null)
    {
        return new P4VImportResult
        {
            ImportedTools = tools,
            Warnings = warnings ?? []
        };
    }

    /// <summary>
    /// Creates a failed result with an error message.
    /// </summary>
    public static P4VImportResult Failed(string errorMessage)
    {
        return new P4VImportResult
        {
            ErrorMessage = errorMessage
        };
    }
}
