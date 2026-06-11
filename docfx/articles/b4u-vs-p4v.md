# B4U vs P4V

B4U and P4V both work with Helix Core/P4 Server. This page is not a sales pitch; it is a capability map.

The comparison is split into three tables:

- **B4U-specific strengths**: things B4U currently does that P4V does not do, or does not do in the same integrated way.
- **Practical parity**: workflows where B4U and P4V both cover the day-to-day need, even if the UI model differs.
- **Known gaps**: areas where P4V is still the better tool or the safer fallback.

The `Suggested visual` column calls out rows that would benefit from screenshots. Not every row needs an image. When screenshots are captured, place them under `docfx/images/b4u-vs-p4v/` and replace the capture notes with image links.

This page is based on the current B4U tool catalog and P4V 2026.1 documentation.

## B4U-Specific Strengths

| Area | B4U Current State | P4V Comparison | Suggested Visual |
|------|-------------------|----------------|------------------|
| Runtime connection switching | B4U keeps saved connections in one shell and supports switching the active server/user/workspace context from the app. This is useful when bouncing between projects, clients, users, or servers during the same work session. | P4V supports recent and favorite connections, but connection context is more tied to the current client window/session. | Capture the header or tray connection switcher with multiple saved connections. |
| Workflow layouts | B4U treats layouts as first-class user objects. A layout has a name, description, icon, color, default flag, sidebar entry, tool-switcher entry, and its own persisted dock arrangement. | P4V supports arranging panes, tabs, tear-offs, and visible UI areas, but not named task layouts in the same B4U workflow model. | Capture the layout sidebar with several named icons and one active layout. |
| Docked tool handoff model | B4U tools are built to route context to each other: Pending to Diff/Resolve/Review, Search to History/Change Details, Revision Graph to Diff/Blame/History, Labels to Nav/History/Diff, Streams to Depot Tree/workspace actions, and Command Log beside active work. | P4V has many mature surfaces, but cross-surface flows often involve separate tabs, dialogs, utility windows, browser pages, or re-selecting the same object elsewhere. | Capture Pending, Diff, and Command Log docked together around the same changelist/file. |
| Pending change groups | B4U adds local changelist groups with names, descriptions, colors, and grouped/ungrouped organization for pending changelists. This does not change server state; it is local organization for busy workspaces. | P4V has a mature Pending tab, but not this local changelist grouping layer. | Capture grouped changelists with distinct colors/descriptions. |
| Built-in document-style Diff | B4U's Diff tool is a persistent docked workspace with live preview, pinned snapshot tabs, side-by-side syntax-highlighted editors, hunk navigation, context controls, and routes from multiple tools. | P4V supports diff workflows, P4 Merge, external diff tools, and local-file-to-shelved-revision comparison, but the standard model is more window/dialog oriented. | Capture multiple diff tabs with syntax-highlighted side-by-side content. |
| Selected-line revert from Diff | B4U can revert selected changed lines from supported diff contexts, giving users a narrower revert operation than full-file revert. | P4V has mature file-level revert and merge/diff workflows, but not this same in-app selected-line revert workflow. | Capture selected changed lines with the revert-selection action visible. |
| Desktop code review surface | B4U has a docked Code Review tool for review lists, review documents, files, activity, participants, versions, projects, comments, replies, reactions, task states, file read state, votes, and review transitions. | P4V integrates with P4 Code Review for creating/updating reviews, showing review state/id, and browser handoff. Detailed review work remains primarily in P4 Code Review/Swarm. | Capture a review document with files, comments/tasks, participants, and diff context. |
| Review-aware Diff integration | B4U can attach review context to the same Diff surface used for normal file inspection, including comment indicators and line/comment workflows. | P4V links to P4 Code Review, but detailed review discussion is not part of a native docked diff workflow. | Capture inline comment markers or composer in the Diff tool. |
| Mixed Perforce and review diagnostics | B4U's Command Log is a docked diagnostic tool for both Perforce commands and Swarm/P4 Code Review API calls, with status, timing, connection, output, warning/error details, filters, copy helpers, and supported cancellation. | P4V has Log and Activity Monitor, including improved command cancellation in 2026.1, but does not expose the same combined Perforce/Swarm diagnostic surface. | Capture filtered failed commands with the detail/output panel. |
| Search planning | B4U's Search tool exposes changelist ID/range/path/user/client/status/description filters and shows planning/cost information before broad searches run. | P4V has search and filtering across views/specs, but B4U makes query scope and likely cost more explicit. | Capture search filters, plan/cost text, and results. |
| Large-list handling as a standard pattern | B4U uses paginated and filterable grids across high-volume areas such as pending files, shelves, users, workspaces, labels, streams, and search results. | P4V has mature grids and improved visible-workspace refresh behavior, but B4U applies paging/filtering consistently as a product pattern. | Capture a large opened/shelved file grid with paging controls. |
| Submit override | B4U can replace native submit with a configured external tool so teams can route submit through validators, build gates, ticket checks, or preflight wrappers. | P4V custom tools can support team workflows, but they do not replace the native submit action in the same explicit B4U setting. | Capture submit override configuration in External Tools/settings. |
| External tool placement | B4U can import P4V custom tools, manage tools in-app, show external tools in supported context menus and the launcher, assign icons, and pass selected context. | P4V custom tools are mature and broad, but B4U integrates them into its docked launcher/context model and submit override path. | Capture an external tool in settings plus the same tool in a context menu or launcher. |
| P4V migration onboarding | B4U's onboarding flow helps set up connections, import P4V connection/custom-tool settings, import diff/merge defaults, and choose appearance settings. | P4V has its own setup/preferences, but it is not designed as a migration path from another client. | Capture the P4V import step in onboarding. |
| User identity visuals | B4U supports user avatars from Swarm, Gravatar, or generated initials and uses them in user-facing surfaces. | P4V mainly presents users through standard user/spec data. | Capture user avatars in the header, Users tool, or review participants. |
| UI personalization | B4U supports multiple themes, compact mode, font scale, custom icon overrides, and configurable top-bar animation settings. | P4V has display preferences, but not the same application personalization surface. | Capture appearance/theme settings and a visibly customized shell. |

