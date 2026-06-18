# Time-lapse

The Time-lapse tool is a line-level history view for a selected file. It combines a revision rail, annotated source content, and selected revision metadata in one dockable surface.

## What It Shows

- Revision history for the active file.
- Annotated file content loaded once for the active file.
- Syntax-highlighted source rendering through the shared AvaloniaEdit editor surface.
- Per-line origin change, user, and age coloring.
- Adjustable start/end colors for the aging gradient.
- Selected revision metadata, hiding empty fields: author, submitted date, changelist, workspace, action, file type, file size, and markdown-rendered description.

## Actions

- Refresh the active file history.
- Open the selected changelist.
- Diff the selected revision against the previous revision.
- Open Blame for the selected revision.
- Copy the selected revision spec.

## Notes

The first implementation uses a single-revision mode and keeps revision selection in memory after the initial file load. Lifetime margin, exact historical line visibility, two-revision diff selection, and persisted aging color preferences are tracked in the planning document at `docfx/articles/planning/time-lapse-tool.md`.
