# Diff Tool

Use Diff to compare workspace files, submitted revisions, shelved content, and review files without opening a separate window for every comparison.

## What You See

- A live preview document for the current selection.
- Pinned snapshot tabs for comparisons you want to keep.
- Side-by-side syntax-highlighted editors.
- Hunk and changed-line navigation.
- Context actions for copying, opening files, reverting supported selections, and review comment workflows.

## Common Tasks

- Diff an opened file from Pending against the depot revision.
- Diff shelved files from a pending changelist.
- Diff submitted files from History, Search, Revision Graph, or Change Details.
- Pin a preview into a persistent document tab.
- Revert selected changed lines or hunks when the current diff context supports selected-line revert.
- Inspect review files and line comments from Code Review.

## B4U vs P4V

P4V supports mature diff workflows, P4 Merge, external diff tools, and broad comparison entry points. B4U's Diff is a persistent docked document surface with live preview, pinned snapshot tabs, syntax highlighting, hunk navigation, selected-line revert where supported, and review-aware comment context.

## Related Help

- [Pending Tool](pending.md)
- [Code Review Tool](code-review.md)
- [Resolve Tool](resolve.md)
- [Revert Selected Lines Design](../design/revert-selected-lines-design.md)

## TODO

- Document which diff contexts support selected-line revert and which are read-only.
- Add screenshots for live preview, pinned documents, hunk navigation, and review comment context.
- Capture external diff fallback behavior once settings docs are tightened.
