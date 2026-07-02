# Search Tool

Use Search to find submitted changelists by explicit ID, range, path, user, client, status, and description text.

## What You See

- Query fields for targeted changelist search.
- Query planning/cost information before broad searches run.
- Result list that can route to History, Change Details, Diff, or related workflows.
- Command Log visibility for the underlying Perforce query.

## Common Tasks

- Open a specific changelist by number.
- Search a path for changes by user or client.
- Narrow a range before running an expensive query.
- Send a result to Change Details for inspection.
- Continue from results into file history or diff views.

## B4U vs P4V

P4V has mature filtering across submitted changes and specs. B4U emphasizes explicit changelist query scope, cost/planning guidance before broad searches run, Command Log visibility for the underlying query, and handoff into docked History, Change Details, and Diff investigation tools.

## Related Help

- [History Tool](history.md)
- [Change Details Tool](change-details.md)
- [Command Log](command-log.md)

## TODO

- Add concrete query examples for ID, range, path, user, client, status, and description searches.
- Document query planner warning thresholds once the user-facing language is final.
