# Workspaces

B4U provides workspace selection in both the Workspaces tool and the header status area.

- The Workspaces tool initially lists workspaces owned by the current Perforce user. Entering another user in its filter loads that user's workspaces.
- The header workspace dropdown lists workspaces owned by the active connection's Perforce user and on the active server.
- Selecting a workspace from the header switches the active workspace and refreshes visible workspace-aware tools.

Switching connections reloads the header list using the newly active connection's user, client, and server context.
