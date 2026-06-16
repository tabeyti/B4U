# Change Details Tool

Change Details shows a submitted changelist as a document: metadata, description, file list, and file-level actions that route into other tools.

## When To Use It

- Inspect what was submitted in a changelist.
- Open diffs for files inside a submitted change.
- Jump from a changelist to user, workspace, history, or review context.

## Open The Tool

- Open `Change Details` from the tool sidebar.
- Open a submitted change from History, Search, Revision Graph, or Code Review actions.
- The tool uses a live preview document and optional snapshot documents.

## What You See

| Area | Purpose |
|------|---------|
| Document tabs | Reusable preview plus pinned submitted-change documents |
| Header section | Changelist number, submitter, workspace, date, and description |
| Files grid | Submitted files with filtering and pagination |
| File actions | Diff, sync-to-revision, copy path, and related navigation actions |

## Common Tasks

### Inspect A Submitted Changelist

1. Open a changelist in Change Details.
2. Review the header metadata and description.
3. Scan or filter the files grid for the paths you care about.

### Diff A File From The Changelist

1. Select a file row.
2. Choose a diff action such as previous revision or workspace comparison.
3. Continue analysis in [Diff](diff.md).

### Diff Multiple Files

1. Multi-select file rows in the submitted files grid.
2. Choose a supported diff action, such as diff against previous, workspace, or latest.
3. B4U opens one diff request per selected file.

### Keep Multiple Changelists Open

1. Open a changelist in preview.
2. Convert to a snapshot tab.
3. Open additional changelists and switch across tabs.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Submitted changelist dialogs/tabs | Dedicated Change Details document tool | Better multi-document flow with docked tabs |
| File inspection then manual handoff | Built-in file actions to Diff and related tools | Less context switching |
| Mostly static details view | Cross-tool navigation hooks | Faster move from metadata to action |

## Tips

- Use filters when a changelist contains many files.
- Keep key changelists as snapshot tabs during investigation.
- Open submitter/workspace context from the header when validating ownership or environment.

## Limitations

- The tool focuses on submitted changelists, not pending changelist editing.
- Very large changelists can take longer to load and filter.
- Some downstream actions depend on current workspace or connection state.

## Related Help

- [History Tool](history.md)
- [Diff Tool](diff.md)
- [Users Tool](users.md)