## Practical Parity

| Workflow | B4U Current State | P4V Current State | Suggested Visual |
|----------|-------------------|-------------------|------------------|
| Depot and workspace browsing | Nav browses depot/workspace paths, exposes common file actions, supports status refresh, bookmarks, history/diff routing, sync actions, and context menus. | Depot and Workspace tabs are mature, including recent workspace refresh and unsynced-file visibility improvements. | Capture Nav with a file context menu open. |
| Pending changelist basics | Pending supports changelist creation/edit/delete, opened files, shelved files, move/reopen, shelve/unshelve, revert, resolve entry points, submit entry points, and review actions. | Pending tab is mature and remains the official baseline for opened files, shelves, submit, and review indicators. | Capture selected changelist with opened and shelved grids. |
| Shelving workflows | B4U supports shelving, unshelving, deleting shelved files, and diffing shelved content from Pending. | P4V has mature shelving and unshelving workflows. | Capture shelved file actions in Pending. |
| Sync/Get Latest/Get Revision | B4U supports get latest, get revision, preview-first sync totals, progress reporting, cancellation, and post-operation refresh. | P4V has mature Get Latest/Get Revision workflows and 2026.1 progress/cancellation improvements. | Capture sync progress with totals/cancel action. |
| Reconcile offline work | B4U documents reconcile as a cross-tool feature and routes reconcile-style workflows through its command/progress/refresh model. | P4V has mature reconcile offline work support. | Text-only unless there is a strong reconcile screenshot. |
| Resolve | Resolve provides a docked queue, safe/auto/yours/theirs/merge actions, batch selection, compare actions, output, and diagnostics. | P4V has mature resolve workflows and P4 Merge integration. | Capture Resolve queue with compare/action controls. |
| Submitted history and change details | B4U has docked History and Change Details tools with routes to Diff, Blame, Search, Undo, and file actions. | P4V has mature submitted changelist and file history views/dialogs. | Capture History beside Change Details. |
| Labels | Labels supports create/edit/clone/delete, tag/untag, preview-before-apply behavior, label file browsing, sync-to-label, and routes to Nav/History/Diff. | P4V has mature label tabs and dialogs. | Capture label list plus selected label file list/actions. |
| Streams daily workflow | Streams supports list/tree/graph views, filters, stream spec view/edit/create, stream checkout/edit actions, Work in this Stream, New Workspace, Show in Depot Tree, and merge/copy hints. | P4V has mature Streams tab and Stream Graph workflows. | Capture Streams tree or graph with Work in this Stream visible. |
| Workspaces | Workspaces lists clients, filters by owner, pages large sets, shows the current workspace, opens details, and switches active workspace. | P4V has mature workspace/client management. | Capture owner filter and current workspace indicator. |
| Users | Users lists users with pagination/filtering and can route selected user context into History. | P4V has user/spec views. | Capture Users grid with avatars/initials if available. |
| Bookmarks/favorites | Bookmarks stores frequently used paths and changelists for quick access. | P4V has favorite/bookmark-style navigation patterns. | Capture Bookmarks if it helps first-time users understand the tool. |
| Context menus | B4U has context-aware file, changelist, history, stream, label, and external-tool actions routed through workflow services. | P4V has mature context menus across its official views. | Capture one dense context menu that shows native and external-tool actions. |
| External diff/merge fallback | B4U has built-in Diff but still supports external diff/merge configuration where needed. | P4V supports P4 Merge and external diff/merge configuration. | Text-only or capture diff/merge settings. |
| Branch/integration basics | Merge & Copy combines branch spec browsing/editing, branch diff/preflight, and operation execution near Resolve and Command Log. | P4V has mature stream and classic branch/integrate/copy workflows. | Capture Merge & Copy with branch spec details and operation controls. |
| Revision investigation handoff | B4U Revision Graph can feed Change Details, Diff, Sync, Blame, and History. | P4V Revision Graph is more mature, but both clients support visual revision investigation at a practical level. | Capture B4U Revision Graph with a node action menu. |

