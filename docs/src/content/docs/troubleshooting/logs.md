# Logs and Diagnostics

Use this page to capture actionable diagnostics for failed workflows.

## Primary Sources

- [Command Log](../tools/command-log.md): command-level P4 and Swarm request details.
- Application logs: runtime logs configured by the app.
- B4U Diagnostics: the companion viewer for live logs and optional UDP telemetry.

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

## B4U Diagnostics Viewer

The diagnostics viewer is a separate `B4U.Diagnostics.exe` process that can be launched from the bug/play button in the header status area. It opens beside the main app and gives support/debug sessions one place to inspect logs, warnings, slow operations, and live telemetry.

When launched from B4U, the app enables `UserSettings.Diagnostics.EnableUdpTelemetry`, starts the current-session telemetry exporter, and then opens the companion executable from either the app output folder or the diagnostics project build output.

### Logs Tab

Use the Logs tab when the issue already happened or when the useful data is in Serilog output.

- `Latest Dev` opens the newest log under the development log folder.
- `Latest User` opens the newest log under the normal user log folder.
- `Open Path` loads a specific log file.
- Search and level filters reduce the visible rows without changing the source log.
- `Warn/Error` jumps straight to actionable warning, error, and fatal entries.
- `Slow` filters for slow operation entries.
- `Copy` copies the selected event context, and `Copy Visible` copies the currently filtered rows.

### UDP Telemetry Tab

Use the UDP Telemetry tab for live behavior while reproducing an issue. The viewer listens on the configured UDP port and displays sessions, metric cards, grouped metric status, and raw telemetry rows.

Default endpoint:

```text
127.0.0.1:54831
```

Current metric groups include:

| Group | Metrics |
|-------|---------|
| UI | Dispatcher latency and latency warning counts |
| Perforce | Active commands, command duration, command failures |
| Swarm | Active requests, request duration, request failures |
| Process | Working set and thread count |

UDP telemetry is local diagnostics data. Leave it off during normal use unless you are actively investigating a runtime issue.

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
