# Resolve Tool

Resolve is the conflict-resolution tool for files that need merge decisions. Use it to process one file or many files and choose safe/auto/manual resolve outcomes.

## When To Use It

- Resolve files after sync, merge, or integrate operations.
- Run batch resolve actions on multiple files.
- Compare yours/theirs/base before applying a resolve choice.

## Open The Tool

- Open `Resolve` from the right-hand tool sidebar.
- Open directly from Pending when unresolved files are detected.
- Start from selected opened files when resolve actions are available.

## What You See

| Area | Purpose |
|------|---------|
| Resolve queue grid | Files that still need resolve decisions |
| Action controls | Safe/auto/merge/yours/theirs resolve operations |
| Compare controls | Launch side-by-side comparisons before deciding |
| Output panel | Command output and diagnostics for the current action |

## Common Tasks

### Resolve A Small Set Of Files

1. Open Resolve from Pending or toolbar.
2. Select one or more files.
3. Apply a resolve action and verify results.

### Run Batch Resolve

1. Load unresolved files into the queue.
2. Choose a batch resolve mode (for example safe or auto).
3. Review remaining unresolved count and follow up manually.

### Compare Before Accepting

1. Select a file in the queue.
2. Run compare actions (yours/theirs/base combinations).
3. Choose the appropriate resolve action.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Resolve workflows/dialogs | Dedicated docked Resolve tool | Keeps queue and actions visible in one place |
| Compare-then-resolve flow | Built-in compare actions + optional external tool | Faster pre-decision inspection |
| Batch conflict handling | Multi-select batch actions | Good fit for larger change sets |

## Tips

- Start with safe/auto modes, then handle remaining files manually.
- Review command output when a file does not resolve as expected.
- Refresh Pending after major resolve operations.
- When the queue is emptied by resolve actions, the tool returns to the default "Nothing to resolve" empty state.

## Limitations

- Advanced three-way merge editing is limited.
- Some compare or merge scenarios depend on external diff/merge configuration.
- Resolve behavior is constrained by Perforce file type and integration history.

## Related Help

- [Pending Tool](pending.md)
- [Diff Tool](diff.md)
- [Resolving Conflicts Workflow](../workflows/resolve-conflicts.md)
