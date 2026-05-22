# Blame Tool

Blame shows Perforce annotate data for a file revision inside B4U so you can see who last touched each line and jump directly into related changelists.

## When To Use It

- Investigate who changed a specific line.
- Trace a bug or behavior back to a changelist.
- Review ownership before editing risky code.

## Open The Tool

- Open `Blame` from the tool sidebar.
- Use file context menus in tools like Nav, Pending, History, or Change Details.
- Blame opens as a live preview by default, and you can create snapshot tabs when you want to keep multiple blame documents open.

## What You See

| Area | Purpose |
|------|---------|
| Document tabs | Live preview plus optional snapshot blame documents |
| Editor pane | Read-only, syntax-highlighted source text |
| Annotation gutter | Changelist/user attribution grouped by adjacent lines |
| Toolbar | Refresh, navigation between groups, wrap/font controls, snapshot actions |

## Common Tasks

### Find Who Changed A Line

1. Open a file in Blame.
2. Click the target line in the editor.
3. Read attribution from the annotation gutter and tooltip.

### Open The Related Changelist

1. Select a line with relevant attribution.
2. Use the annotation action to open the changelist.
3. Continue investigation in [Change Details](change-details.md).

### Keep Multiple Blame Views Open

1. Open a blame view from one file.
2. Create a snapshot tab.
3. Open another file and compare attribution across tabs.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Time-lapse/annotate views | Dedicated Blame tool with docked documents | Easier cross-tool workflow with Diff and Change Details |
| Single-view investigate flow | Preview + snapshot tabs | Keep multiple files open without separate windows |
| Limited shell integration | Deep tool handoff | Faster navigation to changelists and related tools |

## Tips

- Use blame on an exact revision when investigating historical behavior.
- Use snapshot tabs for side-by-side ownership comparisons.
- If annotate options are noisy, adjust trace/whitespace options in the tool before reloading.

## Limitations

- Blame is file-oriented and does not replace changelist-level review.
- Very large files or long integration history can take longer to load.
- Some shelved-content attribution scenarios are limited by Perforce annotate behavior.

## Related Help

- [Diff Tool](diff.md)
- [Change Details Tool](change-details.md)
- [History Tool](history.md)
