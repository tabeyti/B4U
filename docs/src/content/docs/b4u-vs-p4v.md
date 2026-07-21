# B4U vs P4V

B4U and P4V both work with Helix Core/P4 Server. This page is a capability map, not a replacement claim. The P4V baseline was checked against Perforce's current P4V documentation, which is published as 2026.2.

Use P4V as the official baseline and fallback for long-tail Perforce administration. Use B4U when the day-to-day developer loop benefits from a docked, connected workspace with integrated review, diagnostics, and customization.

## Where B4U Is Stronger Today

| Area | B4U Current State | P4V Comparison |
|------|-------------------|----------------|
| Runtime connection switching | Saved connections live in one shell and the active server/user/workspace context can be switched during the same session. | P4V supports recent/favorite connections, but the current client window/session is more central to the workflow. |
| Workflow layouts | Layouts are named user objects with description, icon, color, default flag, sidebar entry, switcher entry, and persisted dock arrangement. | P4V supports pane/tab arrangement, tear-offs, and visible UI areas, but not the same named task-layout model. |
| Docked tool handoff | Pending, Nav, Search, History, Revision Graph, Labels, Streams, Code Review, Diff, Resolve, and Command Log route context into each other. | P4V has mature surfaces, but many cross-surface flows involve separate tabs, dialogs, utility windows, browser pages, or reselection. |
| Pending change groups | B4U adds local changelist groups with names, descriptions, colors, grouped/ungrouped organization, and no server-state change. | P4V has a mature Pending tab, but not this local grouping layer. |
| Pending layout modes | Pending can switch between split, changelists-only, and details-only modes and can view another user's pending changes. | P4V's Pending view is mature, but B4U exposes these docked mode choices as part of its tool model. |
| Document-style Diff | Diff is a persistent docked tool with live preview, pinned snapshot tabs, syntax-highlighted side-by-side editors, hunk navigation, and routing from multiple tools. | P4V supports diff workflows, P4 Merge, external diff, and local-file-to-shelved-revision comparison, but the standard model is more window/dialog oriented. |
| Selected-line revert | Supported Diff contexts can revert selected changed lines or hunks instead of the whole file. | P4V has mature file-level revert and merge/diff workflows, but not the same in-client selected-line revert path. |
| Desktop code review | Code Review covers review lists, review documents, files, activity, participants, versions, projects, comments, replies, reactions, tasks, votes, transitions, and browser fallback. | P4V integrates with P4 Code Review for request/update workflows and browser handoff; detailed review work remains primarily web-based. |
| Review-aware Diff | Review file context can share the same Diff surface used for normal inspection, including comment-oriented workflows. | P4V links to P4 Code Review, but detailed review discussion is not part of a native docked diff workflow. |
| Combined diagnostics | Command Log has Perforce, grouped workflow, and Swarm HTTP modes with filters, details, copy helpers, durations, connection/server info, and supported cancellation. | P4V has Log and Activity Monitor; B4U exposes a combined Perforce plus Swarm diagnostic surface. |
| Connected file and changelist search | Search finds depot files from partial names/paths and submitted changelists from IDs or description text, then routes results directly into Navigator, History, Revision Graph, and Change Details. Optional query details expose the bounded P4 command without making command planning part of the normal workflow. | P4V Find File has mature name/path/revision filters, and its optional P4 Search integration provides deeper indexed search. B4U emphasizes a smaller frequent-use surface and connected docked handoff. |
| External submit override | Submit can be routed through a configured external tool for team validators, build gates, ticket checks, or preflight wrappers. | P4V custom tools support team workflows, but they do not replace native submit in the same explicit B4U setting. |
| P4V migration onboarding | Onboarding can import P4V custom tools, diff/merge defaults, and appearance choices while setting up the first connection. | P4V has setup/preferences, but it is not a migration path from another client. |
| User identity visuals | B4U supports Swarm, Gravatar, or generated initials avatars in user-facing surfaces. | P4V mainly presents users through standard user/spec data. |
| UI personalization | Themes, compact mode, font scale, icon overrides, and top-bar animation settings are user-facing customization features. | P4V has display preferences, but not the same application personalization surface. |

## Practical Parity

