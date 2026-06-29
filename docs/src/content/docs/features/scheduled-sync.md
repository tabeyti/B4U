# Scheduled Sync

Scheduled sync is not currently a shipped B4U feature.

## Current State

B4U supports manual Get Latest, Get Revision, preview-first sync progress, cancellation, and post-sync refresh. There is no scheduler that runs syncs at a configured time or interval.

## Related Current Features

- [Syncing](syncing.md)
- [Refresh](refresh.md)
- [Command Log](../tools/command-log.md)

## TODO

- Decide whether scheduled sync belongs in B4U or should remain an external-tool/script workflow.
- Define safety rules before implementation, especially around local edits, pending resolves, workspace switching, offline servers, and long-running transfers.
- If implemented, route scheduled runs through the same preview-first sync and progress infrastructure as manual sync.
