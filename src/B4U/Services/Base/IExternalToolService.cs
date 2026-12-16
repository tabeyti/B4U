using B4U.Models;
using System;
using System.Collections.Generic;
using System.Reactive;
using System.Threading.Tasks;
using SystemUnit = System.Reactive.Unit;

namespace B4U.Services.Base;

/// <summary>
/// Service for managing and executing external tool definitions.
/// </summary>
public interface IExternalToolService
{
    /// <summary>
    /// All registered tool definitions.
    /// </summary>
    IReadOnlyList<ExternalToolDefinition> Tools { get; }

    /// <summary>
    /// Raised when tool definitions change (add/edit/delete/reload).
    /// </summary>
    IObservable<SystemUnit> ToolsChanged { get; }

    /// <summary>
    /// Gets tools applicable to a specific context menu location.
    /// </summary>
    IReadOnlyList<ExternalToolDefinition> GetToolsForContext(ExternalToolContext context);

    /// <summary>
    /// Gets tools that should appear in the main Tools menu.
    /// </summary>
    IReadOnlyList<ExternalToolDefinition> GetToolsMenuItems();

    /// <summary>
    /// Executes a tool with the given context.
    /// </summary>
    Task<ExternalToolResult> ExecuteAsync(
        ExternalToolDefinition tool,
        ExternalToolExecutionContext context);

    /// <summary>
    /// Adds a new tool definition.
    /// </summary>
    void AddTool(ExternalToolDefinition tool);

    /// <summary>
    /// Updates an existing tool definition.
    /// </summary>
    void UpdateTool(ExternalToolDefinition tool);

    /// <summary>
    /// Removes a tool definition by ID.
    /// </summary>
    void RemoveTool(string toolId);

    /// <summary>
    /// Reloads tool definitions from disk.
    /// </summary>
    void ReloadFromDisk();

    /// <summary>
    /// Saves current tool definitions to disk.
    /// </summary>
    void SaveToDisk();

    /// <summary>
    /// Substitutes variables in a string using the provided context.
    /// Useful for previewing resolved arguments.
    /// </summary>
    string SubstituteVariables(string input, ExternalToolExecutionContext context);

    /// <summary>
    /// Imports tool definitions from a P4V customtools.xml file.
    /// </summary>
    /// <param name="filePath">Path to the P4V customtools.xml file.</param>
    /// <returns>Result containing imported tools and any warnings.</returns>
    P4VImportResult ImportFromP4V(string filePath);

    /// <summary>
    /// Gets the default P4V custom tools file path for the current platform.
    /// On Windows: %USERPROFILE%\.p4qt\customtools.xml
    /// </summary>
    string? GetDefaultP4VCustomToolsPath();

    /// <summary>
    /// Gets whether a submit override tool is configured.
    /// </summary>
    bool HasSubmitOverride { get; }

    /// <summary>
    /// Gets how the configured submit override participates in submit.
    /// </summary>
    ExternalToolOverrideBehavior SubmitOverrideBehavior { get; }

    /// <summary>
    /// Gets the configured submit override tool, or null if none is configured.
    /// </summary>
    ExternalToolDefinition? GetSubmitOverrideTool();

    /// <summary>
    /// Sets the submit override tool by ID. Pass null to clear the override.
    /// </summary>
    void SetSubmitOverrideTool(string? toolId);

    /// <summary>
    /// Sets how the configured submit override participates in submit.
    /// </summary>
    void SetSubmitOverrideBehavior(ExternalToolOverrideBehavior behavior);

    /// <summary>
    /// Executes the submit override tool for the given changelist.
    /// The tool is responsible for performing the actual submission.
    /// </summary>
    /// <param name="changelistNumber">The changelist number to submit.</param>
    /// <param name="context">Execution context with connection info.</param>
    /// <returns>Result indicating whether the external tool succeeded.</returns>
    Task<ExternalToolResult> ExecuteSubmitOverrideAsync(
        string changelistNumber,
        ExternalToolExecutionContext context);
}
