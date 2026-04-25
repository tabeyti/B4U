# Revert Selected Lines Design

## Summary

Add GitExtensions-style "Revert selection" to DiffView for Perforce workspaces. Users select one or more lines in the diff, right-click, choose Revert Selection. The feature patches the local file to restore selected lines back to the base (have) revision.

---

## Goals

- Restore only the selected changes, not the entire hunk
- Preserve unrelated changes in the file
- Robust to multiple hunks and partial-hunk selections
- UX parity with GitExtensions commit window behavior

---

## Non-Goals (initial)

- Multi-file selection reversion
- Arbitrary patch application outside opened files context
- Binary files or files with Perforce keyword expansions

---

## UX Specification

### Context
DiffView displaying `p4 diff -duN -dl` output for an opened file.

### Interaction
1. User selects lines in the diff surface (AvaloniaEdit)
2. Right-click â†’ context menu â†’ "Revert Selection"
3. On success: toast notification and DiffView refreshes
4. On failure: error notification with diagnostics

### Gating
Command visible/enabled only when:
- Diff was initiated from Pending/Opened files grid
- `AppState.ActiveOpenInEditorFileRecord` is populated
- Diff is text (not binary)

---

## Data Flow

1. Selection capture from `TextEditor` document line numbers
2. Map selected lines to Old/New line spans using diff line mapper
3. Resolve client file path via `AppState.ActiveOpenInEditorFileRecord.ClientFile`
4. Fetch base content via `PerforceService.PrintAsync("<depotFile>#<haveRev>")`
5. Compute edit operations to make current match base for selected regions
6. Apply edits to local file, preserving line endings and encoding
7. Refresh DiffView

---

## Key Components

### DiffView Changes
- Add context menu with "Revert Selection" bound to `RevertSelectionCommand`
- Capture selection as `(startDocLine, endDocLine)`

### DiffViewModel Changes
- `CanRevertSelection` property derived from `AppState.ActiveOpenInEditorFileRecord`
- `RevertSelectionCommand(startDocLine, endDocLine)`

### New: DiffSelectionReverter Service
- Parse `FileDiff.Text` into per-line mapping
- Compute replacement segments for selected regions
- Apply edits from bottom to top to preserve indices

---

## Implementation Status

**Status**: Implemented - line-mapping fixes applied

### Implemented Components

1. **Plumbing and gating**: `DiffDocumentView` context menu routes the selected
   editor document line range to `DiffDocumentViewModel.RunRevertSelectionAsync`.
2. **Mapping + Reverter**: `DiffLineMapper` maps unified-diff document lines to
   old/new file lines; `DiffSelectionReverter` plans current-file edits and applies
   them bottom-to-top.
3. **Base fetch policy**: Base content is fetched only when the selected diff lines
   include `-` lines. Pure `+` selections can be reverted by deleting current lines
   without requiring a have revision, which keeps added-file and added-line cases
   working. Base content must be fetched with `p4 print -q`; non-quiet `p4 print`
   includes a depot header line that shifts every old-line lookup by one.
4. **Displayed text parity**: Selection planning uses the same diff text rendered in
   the editor. For normal `p4 diff` output this means `TextWithoutFileHeaders`, so
   hidden `---`/`+++` headers cannot shift selection line numbers.
5. **Tests**: `DiffSelectionReverterTests` covers hidden-header offsets, pure
   additions, 1-based base-line restoration, and repeated deleted blank lines.
6. **File write preservation**: The local file read path detects BOM-based encodings
   and writes with the same encoding while retaining the file's existing EOL style.
7. **Caret/right-click behavior**: Right-click moves the AvaloniaEdit caret before
   opening the context menu. Empty-selection reverts target exactly the caret line;
   explicit text selections target exactly the selected document-line range.
8. **Stale diff guard**: Before writing, live pending-file reverts compare the
   displayed planning diff with a fresh `p4 diff`. If they differ, the revert is
   blocked and the user is warned to refresh the diff.

### Important Edge Cases

- Diff hunk line numbers are 1-based; arrays are 0-based. The reverter must subtract
  one only at the final array access.
- Identical removed lines, especially blank lines, must be restored by mapped old-line
  number rather than by matching text.
- Context lines inside a selected range are ignored for editing and split independent
  changed runs, so selecting a larger visible range does not merge unrelated edits.
- Reverting only a selected or caret-targeted `-` line is literal and inserts the
  base line back into the current file. To revert a replacement-style change
  without creating an additional line, select the adjacent `-` and `+` lines
  together.
- `diff2` snapshots remain non-revertable; selection revert is intended for live
  pending/workspace diffs.

### Diagnostics

Each revert attempt writes a `RevertSelection diagnostics <id>` entry to the Serilog
log. The toast includes the same debug id after the attempt completes or fails.
Diagnostics include:

- input and final diff document selection ranges
- whether empty-selection caret mode or explicit selection mode was used
- mapped diff rows around the selection (`doc`, old line, new line, marker, text)
- Perforce `fstat` metadata used for base/current file resolution
- planned current-file edit ranges and replacement lines
- current-file before/after line windows around each edit
- refreshed diff summary after write, when available
