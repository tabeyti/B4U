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

## Native Notifications

For native notification issues, first confirm whether the in-app notification appears. If it does, the failure is usually in settings routing, platform loading, or the OS notification backend.

Useful log search terms:

- `Native notification platform assembly`
- `Loading native notification platform assembly`
- `Resolved native notification dependency`
- `Windows native notifications initialized`
- `Failed to initialize Windows native notifications`
- `Failed to show Windows native notification`
- `Failed to show native notification`

The Windows backend is optional and loaded from the app output directory. If `B4U.Platform.Windows.dll` or `CommunityToolkit.WinUI.Notifications.dll` cannot be resolved, the application log should show the assembly name and path that failed.

## Related Help

- [Common Problems](common-problems.md)
- [Native Notifications](../features/native-notifications.md)
- [Troubleshooting Commands Workflow](../workflows/troubleshooting.md)
