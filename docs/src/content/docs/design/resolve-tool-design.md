# Resolve Tool Design

## Goal

Create a dockable `Resolve` workspace that handles one or more unresolved files from Pending changelists or the Opened Files grid. The workflow replaces the cramped Perforce batch/per-file split with a single batch-first tool that still supports per-file inspection and actions.

---

## Scope

**Included:**
- Dockable singleton `Resolve` tool
- Launch from Pending changelist context menu
- Launch from Opened Files row context menu
- Built-in resolve actions: Safe, Auto, Merge w/ markers, Accept Yours, Accept Theirs
- Read-only preview and diff actions
- Targeted refresh after resolve

**Deferred:**
- Stream-spec resolve
- Force re-resolve
- Inline merge editing

---

## UX

### Layout
- Header with launch source, queue summary, and skipped-file summary
- Sticky batch action bar for one-click resolve of all remaining items
- Left queue grouped by changelist and sorted by depot path
- Right detail pane for the selected file
- Command output panel for raw Perforce feedback

### Behavior
- Keep the tool open after actions
- Mark resolved rows in-session and advance focus to next unresolved item
- If nothing remains, show an empty success state

---

## Entry Points

| Source | Description |
|--------|-------------|
| Pending changelists | Context menu "Resolve..." when CL has unresolved files |
| Opened Files grid | Context menu "Resolve..." when selected rows are unresolved |

---

## Architecture

### Service Layer
- `IResolveService` - App-facing contract
- `ResolveService` - Orchestrates Perforce queries

### Perforce Layer
- `PerforceServiceExtensions.Resolve.cs` - Unresolved lookup, preview, apply

### Coordinator Flow
- `ResolveWorkflowService` owns cross-tool launch flow
- `ShowResolveToolForFilesAsync()` and `ShowResolveToolForChangesAsync()`

---

## External Merge Tool Integration

### Hybrid CLI Approach
- Batch auto-resolve operations use native API
- Interactive merge tool uses CLI-based `InteractiveResolveSession`
- Session manages p4 resolve process lifecycle, STDIN/STDOUT communication

### InteractiveResolveSession
- Spawns `p4 resolve <file>` process (no auto flags)
- Parses STDOUT for diff chunk info and prompts
- Provides methods to send dialog commands (e, m, ae, at, ay, s)
- Tracks session state machine

---

## Implementation Status

### Completed
- Resolve models and service contract
- Perforce resolve preview/apply extensions
- Pending-file unresolved state and metadata stamping
- Targeted pending-status refresh plumbing
- Dockable `ResolveToolViewModel` and `ResolveToolView`
- Context-menu entry points from Pending and Opened Files
- Hybrid CLI approach for external merge tool integration

### TODO
- Base vs Merged Result comparison (requires generating merged result first)
- Extension-based diff tool selection (like P4V)
