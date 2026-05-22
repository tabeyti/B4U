# Search Tool

Search helps you find changelists quickly using IDs, ranges, paths, users, status, and text filters, then open results in other tools.

## When To Use It

- Locate specific submitted/pending/shelved changelists.
- Run bounded searches by path or user.
- Hand off a result set to History or open change details.

## Open The Tool

- Open `Search` from the right-hand tool sidebar.
- Keep it docked near History and Change Details for investigation workflows.
- Search context can start from your current selection scope.

## What You See

| Area | Purpose |
|------|---------|
| Query fields | ID/range/path/user/client/status/description filters |
| Plan and cost summary | Explains expected search cost before execution |
| Results grid | Matching changelists with core metadata |
| Result actions | Open selected change or send results to History |

## Common Tasks

### Find A Specific Changelist

1. Enter a changelist ID.
2. Run search.
3. Open the selected result in Change Details.

### Find Changes In A Path By User

1. Set depot path scope.
2. Add a user filter.
3. Run search and refine with description/status.

### Send Results To History

1. Run a search that returns the set you want.
2. Use the History handoff action.
3. Continue filtering and inspection in History.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Changes/search dialogs | Dedicated Search tool | Persistent, docked search workflow |
| Broad command usage | Cost-classified query planning | Better visibility before expensive queries |
| Manual result handoff | Built-in open/handoff actions | Faster transition to history/details |

## Tips

- Prefer path and user filters for faster, safer results.
- Use exact changelist IDs when possible.
- Review plan/cost information before running broad description searches.

## Limitations

- Very broad depot-wide text searches may be blocked or require strong bounds.
- Result completeness depends on query scope and limit settings.
- Search is changelist-focused; it is not a full content-search replacement.

## Related Help

- [History Tool](history.md)
- [Change Details Tool](change-details.md)
- [Troubleshooting Commands](../workflows/troubleshooting.md)
