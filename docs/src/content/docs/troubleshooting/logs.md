# Logs and Diagnostics

Use this page to capture actionable diagnostics for failed workflows.

## Primary Sources

- [Command Log](../tools/command-log.md): command-level P4 and Swarm request details.
- Application logs: runtime logs configured by the app.

## Capture Checklist

1. Exact user action sequence.
2. Command text and output/error from Command Log.
3. Active connection and workspace/client.
4. Related tool and selected item/path.
5. Timestamp.

## Good Diagnostic Habits

- Reproduce once with minimal scope.
- Avoid mixing unrelated command attempts in the same capture.
- Attach only relevant logs for the failing workflow.

## Related Help

- [Common Problems](common-problems.md)
- [Troubleshooting Commands Workflow](../workflows/troubleshooting.md)
