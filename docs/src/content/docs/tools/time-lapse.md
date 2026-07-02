# Time-lapse

Use Time-lapse for a lightweight, docked view of line-level file evolution.

## What It Shows

- File revision context for a selected depot file.
- Line attribution and submitted-change metadata built from annotate/history data.
- Oldest/newest submitted timestamps where available.
- Handoff into related changelist and file investigation surfaces.

## Current Scope

This is not a full P4V Time-lapse View replacement. It does not attempt to match P4V's complete line-aging visualization, image history support, or full interactive timeline model.

## B4U vs P4V

P4V remains stronger for deep Time-lapse analysis, including full timeline interaction, line aging, revision lifetime visualization, and image history. B4U's Time-lapse tool is a lightweight docked companion to Blame and History that surfaces revision context and routes quickly into Change Details and related investigation tools.

## Related Help

- [Blame Tool](blame.md)
- [History Tool](history.md)
- [Change Details Tool](change-details.md)

## TODO

- Add examples that distinguish Blame from Time-lapse and explain when each should be used.
- Document any future timeline, line-aging, or image-history work if it becomes planned.
