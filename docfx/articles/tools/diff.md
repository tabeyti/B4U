# Diff Tool

**Host ViewModel:** `DiffToolViewModel`  
**Host View:** `DiffToolView.axaml`  
**Document ViewModel:** `DiffDocumentViewModel`  
**Document View:** `DiffDocumentView.axaml`  
**Icon:** `mdi-file-compare`  
**Singleton:** Yes

Side-by-side diff viewer with minimap, syntax highlighting, and selective line revert.

---

## Overview

The Diff tool is a singleton host that owns a nested `DocumentDock`. It keeps one live preview document for selection-driven diffs and supports additional closable diff documents for snapshot/explicit comparisons.

---

## Host Properties

| Property | Type | Description |
|----------|------|-------------|
| `DocumentDock` | `IDocumentDock` | Nested dock that hosts diff documents |
| `ActiveDocument` | `DiffDocumentViewModel?` | Currently active diff document |
| `NumberOfContextLines` | `int` | Context line count from the active/reference document |

---

## Document Properties

| Property | Type | Description |
|----------|------|-------------|
| `FileDiff` | `FileDiff` | Current diff data |
| `WordWrapEnabled` | `bool` | Toggle word wrap |
| `NumberOfContextLines` | `int` | Context lines around changes |
| `NumberOfContextLinesValue` | `string` | UI binding ("5", "20", "100", "Full") |
| `FontSize` | `int` | Editor font size |
| `CanRevertSelection` | `bool` | Whether revert is available |
| `DiffDisplayLabel` | `string` | Current file being diffed |
| `DiffDisplayTooltip` | `string` | Full comparison spec |

---

## Features

### Display
- Side-by-side diff with syntax highlighting (AvaloniaEdit + TextMate)
- Syntax highlighting survives detach/reattach cycles (TextMate reinstalled on visual tree attach)
- Minimap navigation with change markers
- Minimap comment indicators — blue accent markers appear on lines that have review comments, making commented regions visible when navigating large files
- Configurable context lines (5, 20, 100, Full)
- Word wrap toggle
- `Alt+Left` and `Alt+Right` navigate to the previous or next changed-line indicator while focus is inside a diff document, overriding the shell-level tool navigation shortcut for that scope
- Live preview document for selection-driven diffs
- Snapshot documents for side-by-side tabbed diff history
- Comment drawer using Ursa's `Drawer` control — slides in from the right, non-modal, light-dismissable, and resizable. Replaces the previous inline overlay panel. Hosted via a local `OverlayDialogHost` scoped to the diff content area.

### Diff Types
- **Change Details**: Diff between consecutive revisions
- **PendingFile**: Diff of opened file vs have revision
- **Shelved vs Workspace**: Diff of shelved content against the current workspace file
- **Shelved vs Have**: Diff of shelved content against the shelved file's base/have revision, including first-revision files
- **Shelved vs Head**: Diff of shelved content against depot `#head`
- **Latest Revision**: Diff of the current workspace file against depot `#head`
- **Explicit**: Diff between two arbitrary specs
- **External Diff Handoff**: When Settings -> Diff enables a configured external diff application, all diff requests attempt to launch externally first. If external diff is disabled or the request cannot be handed off, the built-in viewer is used instead.

### Caching
- Diffs cached by `file|change` key
- Cache invalidated when context lines change
- Refresh replays the original structured diff request for submitted, pending, shelved, workspace-spec, and explicit diff paths

### Revert Selection
- Available for non-diff2 diffs (opened files)
- Reverts selected lines/hunks to base revision
- Uses `DiffSelectionReverter` for edit planning

### Request Queuing
- Pending requests stored when tool not visible
- Processes the last request into the live preview document when the tool becomes active
- Shift+click preview is dispatched after TreeDataGrid selection/focus processing so the first Shift+click on a row previews immediately
- Diff activation re-adds the singleton tool through `DockFactory.ShowTool(...)` if its previous host dock was removed from the live layout.

### Document Hosting
- Explicit diff opens create new diff document tabs
- Re-opening the same snapshot diff reuses and focuses the existing document tab
- Live preview can be promoted to a snapshot tab via the document toolbar
- Nested document dock has global docking disabled so diff documents stay scoped to the Diff tool
- Snapshot tabs render from their stored `FileDiff` when their view activates, so inactive tabs created during batch-open still hydrate correctly when selected

---

## Document Interactions

| Interaction | Type | Description |
|-------------|------|-------------|
| `UpdateDiffEditorsInteraction` | `Interaction<int, bool>` | Update editors, scroll to line |
| `ToggleWordWrapInteraction` | `Interaction<bool, bool>` | Toggle word wrap in view |

---

## DiffRequest Types

```csharp
public enum DiffRequestType
{
    SubmittedChange,  // From Change Details tool
    PendingFile,      // From OpenedFilesGrid/ShelvedFilesGrid
    Explicit          // Direct left/right spec comparison
}
```

---

## Key Methods

