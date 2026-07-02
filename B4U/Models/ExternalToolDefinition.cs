using System;
using System.Text.Json.Serialization;
using B4U.Common;

namespace B4U.Models;

/// <summary>
/// Defines where an external tool should appear in context menus.
/// </summary>
[Flags]
public enum ExternalToolContext
{
    /// <summary>Tool does not appear in any context menu.</summary>
    None = 0,

    /// <summary>Opened files grid in Pending view.</summary>
    OpenedFiles = 1 << 0,

    /// <summary>Shelved files grid in Pending view.</summary>
    ShelvedFiles = 1 << 1,

    /// <summary>Pending changelist item in Pending view.</summary>
    PendingChangelist = 1 << 2,

    /// <summary>Navigator/Depot tree items.</summary>
    DepotTree = 1 << 3,

    /// <summary>History grid items.</summary>
    HistoryGrid = 1 << 4,

    /// <summary>Submitted changelist details.</summary>
    SubmittedChange = 1 << 5,

    /// <summary>Tool appears in all applicable context menus.</summary>
    All = OpenedFiles | ShelvedFiles | PendingChangelist | DepotTree | HistoryGrid | SubmittedChange
}

/// <summary>
/// Defines how an external tool override participates in a native B4U workflow.
/// </summary>
public enum ExternalToolOverrideBehavior
{
    /// <summary>
    /// The external tool replaces the native B4U operation entirely.
    /// </summary>
    ReplaceNativeOperation,

    /// <summary>
    /// The external tool runs first; B4U continues with the native operation only when the tool exits successfully.
    /// </summary>
    RunThenContinueOnSuccess
}

/// <summary>
/// Represents a user-defined external tool that can be invoked from B4U.
/// Supports variable substitution in arguments and working directory.
/// </summary>
public class ExternalToolDefinition
{
    /// <summary>
    /// Unique identifier for this tool.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// User-visible name for the tool.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description of what the tool does.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Path to the executable or script to run.
    /// </summary>
    public string Application { get; set; } = string.Empty;

    /// <summary>
    /// Command-line arguments. Supports P4V-compatible variable substitution:
    /// Selection variables (%): %d/%D = depot files, %f/%F = local files,
    /// %c/%C = changelists, %p/%P = pending CLs, %s/%S = submitted CLs, %u = user,
    /// %r = revision (B4U extension), %% = literal %.
    /// Context variables ($): $c = client, $p = port, $u = user, $r = client root,
    /// $% = literal %, $$ = literal $.
    /// </summary>
    public string Arguments { get; set; } = string.Empty;

    /// <summary>
    /// Initial/working directory for the process. Supports variable substitution.
    /// </summary>
    public string InitialDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Whether to add this tool to the main Tools menu.
    /// </summary>
    public bool AddToToolsMenu { get; set; } = true;

    /// <summary>
    /// Whether to add this tool to applicable context menus.
    /// </summary>
    public bool AddToContextMenu { get; set; } = false;

    /// <summary>
    /// Specifies which context menus this tool should appear in.
    /// Only used when AddToContextMenu is true.
    /// </summary>
    public ExternalToolContext ContextMenuPlacement { get; set; } = ExternalToolContext.None;

    /// <summary>
    /// Whether to refresh B4U state (pending changes, etc.) after tool execution.
    /// </summary>
    public bool RefreshAfterExecution { get; set; } = false;

    /// <summary>
    /// Whether to run the process without showing a console window.
    /// </summary>
    public bool RunInBackground { get; set; } = true;

    /// <summary>
    /// Whether to prompt the user for confirmation before running.
    /// </summary>
    public bool PromptBeforeRun { get; set; } = false;

    /// <summary>
    /// Whether to automatically close the console window after completion.
    /// Only applies when RunInBackground is false.
    /// </summary>
    public bool CloseOnCompletion { get; set; } = true;

    /// <summary>
    /// Path to a custom icon file (PNG, ICO, etc.). Optional.
    /// </summary>
    public string? IconPath { get; set; }

    /// <summary>
    /// Material Design icon key to use when IconPath is not set (e.g., "mdi-console").
    /// </summary>
    public string IconKey { get; set; } = AppIconKeys.EntityConsole;

    /// <summary>
    /// Display order in menus. Lower values appear first.
    /// </summary>
    public int SortOrder { get; set; } = 0;

    /// <summary>
    /// Whether this tool is enabled. Disabled tools don't appear in menus.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Creates a deep copy of this tool definition.
    /// </summary>
    public ExternalToolDefinition Clone()
    {
        return new ExternalToolDefinition
        {
            Id = Id,
            Name = Name,
            Description = Description,
            Application = Application,
            Arguments = Arguments,
            InitialDirectory = InitialDirectory,
            AddToToolsMenu = AddToToolsMenu,
            AddToContextMenu = AddToContextMenu,
            ContextMenuPlacement = ContextMenuPlacement,
            RefreshAfterExecution = RefreshAfterExecution,
            RunInBackground = RunInBackground,
            PromptBeforeRun = PromptBeforeRun,
            CloseOnCompletion = CloseOnCompletion,
            IconPath = IconPath,
            IconKey = IconKey,
            SortOrder = SortOrder,
            IsEnabled = IsEnabled
        };
    }
}
