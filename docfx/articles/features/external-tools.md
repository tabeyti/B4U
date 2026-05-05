# External Tools Feature

**Status**: Planned

## Overview

External Tools allows users to register and invoke external CLI programs/scripts that integrate with B4U, similar to P4V's "Custom Tools" feature but with enhanced flexibility.

---

## Goals

1. **Feature parity with P4V Custom Tools**: Support all definition fields P4V provides
2. **Single management dialog**: Unified UI for creating, editing, and deleting tools
3. **Hot-reload**: Tool definitions reload at runtime without app restart
4. **Flexible visibility**: Tools can appear in menus, context menus, or the right-hand launcher bar
5. **User-provided icons**: Support custom icons for tools
6. **Consistent configuration**: Use same settings location/style as other B4Uconfigs

---

## Data Model

### ExternalToolDefinition

```csharp
public class ExternalToolDefinition
{
    public string Id { get; set; }              // Unique identifier
    public string Name { get; set; }            // User-visible name
    public string Description { get; set; }     // Optional description
    public string Application { get; set; }     // Path to executable/script
    public string Arguments { get; set; }       // Command-line args (with variables)
    public string InitialDirectory { get; set; } // Working directory
    public bool AddToToolsMenu { get; set; }    // Show in Tools menu
    public bool AddToContextMenu { get; set; }  // Show in context menus
    public ExternalToolContext ContextMenuPlacement { get; set; }
    public bool RefreshAfterExecution { get; set; }
    public bool RunInBackground { get; set; }
    public bool PromptBeforeRun { get; set; }
    public bool CloseOnCompletion { get; set; }
    public string? IconPath { get; set; }       // Custom icon path
    public string IconKey { get; set; }         // MDI icon fallback
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; }
}
```

---

## Variable Substitution

| Variable | Description |
|----------|-------------|
| `%f` | Selected file(s) - depot path(s), space-separated |
| `%F` | Selected file(s) - local path(s), space-separated |
| `%d` | Selected directory (depot path) |
| `%D` | Selected directory (local path) |
| `%c` | Selected changelist number |
| `%u` | Current Perforce user |
| `%p` | Current Perforce port |
| `%w` | Current workspace/client name |
| `%r` | Selected file revision |
| `%n` | Number of selected items |

---

## Architecture

### Components

| Component | Purpose |
|-----------|---------|
| `IExternalToolService` | Service interface |
| `ExternalToolService` | Implementation |
| `ExternalToolSettings` | Configuration model |
| `ExternalToolsDialogViewModel` | Management dialog VM |
| `ExternalToolsDialogView` | Management dialog View |

### Integration Points

- **Tools Menu**: Top-level menu items
- **Right-Hand Tool Bar**: Sidebar launcher entries for tools with `AddToToolsMenu` enabled
- **FileContextMenuService**: Context menu items
- **IExternalToolService**: Execution coordination

### Sidebar Launcher Behavior

External tool definitions with `AddToToolsMenu = true` are also shown in the right-hand tool sidebar beneath the built-in dockable tools.

- they keep their assigned icon, using `IconPath` when a custom icon loads successfully and `IconKey` otherwise
- they launch as external processes only; they do not become dockable tools
- they do not appear in the MRU tool switcher overlay

---

## TODO / Planning

### Implementation Tasks

1. Create `ExternalToolDefinition` model
2. Create `ExternalToolSettings` configuration
3. Implement `IExternalToolService` and `ExternalToolService`
4. Create management dialog (CRUD for tools)
5. Integrate with Tools menu
6. Integrate with context menus
7. Implement variable substitution
8. Add refresh-after-execution support

### Future Enhancements
- ~~New Submit action override~~ **Implemented**
  - See [Submit Override](#submit-override) section below.
- New locations for external tools:
  - Changelist details header panel in the Pending tool
- Import/export our tool definitions

### Nice to haves
- Tool categories/groups
- Conditional visibility
- Output capture and display

---

## Submit Override

**Status**: Implemented

The Submit Override feature allows users to replace B4U's native submit workflow with an external tool. This is useful for gating submissions behind validation tools, custom pre-submit checks, or alternative submission pipelines.

### How It Works

When a submit override tool is configured:

1. User triggers submit on a changelist (via button, context menu, or keyboard shortcut)
2. B4U validates the changelist is numbered (not default)
3. Instead of showing the native submit confirmation dialog and running `p4 submit`, B4U invokes the configured external tool
4. The external tool receives the changelist number and connection context via variable substitution
5. The external tool is **fully responsible** for performing the actual submission
6. B4U refreshes the pending view after the tool completes

### Configuration

The submit override is configured via `ExternalToolSettings.SubmitOverrideToolId`, which references an existing external tool definition by ID.

```json
{
  "Tools": [
    {
      "Id": "my-submit-validator",
      "Name": "Submit with Validation",
      "Application": "C:\\tools\\validate-and-submit.exe",
      "Arguments": "--changelist %c --port $p --client $c --user $u",
      "IsEnabled": true
    }
  ],
  "SubmitOverrideToolId": "my-submit-validator"
}
```

### Available Variables

The submit override tool can use standard external tool variables:

| Variable | Description |
|----------|-------------|
| `%c` | Changelist number being submitted |
| `$p` | Current Perforce port |
| `$c` | Current workspace/client name |
| `$u` | Current Perforce user |

### Tool Requirements

The external tool should:

- Accept the changelist number and perform any validation/submission logic
- Return exit code 0 on success, non-zero on failure
- Handle the actual `p4 submit` command if submission is desired
- Output any errors to stderr for display in B4U notifications

### API

```csharp
// Check if override is configured
bool hasOverride = externalToolService.HasSubmitOverride;

// Get the configured tool
ExternalToolDefinition? tool = externalToolService.GetSubmitOverrideTool();

// Set or clear the override
externalToolService.SetSubmitOverrideTool("tool-id");  // Set
externalToolService.SetSubmitOverrideTool(null);       // Clear

// Execute (called internally by SubmitWorkflowService)
ExternalToolResult result = await externalToolService.ExecuteSubmitOverrideAsync(
    changelistNumber, context);
```

### Architecture

| Component | Role |
|-----------|------|
| `ExternalToolSettings.SubmitOverrideToolId` | Stores the ID of the override tool |
| `IExternalToolService.HasSubmitOverride` | Checks if an enabled override is configured |
| `IExternalToolService.GetSubmitOverrideTool()` | Returns the override tool definition |
| `IExternalToolService.SetSubmitOverrideTool()` | Sets or clears the override |
| `IExternalToolService.ExecuteSubmitOverrideAsync()` | Executes the override tool |
| `SubmitWorkflowService.SubmitPendingChangeAsync()` | Checks for override before native submit |
