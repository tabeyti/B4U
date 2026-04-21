# Change Undo

**Status:** Implemented

## Overview

B4U supports save-only undo for submitted changelists from History changelist context menus
and per-file revision undo from file history rows.
The feature intentionally avoids P4V's nested warning and preview dialogs: one dialog owns the
source summary, target pending changelist selector, preview trigger, preview grid, and final
`Save Undo` action.

File undo reuses the submitted changelist dialog and adds source-scope options that match the
single-file P4V flow: undo only the selected revision, undo an inclusive revision range, or undo
from the selected revision through head.

## User Flow

1. Open a History changelist grid.
2. Right-click one submitted changelist and choose `Undo Changes...`.
3. Pick the pending changelist target, creating one through the shared pending changelist picker
   if needed.
4. Review the preview grid. Small submitted changelists preview automatically; large submitted
   changelists show the dialog immediately and let the user preview on demand.
5. Click `Save Undo` to run `p4 undo` and open reverse changes in the selected pending changelist.

B4U does not submit the undo changelist automatically. Submission remains the existing submit flow.

For one file revision:

1. Open History for a file.
2. Right-click one file revision row and choose `Undo Changes...`.
3. Pick the pending changelist target.
4. Choose one file undo mode:
   - selected revision only: keeps later revisions
   - revision range: keeps revisions after the range
   - selected revision through head: removes all later submitted changes for that file
5. Preview and click `Save Undo`.

## Architecture

| Component | Responsibility |
|-----------|----------------|
| `ChangelistContextMenuService` | Adds `Undo Changes...` for single selected History changelist rows |
| `CommandRelayManager` | Opens the dialog, queues apply work in `ProgressQueueViewModel`, refreshes affected tools |
| `HistoryToolViewModel` | Adds `Undo Changes...` for one selected file history revision row |
| `ChangeUndoDialogViewModel` | Loads target changelists, manages changelist or file source options, previews undo results, returns `ChangeUndoRequest` |
| `DialogService` | Creates and shows `ChangeUndoDialogView` through the Ursa custom-dialog path |
| `PerforceServiceExtensions.Undo` | Wraps `p4 undo -n <source>` and `p4 undo [-c change] <source>` |

The dialog follows the same broad pattern as `ReconcileDialogViewModel`: a passive XAML view,
source-generator properties/commands, `PendingChangelistSelectorViewModel`, `FlatFileGridControl`,
and relay-owned apply work.

## Perforce Commands

Preview:

```text
p4 undo -n @<submitted-change>
```

Preview one file revision:

```text
p4 undo -n //<depot>/<file>#<rev>,#<rev>
```

Preview a file revision range:

```text
p4 undo -n //<depot>/<file>#<start-rev>,#<end-rev>
```

Preview selected revision through head:

```text
p4 undo -n //<depot>/<file>#<rev>,#head
```

Apply to default pending changelist:

```text
p4 undo @<submitted-change>
```

Apply to numbered pending changelist:

```text
p4 undo -c <pending-change> @<submitted-change>
```

File-scoped apply uses the same `-c <pending-change>` target option with the file revision spec.

`PerforceServiceExtensions.Undo` parses native JSON-style records and standard command text such as
`opened for integrate` and `undid` lines. Errors and warnings are returned as structured
`PerforceIssue` values and surfaced by the relay.

## Refresh Behavior

After a successful apply, `CommandRelayManager`:

- refreshes opened files and pending list state for the target changelist via `RefreshPlan`
- refreshes navigator statuses for previewed depot files when available; file-scoped undo refreshes
  the selected depot file even when preview output is empty
- invalidates diffs for those depot files
- shows a success notification naming the target changelist

## Testing

Automated coverage includes:

- undo output parsing for text records, JSON records, and error messages
- undo dialog text-filter matching and file revision spec formatting
- history changelist undo availability policy

Run focused validation with:

```powershell
dotnet test B4U.Tests\B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts= --filter "FullyQualifiedName~ChangeUndo|FullyQualifiedName~PerforceUndo|FullyQualifiedName~ChangelistContextMenu"
```
