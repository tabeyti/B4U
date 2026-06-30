# External Tools

External tools let users register command-line programs or scripts and launch them from B4U with Perforce selection and connection context. The feature is modeled after P4V custom tools, with B4U-specific integration for context menus, the tools launcher, hot reload, P4V import, and submit override.

## Current Capabilities

- Create, edit, delete, enable, disable, and sort external tool definitions through settings.
- Launch enabled tools from the Tools menu/launcher when `AddToToolsMenu` is set.
- Add enabled tools to file and changelist context menus when `AddToContextMenu` and placement flags match the current context.
- Substitute selection variables and active connection variables before process launch.
- Quote selected paths that contain spaces when joining multi-file variables.
- Reload tool definitions when the settings file changes on disk.
- Import P4V custom tools from `.p4qt/customtools.xml`, with warnings for unsupported P4V variables.
- Configure one enabled external tool as the submit override.

## Tool Definition

External tool settings are stored in `ExternalToolSettings` and each tool is represented by `ExternalToolDefinition`.

Important fields:

| Field | Purpose |
|-------|---------|
| `Id` | Stable tool identifier. |
| `Name` | User-visible tool name. |
| `Description` | Optional description. |
| `Application` | Executable or script path. Variables are substituted before launch. |
| `Arguments` | Command-line arguments. Variables are substituted before launch. |
| `InitialDirectory` | Optional working directory. Variables are substituted before launch. |
| `AddToToolsMenu` | Shows the tool in the Tools menu and launcher surface. |
| `AddToContextMenu` | Allows the tool to appear in supported context menus. |
| `ContextMenuPlacement` | Placement flags for file/changelist contexts. |
| `RunInBackground` | Runs without a console window and captures stdout/stderr. |
| `CloseOnCompletion` | For visible terminal runs, closes the terminal when the tool exits. |
| `IconPath` / `IconKey` | Custom icon path or fallback icon key. |
| `SortOrder` | Ordering within menus. |
| `IsEnabled` | Disabled tools remain configured but are not offered or launched. |

## Variable Substitution

Selection variables use P4V-compatible `%` syntax:

| Variable | Description |
|----------|-------------|
| `%d` / `%D` | Selected depot files or folders. |
| `%f` / `%F` | Selected local/workspace files. |
| `%c` / `%C` | Selected changelist. |
| `%p` / `%P` | Selected pending changelist. |
| `%s` / `%S` | Selected submitted changelist. |
| `%u` | Selected user. |
| `%r` | Selected revision. B4U extension. |
| `%n` | Selected depot-file count. B4U extension. |
| `%%` | Literal `%`. |

Current context variables use `$` syntax:

| Variable | Description |
|----------|-------------|
| `$c` | Current client/workspace. |
| `$p` | Current Perforce port. |
| `$u` | Current Perforce user. |
| `$r` | Current client workspace root. |
| `$%` | Literal `%`. |
| `$$` | Literal `$`. |

Unsupported P4V variables are preserved during import but reported as warnings so users can revise those tools manually.

## Terminal Windows

External tools can run hidden or visible:

- `RunInBackground = true` launches the process without a console window and captures stdout/stderr for result handling.
- `RunInBackground = false` lets console tools show a terminal window.
- On Windows, `.ps1` tools are launched through `powershell.exe`; `.cmd` and `.bat` tools are launched through `cmd.exe`.
- When `CloseOnCompletion = false` on Windows, visible tools are launched through a persistent terminal shell so the window stays open after the command exits.

## Submit Override

Submit override replaces B4U's native submit flow for numbered changelists with a configured external tool. This is useful for teams that require validators, ticket checks, build gates, or custom submission wrappers.

When an override is configured:

1. The user submits a numbered pending changelist.
2. B4U skips the native submit confirmation and runs the configured external tool.
3. The tool receives changelist and connection context through normal variable substitution.
4. The tool is responsible for performing the real `p4 submit` if submission should happen.
5. B4U refreshes pending state after the tool completes.

The override is stored as `ExternalToolSettings.SubmitOverrideToolId` and must point to an enabled tool.

## Architecture

| Component | Responsibility |
|-----------|----------------|
| `ExternalToolSettings` | Persistent tool list and submit override ID. |
| `ExternalToolDefinition` | Per-tool configuration model. |
| `IExternalToolService` / `ExternalToolService` | Tool filtering, launch, substitution, P4V import, reload, and submit override execution. |
| `IExternalToolProcessStartInfoFactory` | Platform-specific process launch settings for external tool execution. |
| `ExternalToolsDialogViewModel` | Tool management UI. |
| `FileContextMenuService` and changelist menu builders | Offer context-aware external tool actions. |
| `SubmitWorkflowService` | Checks and invokes submit override before native submit. |

## TODO

- Add import/export for B4U-native tool definitions.
- Add better documentation for each `ExternalToolContext` placement flag.
- Consider output capture UI beyond notifications and Command Log entries.
- Revisit unsupported P4V variables when B4U adds first-class jobs, branch, label, and stream context variables.
