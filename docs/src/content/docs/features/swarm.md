# Swarm Integration

B4U integrates with Helix Swarm/P4 Code Review for review discovery, creation, status, files, activity, comments, replies, reactions, tasks, participants, votes, and transitions.

## Pending Changelists

Pending changelists show the associated review ID and status when Swarm is configured.

- **Create Review** opens a two-step workflow for choosing review contents and entering title, description, reviewers, and optional settings.
- **Show Code Review** opens the associated review in B4U's [Code Review tool](../tools/code-review.md).
- Browser handoff remains available for workflows better handled by the Swarm web interface.

When review creation would replace existing shelved versions, inspect the contents and warning state before continuing.

## Configuration

B4U discovers the Swarm URL from Perforce properties such as `P4.Swarm.URL` and falls back to application configuration. See [Swarm Issues](../troubleshooting/swarm.md) if reviews or avatars do not load.
