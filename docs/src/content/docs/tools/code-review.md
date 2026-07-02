# Code Review Tool

Use Code Review to work with Swarm/P4 Code Review without leaving the desktop client.

## What You See

- Review listing with query and refresh behavior.
- Review document view with description, state, author, participants, versions, projects, and actions.
- Files changed view with read/unread state and diff handoff.
- Activity and thread views for comments, replies, tasks, reactions, and review history.
- Review-aware Diff integration for file review and comment context.

## Common Tasks

- Open a review by ID or from a pending changelist's Swarm status.
- Create or update a review from Pending.
- Review changed files and open them in Diff.
- Add comments, replies, reactions, and task state updates.
- Vote, approve, reject/request changes, join/leave, archive, append/replace changes, and edit participants where supported by Swarm.
- Open the review, change, or file in the browser when the web UI is still the better fallback.

## Requirements

Swarm must be configured for the active connection. The Command Log's Swarm mode is the first place to inspect request failures, authentication problems, or unexpected API responses.

## B4U vs P4V

P4V integrates with P4 Code Review for review indicators, request/update actions, and browser handoff. B4U adds a native docked review surface with review lists, review documents, changed files, activity, comments, replies, tasks, reactions, votes, transitions, participant edits where supported, Swarm diagnostics, and Diff integration.

## Related Help

- [Swarm Integration](../features/swarm.md)
- [Diff Tool](diff.md)
- [Command Log](command-log.md)

## TODO

- Document supported Swarm server/API-version differences as functional coverage expands.
- Add screenshots for review list, review document, files changed, activity, comments, and voting.
- Keep browser fallback guidance current for actions that still work better in the web UI.