## Known Gaps

| Area Where P4V Is Better | B4U Current State | Practical Guidance | Suggested Visual |
|--------------------------|-------------------|--------------------|------------------|
| Jobs | B4U does not currently have a first-class Jobs tool. | Use P4V for job search/query, job forms, job/changelist linkage, and job-related P4 Code Review context. | Text-only unless showing a future roadmap/gap page. |
| Deep Time-lapse View workflows | B4U has Blame for line ownership and changelist handoff, but it is not a Time-lapse replacement. | Use P4V Time-lapse for line aging, revision lifetimes, timeline visualization, image history, and heavy revision archaeology. | Capture B4U Blame only if explaining the lighter alternative. |
| Mature Revision Graph depth | B4U Revision Graph is useful for docked investigation and handoff, but it is not as deep as P4V's graph tooling. | Use P4V for advanced graph analysis, complex integration history visualization, labels/previews/details, and multiple graph windows. | Capture B4U Revision Graph only if the row should show what exists. |
| Advanced stream graph and stream administration | B4U has a functional Streams tool for daily browsing, spec work, switching, and hints. | Use P4V for the most mature Stream Graph workflows and advanced stream administration. | Capture B4U Streams graph if you want to show the current baseline. |
| Complex merge editing | B4U Resolve and Diff cover common inspection and batch decisions and can fall back to external merge tooling. | Use P4V/P4 Merge for complex interactive merge editing and edge-case resolve behavior. | Text-only or capture external merge configuration. |
| Classic branch-spec breadth | B4U routes branch-spec work through Merge & Copy, but does not attempt to mirror every mature P4V branch workflow. | Use P4V when branch-spec administration or unusual integrate/copy workflows exceed B4U's Merge & Copy surface. | Capture Merge & Copy only if paired with a limitation note. |
| Full custom-tool ergonomics | B4U supports external tools, P4V import, context placement, launcher placement, icons, and submit override. | Use P4V if you depend on its full custom-tool prompt, shortcut, refresh, and import/export ergonomics. | Text-only. |
| Official long-tail Perforce coverage | B4U focuses on the high-frequency developer loop and does not clone every official P4V screen. | Use P4V for edge-case specs, mappings, admin-adjacent workflows, and anything not yet surfaced in B4U. | Text-only. |
| P4V-specific team processes | B4U can import or recreate some workflows, but not every established P4V convention should be moved immediately. | Keep P4V available for team docs, training, scripts, and workflows that assume P4V behavior. | Text-only. |

## Screenshot Priorities

If only a few screenshots are captured, prioritize rows where the UI explains the value faster than text:

1. Change Groups
2. Document-style Diff
3. Selected-line revert
4. Code Review plus review-aware Diff
5. Command Log
6. Layout sidebar
7. Streams
8. Labels
9. Search planning
10. External tools / submit override

## P4V Baseline Used For This Page

This comparison is based on P4V 2026.1 documentation and the current B4U tool catalog. Relevant P4V baseline points include:

- P4V 2026.1 added unsynced workspace visibility, faster visible-workspace refresh, finer command cancellation, local-file-to-shelved-revision comparison, and more flexible stream filtering.
- P4V Time-lapse View provides interactive file history, revision browsing, line aging/change context, and image-history support.
- P4V Jobs workflows support job creation, job forms, Jobs tab browsing, and linking jobs to changelists.
- P4V streams are mature and include Streams tab/Stream Graph workflows, stream specs, stream types, stream hierarchy visualization, and merge/copy rules.
- P4V Revision Graph remains a separate mature graph window with integration history, details, labels, preview, navigator, and multiple graph support.
- P4V custom tools support Tools menu placement, applicable context menus, variables, prompts, shortcuts, refresh-on-completion, and import/export.
- P4V P4 Code Review integration supports request/update review workflows, badging, review id/state columns, and browser handoff.

Useful Perforce references:

- [P4V documentation](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/Home-p4v.html)
- [What's new in P4V 2026.1](https://help.perforce.com/helix-core/server-apps/p4v/2026.1/Content/P4V/whats-new-2026-1.html)
- [Manage jobs](https://help.perforce.com/helix-core/server-apps/p4v/2026.1/Content/P4V/branches.jobs.html)
- [Time-lapse View](https://help.perforce.com/helix-core/server-apps/p4v/2026.1/Content/P4V/advanced_files.timelapse.html)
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
- [Daily Perforce Workflow](workflows/daily-perforce.md)
- [Troubleshooting](troubleshooting/README.md)
