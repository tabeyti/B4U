# Users Tool

Use Users to browse Perforce users and route user context into history or workspace workflows.

## What You See

- User list with filtering and pagination.
- User identity fields from Perforce user records.
- Avatar display from Swarm, Gravatar, or generated initials when configured.
- Actions that pass the selected user into History or Workspaces.

## Common Tasks

- Find a user by name, email, or full name.
- Open History focused on a user's submitted changes.
- Show the user's workspaces in Workspaces.
- Use user context while investigating a changelist, review, or workspace owner.

## B4U vs P4V

P4V exposes user/spec views. B4U keeps the user list lightweight with filtering, pagination, Swarm/Gravatar/generated avatar display, and direct handoff into History and Workspaces for investigation.

## Related Help

- [User Avatar System](../features/user-icons.md)
- [History Tool](history.md)
- [Workspaces Tool](workspaces.md)

## TODO

- Document paging limits and refresh behavior after the Users grid settles.
- Add examples for user-to-history and user-to-workspaces handoff.
