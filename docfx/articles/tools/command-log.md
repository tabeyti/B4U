# Command Log Tool

Command Log shows Perforce and Swarm commands executed by B4U, including status, timing, and output. It is the first place to check when operations fail or behave unexpectedly.

## When To Use It

- Troubleshoot failed or slow commands.
- Confirm what command B4U actually ran.
- Collect evidence for bug reports.

## Open The Tool

- Open `Command Log` from the right-hand tool sidebar.
- Use the footer running-command indicator to jump directly into the tool.
- Switch between Perforce, grouped Perforce actions, and Swarm command sources in the tool.

## What You See

| Area | Purpose |
|------|---------|
| Source selector | Switch between Perforce, command-group, and Swarm command streams |
| Command list | Command, status, duration, connection, and timestamp |
| Command groups | User-action grouped Perforce commands, such as workspace refresh traffic |
| Filter controls | Narrow results by command text and status |
| Details panel | Full output, errors, and warning details for selected entries |

## Common Tasks

### Investigate A Failed Command

1. Filter for error status.
2. Select the failed entry.
3. Read output and warning details in the panel.

### Confirm A Command During Workflow Testing

1. Perform the target action in another tool.
2. Watch for new entries in Command Log.
3. Verify command shape, status, and duration.

### Inspect A Grouped Action

1. Switch to the `Groups` source.
2. Select the user action, such as `Refresh Workspace`.
3. Review the grouped command list in the details panel.

### Capture Diagnostic Details

1. Select one or more relevant entries.
2. Copy command/output details.
3. Include the copied data in your issue report.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Basic log output | Dedicated command log tool | Richer filtering and detail inspection |
| Mostly Perforce-focused visibility | Perforce and Swarm streams | Better mixed-workflow diagnostics |
| Command groups in P4V logs | Groups source for tagged B4U Perforce actions | Keeps grouped action diagnostics separate from the flat command stream |
| Minimal selection actions | Multi-select and copy helpers | Easier evidence collection |

## Tips

- Filter by timeframe and status first to reduce noise.
- Keep Command Log visible during configuration or integration debugging.
- Use Swarm view when review actions fail without obvious UI errors.

## Limitations

- Log entries are session-oriented and may not replace full long-term audit logging.
- Very high command volume can make manual inspection noisy.
- Export/report automation may be limited depending on current build.

## Related Help

- [Troubleshooting Logs](../troubleshooting/logs.md)
- [Troubleshooting Commands](../workflows/troubleshooting.md)
- [Search Tool](search.md)
