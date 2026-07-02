# Resolve Tool

Use Resolve to inspect and act on files that need conflict or integration resolution.

## What You See

- A docked resolve queue grouped by source/context.
- Empty states that distinguish no unresolved files from an all-resolved queue.
- Safe/auto, accept yours, accept theirs, and merge actions where applicable.
- Batch selection and per-item actions.
- Compare actions that route to Diff or external merge tooling.
- Output and diagnostics for unexpected resolve behavior.

## Common Tasks

- Open Resolve from Pending, Nav, sync/integrate workflows, or file context menus.
- Resolve a small set of selected files.
- Run a batch safe/auto resolve.
- Compare before accepting a decision.
- Continue to Diff or external merge tooling for complex conflicts.

## B4U vs P4V

P4V and P4 Merge remain the safer fallback for complex interactive merge editing. B4U covers the common docked queue, empty/all-resolved states, safe/auto resolve, yours/theirs decisions, batch selection, compare actions, diagnostics, and handoff to Diff or external merge tooling.

## Related Help

- [Diff Tool](diff.md)
- [Pending Tool](pending.md)

## TODO

- Document resolve action availability by resolve record type.
- Add screenshots for grouped queues, per-item actions, and batch safe/auto resolve.
- Clarify external merge fallback behavior after the merge-tool settings UI is finalized.
