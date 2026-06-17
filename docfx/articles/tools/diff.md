# Diff Tool

Diff is B4U's built-in file comparison tool. It supports workspace, submitted, shelved, and explicit revision comparisons, and can be used for review and selective revert workflows.

## When To Use It

- Compare workspace files against have/head revisions.
- Inspect submitted or shelved changes.
- Review changes from History, Pending, Change Details, or Code Review.

## Open The Tool

- Open `Diff` from the right-hand tool sidebar.
- Double-click or context-menu diff actions in other tools can open it.
- Some workflows open preview diffs automatically.

## What You See

| Area | Purpose |
|------|---------|
| Document tabs | Live preview and optional snapshot diff tabs |
| Comparison header | Explains the source and sides of the active comparison, such as workspace vs have, shelved vs have, or revision vs revision |
| Side-by-side editors | Old/new content with syntax coloring |
| Change navigation | Jump between change hunks |
| Diff toolbar | Refresh, wrap, copy, context-line, and snapshot actions |

Deleted-line backgrounds use a higher-contrast muted red so removal rows remain distinguishable while preserving text readability.

## Common Tasks

### Diff A Pending File Against Latest

1. Open Pending and select an opened file.
2. Choose `Diff Against Latest Revision`.
3. Review changes in the Diff tool.

### Compare Shelved Content

1. In Pending, select shelved files.
2. Choose a shelved diff action.
3. Inspect shelved vs workspace/have/head differences.

### Save A Snapshot Diff Tab

1. Open a diff preview.
2. Use the snapshot action in Diff.
3. Keep the comparison pinned while opening other diffs.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Separate diff windows | Docked Diff tool with tabs | Easier multi-diff workflow in one place |
| Revision/workspace comparisons | Same core compare scenarios | Integrated with B4U tool routing |
| External diff integration | Optional external handoff | Built-in fallback stays available |

## Tips

- Use snapshot tabs when comparing multiple files from one changelist.
- Refresh before selective revert if files may have changed externally.
- Use keyboard change navigation in large diffs.

## Limitations

- Selective revert is not available for every diff type.
- Very large or binary files may have limited in-app readability.
- Nested docking interactions can vary depending on your layout and drag target.

## Related Help

- [Pending Tool](pending.md)
- [Code Review Tool](code-review.md)
- [Resolve Tool](resolve.md)
