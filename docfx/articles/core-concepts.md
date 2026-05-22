# Core Concepts

B4U is organized around a few concepts that show up in almost every workflow.

## Tools

Tools are dockable panels focused on specific tasks like navigation, pending work, history, diff, and resolve.

- Open tools from the right sidebar, tool switcher, or tool-driven actions.
- Rearrange tools into layouts that fit your workflow.

## Shared Context

B4U tools share navigation/session context so actions in one tool can drive useful updates in another.

Common examples:

- Selecting a file in Nav and opening it in Diff or Blame.
- Jumping from Users to filtered History or Pending views.

## Layouts

Layouts are named arrangements of tool positions and visibility.

- Save multiple layouts for different workflows.
- Switch layouts without recreating the entire shell state manually.

## Workflow Services

Many user actions run through workflow services that coordinate Perforce calls and cross-tool behavior.

You experience this as consistent behavior for actions like submit, resolve, search, or review transitions.

## Command Visibility

B4U tracks command activity so you can inspect what happened when something fails.

Use [Command Log](tools/command-log.md) and [Logs and Diagnostics](troubleshooting/logs.md) when troubleshooting.

## Related Help

- [B4U vs P4V](b4u-vs-p4v.md)
- [Tools Overview](tools/README.md)
- [Features and Settings](features/README.md)
