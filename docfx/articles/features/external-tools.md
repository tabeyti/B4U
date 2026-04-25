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
- **CommandRelayManager**: Execution coordination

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
- New Submit action ovverride
  - This is effectively replacing the submission flow and UI elements with an external tool call. The idea is that users have the option for overriding this if they wanted to gate submission behind, let's say, a validation tool, leaving it in the hands of that tool to manage the submission. My first instinct is to say we should add a secondary option, to only gate on the submission we will actually do ourselves based on tool result, but that opens a whole can of worms. The first should be MVP, that way we offload responsibility for the submission to the user's tool.
- New locations for external tools:
  - Changelist details header panel in the Pending tool
- Import/export our tool definitions

### Nice to haves
- Tool categories/groups
- Conditional visibility
- Output capture and display
