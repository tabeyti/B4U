# Revision Graph Tool

Revision Graph gives you a visual graph of file revisions and integration relationships so you can inspect history paths that are hard to reason about in list views.

## When To Use It

- Understand how revisions connect through integrations.
- Validate assumptions before merge/copy or rollback decisions.
- Jump from a revision node into changelist, diff, sync, or blame workflows.

## Open The Tool

- Open `Revision Graph` from the tool sidebar.
- Select a file in another tool, then open/refresh Revision Graph to load that context.
- Keep it docked near History, Change Details, and Merge & Copy for investigation workflows.

## What You See

| Area | Purpose |
|------|---------|
| Graph canvas | Revision nodes and relationship edges |
| Selection details | Metadata for the selected node or edge |
| Graph controls | Refresh, layout reset, max-revision bound, visibility controls |
| Node actions | Open changelist, diff previous, sync revision, blame revision, show in history |

## Common Tasks

### Load Graph For A File

1. Select a file context in Nav, Pending, or History.
2. Open or refresh Revision Graph.
3. Review nodes and integration edges for the selected file.

### Inspect A Revision In Detail

1. Select a node.
2. Open the related changelist or show the file in History.
3. Use diff/blame actions for deeper inspection.

### Focus On Related History

1. Select a node of interest.
2. Enable relation-focused visibility.
3. Review only connected nodes and edges around that selection.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Revision graph view with separate follow-up tools | Docked Revision Graph with direct action handoffs | Faster move from graph inspection to execution tools |
| Heavier context switching | In-app node actions to Change Details, Diff, Blame, and History | Better investigation loop |

## Tips

- Start with a reasonable max revision count, then increase only when needed.
- Use relation-focused mode to reduce visual noise in large histories.
- Pair Revision Graph with Change Details to verify integration assumptions.

## Limitations

- Graph readability degrades on very large or highly integrated histories.
- Load time depends on depot history size and server performance.
- This tool is file-history centric and does not replace full branch-policy analysis.

## Related Help

- [History Tool](history.md)
- [Change Details Tool](change-details.md)
- [Merge & Copy Tool](merge-copy.md)
