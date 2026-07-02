# Branches

Branches are handled through [Merge & Copy](merge-copy.md). There is no standalone Branches dockable tool in the current B4U tool catalog.

## Where To Work

- Open Merge & Copy for branch spec browsing, editing, branch diff/preflight, and integrate/copy operations.
- Use Resolve after branch operations that produce conflicts.
- Use Command Log to inspect exact Perforce command output.

## B4U vs P4V

P4V remains the fallback for full classic branch-spec administration and edge-case integrate/copy workflows. B4U does not currently expose a standalone Branches tool; it covers the common developer path through Merge & Copy and routes follow-up work into Resolve, Diff, and Command Log.

## Related Help

- [Merge & Copy Tool](merge-copy.md)
- [Resolve Tool](resolve.md)
- [Command Log](command-log.md)

## TODO

- Keep this page as a compatibility redirect unless a standalone Branches dockable tool is added.
- Expand classic branch-spec limitations as Merge & Copy grows.
