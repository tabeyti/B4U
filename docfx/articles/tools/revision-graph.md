# Revision Graph Tool

Revision Graph gives you a timeline-oriented view of file revisions and integration relationships so you can inspect history paths that are hard to reason about in list views.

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
| Revision list | Readable revision summaries that drive selection and timeline focus |
| Lane graph | Branch lanes with revisions positioned by changelist or revision column |
| Selection details | Metadata for the selected revision or relationship |
| Timeline controls | Refresh, column scale, max-revision bound, visibility controls |
| Revision actions | Open changelist, diff previous, sync revision, blame revision, show in history |

The lane graph is rendered by a dedicated revision canvas control. Each visible revision occupies the CL/time-slot range until the next revision on the same lane, so the timeline shows which file revision is current across intermediate changelists instead of treating every revision as a single isolated cell. Selecting a revision animates the graph to that span, and the lower-right minimap can jump around large histories.

## Common Tasks

### Load Graph For A File

1. Select a file context in Nav, Pending, or History.
2. Open or refresh Revision Graph.
3. Review revision rows and dependency lines for the selected file.

### Inspect A Revision In Detail

1. Select a revision row or timeline bar. Row selection focuses the matching timeline node.
2. Open the related changelist or show the file in History.
3. Use diff/blame actions for deeper inspection.

### Focus On Related History

1. Select a revision of interest.
2. Enable relation-focused visibility.
3. Review only connected nodes and edges around that selection.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Revision graph view with separate follow-up tools | Docked timeline Revision Graph with direct action handoffs | Faster move from graph inspection to execution tools |
| Heavier context switching | In-app revision actions to Change Details, Diff, Blame, and History | Better investigation loop |

## P4V Parity Backlog

These are the main Revision Graph features B4U is still missing compared with P4V. Reference behavior comes from the P4V 2026.1 documentation for [View codeline history in the revision graph](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/advanced_files.revgraph.html) and [Tools preferences](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/configuring.preferences.tools.html).

| P4V feature | B4U status | Work to add |
|-------------|------------|-------------|
| Launch from Depot tree, Workspace tree, History file rows, and History revisions via toolbar or context menu | Partial | Context menu flow exists for common file contexts; add toolbar entry points and History revision-specific graph focus |
| Multiple Revision Graph windows at the same time | Missing | Decide whether B4U should use one docked tool, preview/snapshot graph documents, or multiple graph tool instances |
| Legend tab explaining node shapes and edge meanings | Missing | Add a legend panel using B4U node/action and integration edge semantics |
| Details, Integrations, Labels, and Preview tabs for the selected revision | Partial | Details and related edges exist; add labels, file preview, and richer integration actions |
| Two-revision selection mode with a second details/integrations/labels/preview panel | Missing | Add explicit compare selection state and dual detail panes |
| Drag one revision onto another to diff revisions | Missing | Add graph drag/drop diff gesture in addition to the existing selected-node diff command |
| Keyboard navigation between revisions | Missing | Add arrow-key traversal and focus behavior for graph nodes |
| Highlight menu for contributor/recipient content paths | Partial | Related-only mode exists; add P4V-style highlight modes for contributed-to and received-from history |
| Navigator mini-map with draggable viewport box | Missing | Decide whether the Gantt timeline still needs a mini-map or whether timeline scroll plus row selection is sufficient |
| Zoom slider and full mouse/keyboard zoom affordances | Partial | Timeline scale selector exists; add finer zoom controls if weekly/monthly/seasonal/yearly modes are not enough |
| Move a line of revisions up or down | Missing | Add lane/order adjustment with persisted layout positions |
| File Filter Tree with per-file checkboxes | Partial | Lane visibility list exists; make it a first-class filter tree and support folders/groups |
| Advanced filter options with include/exclude file specs and saved defaults | Partial | Include/exclude text fields exist; add default persistence and richer filter options |
| File Renames Collapsed view | Missing | Collapse rename/move chains into one lane with angled rename indicators |
| Compressed Integration History view | Missing | Add a mode that shows only branch/integration revisions |
| Branch history toggle between ancestors/descendants and full history, with preferences default | Partial | Direction and history mode exist; persist defaults under settings and align labels with P4V behavior |
| Integration tab actions to get revision, diff, show history, and reveal integrated revisions in the graph | Partial | Node actions exist; add right-click actions on integration rows and reveal/focus integrated revisions |
| Changelist number links from details, including view changelist, sync, or integrate | Partial | Open changelist exists; add sync/integrate affordances from details |
| Labels associated with graph revisions | Missing | Load and display labels for selected revisions |
| Revision preview tab | Missing | Load text/binary preview with existing preview size and file-type safeguards |
| Folder revision graph support | Missing | Current B4U graph is file-history centric; assess whether folder graphing is desirable before adding service support |

## Tips

- Start with a reasonable max revision count, then increase only when needed.
- Use relation-focused mode to inspect connected relationships around the selected revision.
- Pair Revision Graph with Change Details to verify integration assumptions.

## Limitations

- Timeline readability degrades on very large or highly integrated histories.
- Load time depends on depot history size and server performance.
- This tool is file-history centric and does not replace full branch-policy analysis.

## Related Help

- [History Tool](history.md)
- [Change Details Tool](change-details.md)
- [Merge & Copy Tool](merge-copy.md)
