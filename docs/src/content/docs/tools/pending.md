# Pending Tool

Use Pending to manage pending changelists, opened files, shelved files, and local change groups from one docked tool.

## What You See

- A changelist browser with optional local change groups. Grouped changes are indented. A star marks the default changelist and an accent bar marks each selected row.
- The underlined tab shows the active layout. Choose Changelists, Split, or Details to switch views. In Split mode, a narrow dock places file details below the changelists. Scroll the details pane to reach both file lists, or widen the dock to see the panes side by side.
- Current-user and other-user pending views.
- Current-workspace filtering for your own pending work.
- Filter by description at the top of the changelist pane. The group, workspace, and sort controls wrap onto another line when space is tight.
- Opened and shelved files show total and selected counts on the left. Page controls appear on the right when the list has results. Hover over a shortened path to see the full depot path.
- Swarm review status badges when Swarm is configured.

## Common Tasks

- Create a changelist, optionally inside a selected change group.
- Edit changelist descriptions from the details panel.
- Group and ungroup changelists locally without changing server state.
- Shelve, unshelve, delete shelved files, revert, move/reopen, and resolve selected files.
- Press Delete in the shelved files grid to delete the selected shelved file or files.
- Submit a pending changelist or route submit through a configured external submit override.
- Create or open a Swarm review for a changelist.
- Diff opened or shelved files, or open related file history.

## Behavior Notes

Change groups are local organization only. B4U prunes stale group membership after pending data is loaded, but it avoids pruning during initial empty loads so saved groups are not wiped by a temporary refresh gap.

Other-user view disables local grouping and workspace filtering because those concepts are specific to the current user/workspace.

The pending changelist picker uses a stable width and bounds the changelist list itself. Large sets scroll inside the list while the dialog actions remain visible, and long descriptions are truncated to a single line.

## B4U vs P4V

P4V remains the official baseline for pending changes, shelves, submit, and review indicators. B4U adds docked split/changelist/details modes, current-user and other-user pending views, local changelist groups, integrated Swarm status, external submit override support, keyboard deletion for selected shelved files, and cross-tool routing into Diff, Resolve, Code Review, Command Log, and Change Details.

## Related Help

- [Change Groups](../features/change-groups.md)
- [Submit](../features/submit.md)
- [Code Review](code-review.md)
- [Diff](diff.md)
- [Resolve](resolve.md)
