# Pending Changelist Picker Design

## Summary

B4U now uses a reusable pending-changelist selection pattern for dialogs and command flows that need a target changelist outside the Pending tool itself.

The design is intentionally split into two pieces:

- a lightweight selector control for forms and dialogs
- a dedicated picker dialog for browsing or creating changelists

This replaces ad hoc combo-box target selection and avoids trying to embed the full Pending tool in unrelated workflows.

## Why This Exists

The old combo-box pattern does not scale once a user has many changelists:

- long descriptions are truncated in a narrow dropdown
- the default changelist is hard to distinguish
- creating a new changelist from the same surface is awkward
- the control is only practical for a short option list

The new pattern keeps the always-visible surface compact while moving actual selection into a readable searchable dialog.

## Chosen UI Pattern

### Selector Control

The in-form control is a button-like selector that shows:

- the currently selected changelist id
- a short description line
- a dropdown affordance

Clicking it opens the picker dialog.

This control is implemented as `PendingChangelistSelectorControl` backed by `PendingChangelistSelectorViewModel`.

### Picker Dialog

The picker dialog is a flat searchable list of the current user's pending changelists.

Each row shows:

- changelist id or `Default changelist`
- first-line description
- workspace name for disambiguation

The dialog also includes:

- text filtering by id and description
- preselection of the caller's preferred changelist
- a `New` action that creates a changelist, refreshes the list, and selects the new item

## Refactor Boundary

The picker does **not** reuse `PendingViewModel`, `IPendingListItem`, grouped list entries, or the full Pending view.

That code is tightly coupled to:

- group headers and expansion state
- Swarm integration
- drag/drop
- right-side details panel state
- user-switching and workspace-filtering concerns

Reusing it directly would pull Pending-tool behavior into generic dialogs and make the codebase more coupled.

The reuse boundary is therefore:

- reuse the same Perforce pending-changelist data source
- reuse the broad row-display ideas from Pending
- do **not** reuse Pending tool view models or hierarchical browser item types

## Current Integration

The shared picker is currently used by:

- Reconcile's `Apply To` target selection
- command flows that need a target changelist when one was not explicitly supplied, such as shelve and unshelve actions launched from file context menus

`PendingFileWorkflowService` owns the picker orchestration when a file operation is missing a target changelist. `FileOperationService` still receives concrete changelist ids and remains UI-agnostic.

## Future Direction

The v1 picker is intentionally flat and current-user-only.

Possible future extensions:

- optional grouped presentation matching Pending group membership
- wider adoption for move-to-changelist and other target-selection flows
- richer row metadata if users need more disambiguation than changelist id, description, and workspace
