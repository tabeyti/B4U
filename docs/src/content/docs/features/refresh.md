# Refresh

B4U uses the same visible-tool refresh behavior for the header refresh button and automatic refresh.

- Pending refreshes on every pass.
- Nav, History, Users, and Workspaces refresh when currently visible.
- Hidden tools keep their state until they become visible or are refreshed directly.
- A refresh updates tools in place without rebuilding the dock layout.
- If a visible-tool refresh is already running, another automatic pass does not overlap it.

Configure the automatic refresh interval in Settings. Use the header refresh button when you need an immediate update of the currently visible workflow.