| Method | Description |
|--------|-------------|
| `QueueDiffRequest(request)` | Queue or process a selection-driven preview request |
| `Update(diff, scrollToLine)` | Open an explicit diff in a new snapshot document |
| `OpenSnapshotFromDocumentAsync(document)` | Clone a live/active diff into a new closable tab |
| `Reset()` | Clear all snapshot documents and reset the live preview |

---

## Commands

| Command | Description |
|---------|-------------|
| `OpenSnapshotCommand` | Clone the current diff into a new document tab |
| `ToggleWordWrapCommand` | Toggle word wrap |
| `CopyDiffTextCommand` | Copy diff text to clipboard |
| `RefreshDiffCommand` | Reload current diff |

---

## Tool Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| <- | DiffCoordinatorService | Opens standard diff requests as snapshot tabs and routes Shift+click preview requests to the live preview document |
| -> | PerforceService | Fetches diff content |
| <- | Context Menus / Behaviors | Produce `DiffRequest` values that are routed through `IDiffCoordinatorService` |

---

## TODO / Planning

### Issues
1. We need to guard against external file updates to the diff on opened files and warn the user to refresh the diff, otherwise reverts could occur on an out of date view and have unexpected output.


#### Diff Dock Problem

The Diff tool uses an embedded `DockControl`, so that nested docking surface owns pointer hit-testing across the main content region. In practice that means the outer tool can only be targeted reliably from exposed chrome/border space, not from the center of the tool.
   1. Current workaround: dock against the tool chrome or the exposed outer edges.
   2. Low-risk UI workaround: leave a dedicated outer margin/drag strip around the embedded `DockControl` so the parent tool still exposes a real drop surface.
   3. Best product fix: replace the embedded `DockControl` with a plain tab/document host for diff snapshots. Nested Dock is the reason the outer tool stops advertising drop targets over the primary area.
   4. If full-surface outer docking and nested Dock must both exist, this likely needs a Dock package change so child `DockControl` hit-testing can yield or forward drag targeting to an ancestor dock.

#### Analysis: Dock Package Changes for Option 4

**Status**: Implemented locally in Dock package version `12.0.0.2`. B4U enables `ForwardDropToAncestorDock="True"` on the Diff tool's embedded `DockControl`.

**Root Cause**: The nested `DockControl` in `DiffToolView.axaml` handles all pointer events within its bounds via `PressedHandler`, `MovedHandler`, etc. Each `DockControl` has its own `DockControlState` that processes drag/drop independently.

**Proposed Solution**: Add a `ForwardDropToAncestorDock` property to `DockControl`.

**Required Changes in Dock.Avalonia**:

1. **New Property** (`DockControl.axaml.cs`):
   ```csharp
   public static readonly StyledProperty<bool> ForwardDropToAncestorDockProperty =
       AvaloniaProperty.Register<DockControl, bool>(nameof(ForwardDropToAncestorDock), false);
   
   /// <summary>
   /// When true, drags originating from an ancestor dock will target the ancestor's 
   /// drop areas even when the pointer is over this nested dock's content area.
   /// </summary>
   public bool ForwardDropToAncestorDock
   {
       get => GetValue(ForwardDropToAncestorDockProperty);
       set => SetValue(ForwardDropToAncestorDockProperty, value);
   }
   ```

2. **Pointer Event Forwarding**: Modify `PressedHandler`, `MovedHandler`, `ReleasedHandler` to check `ancestorDock.IsDraggingDock` and skip local processing when forwarding is enabled.

3. **Hit-Test Modification** (`DockHelpers.GetControl()`): Skip controls inside a forwarding nested dock when resolving drop targets for the ancestor.

4. **Alternative Approach**: Have nested `DockControl` auto-register as `IExternalDockSurface` with ancestor when `ForwardDropToAncestorDock=true`, using pass-through semantics.

**Usage in B4U** (once implemented):
```xml
<DockControl Layout="{Binding DocumentLayout}"
             ForwardDropToAncestorDock="True" />
```

**Edge Cases to Handle**:
- Drag starts inside nested dock -> should work normally
- Drag starts in ancestor, moves over nested dock -> should target ancestor
- Multiple nesting levels
- Mixed scenarios with `IsDockingEnabled=false`

**Complexity**: Medium-High. Requires careful testing of drag/drop state machine interactions.

### Refactors
- ~~Remove single click file diff preview as the default~~ **DONE** - Diffs are now explicit via double-click or context menu. Shift+click triggers preview mode for the live preview document. Batch diffs supported for multi-selection.

### Future Enhancements
- Ctrl+page-up/page-down to change/navigate open documents 
- ~~Batch diff requests (multiple files selected)~~ **DONE**
- ~~Ctrl+W should close the active diff (if in focus obviously).~~ **DONE**
- ~~External diff tool integration option~~ **DONE**

## Code Review Comment Anchors

Code-review comment markers are side-aware. A Swarm comment with `leftLine` maps to the old/deleted side of the unified diff, while a comment with `rightLine` maps to the new/added side. The gutter and minimap both use the same `CodeReviewLineAnchor` identity so deleted-line comments do not drift onto same-number right-side lines.
