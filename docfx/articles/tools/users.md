# Users Tool

Users lists Perforce users and helps you pivot directly into each user's submitted and workspace activity.

## When To Use It

- Find a specific user quickly.
- Jump to a user's submitted changes.
- Inspect workspace ownership and related context.

## Open The Tool

- Open `Users` from the tool sidebar.
- Open from links in other tools such as Change Details.
- Use context actions to hand off into History or Workspaces.

## What You See

| Area | Purpose |
|------|---------|
| Users grid | Username, full name, email, type, and activity metadata |
| Text filter | Filter by user, name, email, or type |
| Paging controls | Navigate large user sets |
| Context actions | Open related history or workspaces |

## Common Tasks

### Find A User

1. Open Users.
2. Type part of a username, full name, or email.
3. Select the matching row.

### Show A User In History

1. Select a user row.
2. Run `Show In History`.
3. Continue in [History](history.md) with user-focused results.

### Show A User's Workspaces

1. Select a user row.
2. Run `Show In Workspaces`.
3. Continue in [Workspaces](workspaces.md) with that owner filter.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| User/admin views | Dedicated Users tool | Easier handoff to History and Workspaces |
| Manual context switching between views | Context actions from one user row | Faster investigation workflow |
| Basic directory lookup | Directory plus workflow pivot | Better fit for day-to-day audit/debug tasks |

## Tips

- Use partial email filters when usernames are inconsistent.
- Pivot to Workspaces when a user issue is client-specific.
- Pivot to History first when tracking submitted behavior.

## Limitations

- Users is an activity and navigation surface, not a full identity-management UI.
- Very large user directories may require filtering and paging to stay readable.
- Available data depends on what the server exposes to your account.

## Related Help

- [History Tool](history.md)
- [Workspaces Tool](workspaces.md)
- [Change Details Tool](change-details.md)
