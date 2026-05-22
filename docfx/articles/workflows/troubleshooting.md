# Troubleshooting Commands

Use this workflow when commands fail, stall, or produce unexpected output.

## Fast Triage

1. Open [Command Log](../tools/command-log.md).
2. Find the failed command row.
3. Capture command text, target connection, and output/warnings.
4. Check matching troubleshooting page.

## Common Failure Groups

- Perforce auth/session failures.
- Workspace/client mismatch errors.
- Swarm request failures.
- Resolve/merge follow-up conflicts.

## Recovery Pattern

1. Confirm connection and workspace context.
2. Retry with a narrow scope.
3. Refresh the impacted tool.
4. Re-run the action.
5. Escalate with captured logs if still failing.

## Related Help

- [Common Problems](../troubleshooting/common-problems.md)
- [Perforce Connection Issues](../troubleshooting/perforce-connection.md)
- [Swarm Issues](../troubleshooting/swarm.md)
- [Logs and Diagnostics](../troubleshooting/logs.md)
