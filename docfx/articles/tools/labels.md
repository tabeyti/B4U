# Labels

The Labels tool manages Perforce labels as first-class workflows in B4U.

## What Labels Are

- `Static` labels store explicit file revisions.
- `Automatic` labels use a `Revision` expression and a `View`.
- Labels can be `Locked` or `Unlocked`.

## Common Workflows

- Create, edit, clone, and delete labels from the Labels tool toolbar.
- Use `Tag with Label...` from Navigator, Pending, History, and submitted-file contexts.
- Review preview output before apply when tagging or labelsync operations are available.
- Open label files and route selected rows to Navigator, History, and workspace diff.

## Sync To Label

- `Sync to Selected Label` supports path-scoped sync through the existing sync/get-revision flow.
- Broad workspace recreate (`p4 sync @label`) is protected by explicit confirmation.
- Broad sync can remove workspace files not present in the label. Use scoped sync when possible.

## Safety Notes

- Prefer preview first for tag/untag/labelsync mutations.
- Locked labels may require elevated permissions or force options depending on server policy.
- Check the Command Log for exact P4 arguments and server responses.
