# Revision Graph Tool

Use Revision Graph to visualize file revision relationships and jump from graph nodes into detailed investigation tools.

## What You See

- File-centric graph built from filelog/integration data.
- Nodes for revisions and integration-related records.
- An oldest-to-newest revision list, with the earliest revision at the top.
- Edges for revision and integration relationships.
- Lane filtering and graph layout state.
- Node actions for related tools.
- Performance logging for graph application and layout timing.

## Common Tasks

- Load a graph for a depot file.
- Select a revision node and inspect its submitted change.
- Open related Diff, Blame, History, or Change Details views.
- Focus on integration relationships and branch/copy/merge paths.
- Sync or inspect a specific revision where available.

## B4U vs P4V

B4U's graph is useful for docked revision investigation and handoff. It is not a full replacement for P4V's mature Revision Graph window, especially for advanced graph analysis, multiple graph windows, graph previews, labels, and deep integration-history exploration.

## Related Help

- [History Tool](history.md)
- [Change Details Tool](change-details.md)
- [Merge & Copy Tool](merge-copy.md)