| Workflow | B4U Current State | P4V Current State |
|----------|-------------------|-------------------|
| Depot/workspace browsing | Nav browses depot/workspace paths and routes common file operations. | Depot and Workspace tabs remain mature official views. |
| Pending changelist basics | Pending supports changelist creation/edit/delete, opened files, shelved files, move/reopen, shelve/unshelve, revert, resolve, submit, and review entry points. | Pending remains the official baseline for opened files, shelves, submit, and review indicators. |
| Shelving | B4U supports shelving, unshelving, deleting shelved files, and diffing shelved content from Pending. | P4V has mature shelving and unshelving workflows. |
| Sync/Get Latest/Get Revision | B4U supports get latest, get revision, preview-first sync totals, progress reporting, cancellation, and refresh. | P4V has mature Get Latest/Get Revision workflows. |
| Reconcile offline work | B4U routes reconcile through dialogs, progress, refresh plans, and Command Log diagnostics. | P4V has mature reconcile offline work support. |
| Resolve | Resolve provides a docked queue, safe/auto/yours/theirs/merge actions, batch selection, compare actions, output, and diagnostics. | P4V has mature resolve workflows and P4 Merge integration. |
| Submitted history and details | History and Change Details route into Diff, Blame, Search, Undo, and file actions. | P4V has mature submitted changelist and file history views/dialogs. |
| Labels | Labels supports create/edit/clone/delete, tag/untag, label file browsing, sync-to-label, and Nav/History/Diff handoff. | P4V has mature label tabs and dialogs. |
| Streams daily workflow | Streams supports list/tree/graph views, filters, stream specs, checkout/edit actions, Work in this Stream, and workspace actions. | P4V has mature Streams tab and Stream Graph workflows. |
| Workspaces | Workspaces filters clients, shows the current workspace, opens details, and switches active workspace. | P4V has mature workspace/client management. |
| Users | Users lists users with filtering/paging and routes selected users into History or Workspaces. | P4V has user/spec views. |
| Bookmarks/favorites | Bookmarks stores files, folders, and changelists for quick access. | P4V has favorite/bookmark-style navigation patterns. |
| Branch/integration basics | Merge & Copy combines branch spec browsing/editing, branch diff/preflight, operation execution, and Resolve handoff. | P4V has mature stream and classic branch/integrate/copy workflows. |
| Revision investigation | Revision Graph feeds Change Details, Diff, Sync, Blame, and History. | P4V Revision Graph is deeper and more mature, but both clients support visual revision investigation. |

## Known Gaps

| Area Where P4V Is Better | B4U Current State | Practical Guidance |
|--------------------------|-------------------|--------------------|
| Jobs | B4U does not currently have a first-class Jobs tool. | Use P4V for job search/query, job forms, job/changelist linkage, and job-related review context. |
| Deep Time-lapse workflows | B4U has Blame and a lightweight Time-lapse tool, but not P4V's full timeline model. | Use P4V Time-lapse for line aging, revision lifetimes, timeline visualization, image history, and heavy archaeology. |
| Mature Revision Graph depth | B4U Revision Graph is useful for docked investigation and handoff, but it is file-history centric. | Use P4V for advanced graph analysis, labels/previews/details, multiple graph windows, and complex integration history. |
| Advanced stream administration | B4U Streams is practical for daily browsing, spec work, switching, and graph context. | Use P4V for the most mature Stream Graph and advanced stream administration workflows. |
| Complex merge editing | B4U Resolve and Diff cover common inspection and decisions and can fall back to external merge tooling. | Use P4V/P4 Merge for complex interactive merge editing and edge-case resolve behavior. |
| Classic branch-spec breadth | B4U routes branch-spec work through Merge & Copy. | Use P4V when branch-spec administration or unusual integrate/copy workflows exceed B4U's surface. |
| Full custom-tool ergonomics | B4U supports external tools, P4V import, context placement, launcher placement, icons, and submit override. | Use P4V if you rely on its full prompt, shortcut, refresh, import/export, and custom-tool ergonomics. |
| Official long-tail coverage | B4U focuses on the high-frequency developer loop. | Use P4V for edge-case specs, mappings, admin-adjacent workflows, and anything not surfaced in B4U. |

## Baseline References

Relevant P4V baseline areas include current P4V documentation, P4V release notes, Time-lapse View, Jobs, Streams, Stream Graph, Revision Graph, custom tools, and P4 Code Review integration.

- [P4V documentation](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/Home-p4v.html)
- [What's new in P4V](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/about.whatsnew.html)
- [Manage jobs](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/branches.jobs.html)
- [Time-lapse View](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/advanced_files.timelapse.html)
- [About streams](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/streams.about.html)
- [Stream Graph](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/streams.graph.html)
- [Revision Graph](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/advanced_files.revgraph.html)
- [Configure custom tools](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/advanced_options.custom.html)
- [P4 Code Review integration](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/chapter.swarm.html)

## Related Help

- [Quick Start](quick-start.md)
- [Core Concepts](core-concepts.md)
- [Tools Overview](tools/README.md)
- [Features and Settings](features/README.md)
- [Pending Tool](tools/pending.md)
- [Merge and Copy Tool](tools/merge-copy.md)
- [Troubleshooting](troubleshooting/README.md)
