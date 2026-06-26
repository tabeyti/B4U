# External Tools Design Document

## Overview

External Tools allows users to register and invoke external CLI programs/scripts that integrate with B4U, similar to P4V's "Custom Tools" feature but with enhanced flexibility.

---

## Goals

1. **Feature parity with P4V Custom Tools**
2. **Single management dialog** for CRUD operations
3. **Hot-reload** without app restart
4. **Flexible visibility** in menus and context menus
5. **User-provided icons**
6. **Consistent configuration** with other B4Usettings

---

## Data Model

### ExternalToolDefinition

```csharp
public class ExternalToolDefinition
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public string Application { get; set; }
    public string Arguments { get; set; }
    public string InitialDirectory { get; set; }
    public bool AddToToolsMenu { get; set; }
    public bool AddToContextMenu { get; set; }
    public ExternalToolContext ContextMenuPlacement { get; set; }
    public bool RefreshAfterExecution { get; set; }
    public bool RunInBackground { get; set; }
    public string? IconPath { get; set; }
    public string IconKey { get; set; }
    public bool IsEnabled { get; set; }
}
```

---

## Variable Substitution

| Variable | Description |
|----------|-------------|
| `%f`, `%F` | Selected file(s) - depot/local paths |
| `%d`, `%D` | Selected directory - depot/local |
| `%c` | Selected changelist number |
| `%u` | Current Perforce user |
| `%p` | Current Perforce port |
| `%w` | Current workspace/client name |
| `%r` | Selected file revision |
| `%%` | Literal % character |

---

## Architecture

### Components
- `IExternalToolService` / `ExternalToolService` - Service layer
- `ExternalToolSettings` - Configuration model
- `ExternalToolsDialogViewModel` / `ExternalToolsDialogView` - Management UI

### Integration Points
- Tools menu (dynamic items)
- Context menus via `FileContextMenuService`
- `IExternalToolService` for process execution and refresh-after-execution coordination

---

## P4V Import

Supports importing tool definitions from P4V's `customtools.xml`:
- Default location: `%USERPROFILE%\.p4qt\customtools.xml`
- Automatic variable syntax conversion
- Warnings for unsupported P4V variables

---

## Implementation Status

### Completed
- File chooser dialogs for application/directory selection
- Custom icon file support with Material icon fallback
- Icons displayed in context menus
- Hot-reload via FileSystemWatcher
- Variable substitution
- Context menu integration (OpenedFiles, ShelvedFiles, DepotTree, SubmittedChange)
- P4V custom tools import

### Known Limitations
- "Prompt before run" option not yet implemented
- History/Pending changelist context menus not yet integrated

## TODO
- Action short-circuiting for workflow replacement (e.g., replace Submit)
- Fix custom SVG icon display in context menus
