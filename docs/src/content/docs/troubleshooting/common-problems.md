# Common Problems

This page maps common symptoms to the fastest investigation path.

## Symptom Index

| Symptom | First Check | Next Step |
|---------|-------------|-----------|
| Command failed with Perforce error | [Command Log](../tools/command-log.md) | [Perforce Connection Issues](perforce-connection.md) |
| Review data missing or stale | [Code Review](../tools/code-review.md) refresh | [Swarm Issues](swarm.md) |
| File state looks outdated | Refresh current tool | Re-run action and re-check command output |
| Resolve queue not updating | Refresh Resolve and Pending | Verify prior merge/copy/sync command result |
| Submit blocked unexpectedly | Pending validation + command output | Verify file state, resolves, and permissions |

## Baseline Recovery Checklist

1. Confirm active connection and workspace.
2. Refresh affected tool.
3. Retry with smaller scope.
4. Capture detailed command output.
5. Escalate with diagnostics if issue persists.

## Related Help

- [Perforce Connection Issues](perforce-connection.md)
- [Swarm Issues](swarm.md)
- [Logs and Diagnostics](logs.md)
