# Context Menus

Context menus adapt to the selected rows, active tool, workspace state, and available integrations. Unsupported actions are hidden or disabled.

## Common Actions

| Context | Typical Actions |
| --- | --- |
| Depot or workspace paths | Checkout, revert, get latest/revision, open, history, diff, bookmark, copy depot/local path |
| Opened files | Open, show in Nav/History, diff, resolve, get latest, revert, shelve, copy paths |
| Shelved files | Open, show in Nav/History, compare revisions, unshelve, delete shelf, copy paths |
| Submitted files | Open, show in Nav/History, compare with previous/workspace/latest, copy paths |
| Pending changelists | Shelve, delete shelves, revert, create/show review, resolve, delete, ungroup |
| History changelists | View submitted change, undo changes, copy changelist number |

Actions may change for multi-selection, the default changelist, another user's changelist, unresolved files, grouped changes, or an existing Swarm review.

Configured [External Tools](external-tools.md) can also appear in matching context menus.
