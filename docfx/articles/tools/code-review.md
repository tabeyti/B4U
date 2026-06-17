# Code Review Tool

Code Review provides an in-app Swarm review experience so you can browse reviews, inspect changed files, discuss feedback, and take review actions without leaving B4U.

## When To Use It

- Find reviews that need your attention.
- Inspect review versions and file-level changes.
- Add comments, reactions, votes, and state transitions.

## Open The Tool

- Open `Code Review` from the right-hand tool sidebar.
- Open from Pending (`Open Code Review`) for related changelists.
- Open from change/review actions in other tools when available.

## What You See

| Area | Purpose |
|------|---------|
| Review list view | Tabs such as your reviews, needs-review, and recent |
| Review header | State, author, review id, refresh, and open-in-Swarm actions |
| Main tabs | Overview, Activity, and Files Changed |
| Right sidebar | Participants, versions, voting/state actions, and projects |

## Common Tasks

### Open A Review By ID

1. Open the review list view.
2. Enter the review number in the jump field.
3. Open the review document and inspect its state.

### Review Files And Leave Feedback

1. Open the `Files Changed` tab.
2. Select a file to open its diff.
3. Add file-level or line-level comments and refresh.

### Jump From Activity To A Comment

1. Open the `Activity` tab.
2. Click the `on <file>` target shown for a comment activity.
3. B4U opens the `Files Changed` tab, selects the file, opens the preview diff, and expands the line comment when the activity can be matched to a file comment.

### Approve Or Request Changes

1. Open the target review.
2. Verify files, activity, and discussion.
3. Use review actions (for example approve or needs revision). Approve opens a message dialog first, then applies the approval when you confirm.

## B4U vs P4V

| In P4V | In B4U | Difference |
|-------|--------|------------|
| Swarm usually in browser | Native in-app review tool | Less context switching |
| Review comments in web UI | Review + diff comment overlay in desktop | Integrated file/diff feedback loop |
| Review transitions/votes in Swarm | Sidebar actions in B4U | Faster operational review flow |

## Tips

- Use Files Changed + Diff together for fastest review pass.
- Keep Activity tab open for timeline context on active reviews.
- Use open-in-Swarm when you need server-side views not exposed in-app.
- Activity targets depend on Swarm-provided activity text. Generic review-level activity may not have a file target.

## Limitations

- Feature parity with Swarm web UI is partial.
- Behavior depends on Swarm server capabilities and permissions.
- Large reviews may load progressively and can feel slower on high-latency servers.

## Related Help

- [Diff Tool](diff.md)
- [Pending Tool](pending.md)
- [Swarm](../features/swarm.md)
