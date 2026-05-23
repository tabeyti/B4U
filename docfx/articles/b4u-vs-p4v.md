# B4U vs P4V

B4U and P4V both work with Helix Core. The difference is not that one knows Perforce and the other does not. P4V is the established general-purpose client, with broad coverage for day-to-day Perforce operations, streams, labels, jobs, branch mappings, Revision Graph, Time-lapse View, P4 Code Review integration, custom tools, logs, and an Activity Monitor.

B4U is built around a different bet: most developer time is lost between operations, not inside the Perforce command itself. It keeps the common working set of tools in one dockable shell, shares context between those tools, makes command activity easier to inspect, and lets you save different layouts for different modes of work.

This page focuses on practical differences. It should help you decide when B4U is the better daily client, when P4V is still the safer fallback, and how P4V workflows map to B4U.

## Summary

Use B4U when you spend a lot of time moving between pending work, diffs, reviews, search, history, resolve, and command output. Use P4V when you need the broadest official client coverage, mature stream/label/job workflows, or a P4V-specific workflow your team already depends on.

The strongest B4U advantages are:

- Multiple saved connections and workspace switching inside one application shell.
- User-defined layouts for different work modes.
- Dockable tools that route context to each other instead of forcing a chain of separate windows and dialogs.
- Integrated Diff, Blame, Code Review, Search, Pending, Resolve, Revision Graph, and Command Log workflows.
- Local change groups for organizing many active pending changelists.
- Perforce and Swarm command visibility in one dedicated diagnostic tool.
- External tool integration that can import P4V custom tools and override submit when a team requires a custom submit path.

## Direct Comparison

| Area | P4V | B4U | Practical Difference |
|------|-----|-----|----------------------|
| Application model | Opens a main window for a connection and uses a three-pane layout with tabs, dialogs, tear-offs, Log, Dashboard, and Activity Monitor. | Uses a single dockable workflow shell with saved connections, workspace switching, tool launcher, tool switcher, and saved layouts. | B4U is better when you want one shaped workspace that changes with the task instead of managing several independent client windows. |
| Connection workflow | Supports recent and favorite connections; opening a connection displays a new P4V main window. | Keeps saved connections in the app and switches the active connection from the header, tray, or connection manager. | B4U is faster for people who bounce between projects, users, workspaces, or servers during the day. |
| Layouts | Supports pane/tab visibility, toolbar/address bar docking, and tear-off views. | Saves named Dock.Avalonia layouts with their own tool arrangement, icon, color, default flag, and per-layout dock JSON. | B4U can keep separate layouts for coding, reviewing, resolving, investigating history, or integration work. |
| Tool routing | Many workflows move through tabs, modal dialogs, external viewers, or separate utility windows. | Tools are dockable and designed to hand off context: Pending to Diff/Resolve/Review, Search to History/Change Details, Revision Graph to Diff/Blame/History, and Command Log beside any operation. | B4U reduces the number of times you manually re-find the same file, changelist, or review in another view. |
| Pending changelists | Mature Pending tab for opened files, shelves, review badges, submit, and related actions. | Pending tool adds local change groups, unified grouped/ungrouped display, opened and shelved file grids, filtering, pagination, and review/status actions. | B4U is stronger when you carry many active changelists and need to bucket them by feature, fix, experiment, or integration. |
| Diff workflow | Supports diff workflows and P4 Merge integration; P4V 2026.1 added local-file-to-shelved-revision comparison. | Built-in docked Diff tool with document tabs, snapshot tabs, syntax highlighting, hunk navigation, and routes from Pending, Code Review, History, and Change Details. | B4U keeps normal code inspection inside the client instead of making diff state feel disposable or detached. |
| Blame/line history | Time-lapse View is powerful and includes line aging, lifetimes, direct/branch history modes, and revision navigation. | Blame is a focused annotate tool with syntax-highlighted source, grouped attribution gutter, preview and snapshot tabs, and changelist handoff. | P4V Time-lapse remains deeper for timeline visualization; B4U is simpler when you want quick line ownership tied back into the rest of the workflow. |
| Code review | P4 Code Review integration can request/update reviews, show review state/id columns, badge changes, and open reviews in the browser. Review discussion still lives primarily in P4 Code Review. | Code Review tool lists reviews, opens review documents, shows files/activity/participants/versions/projects, supports comments, replies, reactions, voting, and state transitions, with open-in-Swarm as fallback. | B4U is better when review is part of the desktop workflow and you want review files, discussion, and diffs close together. |
| Search | P4V provides search/filter capabilities across tabs and specs. | Search is a dedicated docked changelist search tool with ID/range/path/user/client/status/description filters, plan/cost summary, result grid, and handoff to History or Change Details. | B4U makes broad or expensive searches more explicit before they run. |
| Resolve | Mature resolve workflows and integration with P4 Merge. | Dedicated docked Resolve tool with queue, batch actions, compare actions, command output, and interactive resolve cancellation/revert behavior. | B4U keeps the resolve queue, decisions, comparisons, and output visible together. Advanced merge editing can still require an external merge tool. |
| Sync and reconcile | P4V has Get Revision/Get Latest workflows and 2026.1 progress improvements. | Sync and reconcile run through shared progress infrastructure, native progress callbacks where available, preview-first sync totals, cancellation, and post-operation refresh plans. | B4U puts long-running operations in a consistent progress model instead of hiding details behind one-off dialogs. |
| Command visibility | Log tab, log preferences, and Activity Monitor show P4V command activity and can cancel operations. | Command Log is a full dockable tool for Perforce and Swarm activity with status, timing, connection, output, errors, filters, copy helpers, and cancellation for supported running Perforce commands. | P4V has caught up on operation visibility; B4U's advantage is keeping Perforce and Swarm diagnostics searchable and docked beside the work. |
| External tools | Mature custom tools, variables, prompts, shortcuts, refresh-on-completion, context menu placement, import/export. | External tools can be managed in-app, imported from P4V, shown in supported context menus and the launcher, use icons, receive selected context, and replace B4U submit through submit override. | P4V is still broader for custom-tool ergonomics; B4U has a stronger team-workflow hook through submit override. |
| Revision graph | Official Revision Graph can show integration history, filters, highlighting, details, and multiple graph windows. | Docked Revision Graph focuses on direct handoff from nodes to Change Details, Diff, Sync, Blame, and History. | P4V remains the reference graph viewer; B4U is useful when graph investigation should feed directly into other tools. |
| User identity | Users list and user-oriented tabs are available in P4V. | B4U adds avatars from configured providers where available, plus generated initials fallback, and uses that identity system in user-facing surfaces. | B4U makes user-heavy review and investigation views easier to scan. |
| Breadth | Official client with long-running coverage across files, streams, labels, jobs, branch mappings, admin-adjacent tools, P4 Merge, and P4 Admin. | Focuses on developer workflow surfaces first: pending, diff, review, search, history, resolve, command diagnostics, layouts, and context routing. | P4V is still the baseline for edge-case breadth. B4U is the client for the high-frequency developer loop. |

## Where B4U Has A Real Edge

### Layouts For Different Work Modes

P4V lets you show, hide, tear off, and arrange parts of the client. B4U goes further by treating layout as a first-class workflow object.

A layout can capture a complete arrangement of docked tools, then appear in the left layout sidebar and tool switcher. That means you can keep one layout for daily pending work, another for review, another for history investigation, and another for large resolves or integrations.

This is not cosmetic. It matters because the best arrangement for reviewing a Swarm change is not the best arrangement for resolving a branch merge, and neither is the best arrangement for browsing history.

### Cross-Tool Context

B4U tools are designed to pass useful context to each other:

- Pending can open Diff, Resolve, or Code Review for the selected changelist or file.
- Code Review uses the same in-app diff surface for review files.
- Search results can open Change Details or feed History.
- Revision Graph nodes can open related changelists, diffs, blame, sync, or history views.
- Command Log can stay visible while the operation you are diagnosing is still running.

That routing is the main product argument. B4U is not trying to make every operation look new. It is trying to remove the repeated "find the same thing again in another window" step.

### Pending Work Organization

P4V is solid for ordinary pending changelists. B4U adds a local organization layer on top: change groups.

Change groups let you place pending changelists into named, persistent local buckets scoped to the active connection and workspace. This helps when your pending tab has stopped representing one task and has become a stack of feature work, fixes, experiments, partial integrations, and shelf-only work.

Groups do not change Perforce server state. They are a local client organization feature, which is exactly why they can be used freely without affecting teammates.

### Review Without Leaving The Client

P4V integrates with P4 Code Review, especially for creating or updating reviews and showing review state. The actual review conversation is still usually browser-first.

B4U's Code Review tool is meant to keep more of that workflow in the desktop client: review lists, review details, versions, changed files, activity, participants, comments, replies, reactions, votes, and state transitions. When B4U does not expose a server-side view yet, the open-in-Swarm action remains the escape hatch.

The practical benefit is not "B4U replaces every Swarm page." The benefit is that review inspection can sit beside Diff, Pending, Command Log, and the rest of your Perforce context.

### Command Diagnostics

P4V's Log and Activity Monitor are useful, and P4V 2026.1 improved active-command cancellation. B4U still has a meaningful advantage for mixed Perforce and Swarm troubleshooting because Command Log is a dockable diagnostic surface rather than a bottom-pane utility.

It tracks command text, status, duration, connection, output, errors, and warning details. It can switch between Perforce and Swarm command streams, filter the visible entries, copy useful diagnostic data, and request cancellation for supported running Perforce commands.

For normal users this means fewer mystery failures. For engineers debugging a workflow or server integration, it means less guesswork.

### Search With Cost Awareness

Large depots punish vague searches. B4U's Search tool makes scope explicit through fields for changelist ID, range, path, user, client, status, and description. It also shows a plan/cost summary before execution.

That is a small feature with a large practical effect: it nudges users toward bounded searches and makes potentially expensive queries visible before they hit the server.

### Team-Specific Submit Flows

P4V custom tools are mature and broad. B4U's important addition is submit override.

If a team has a required wrapper around submit, such as validation, build gating, ticket checks, or a custom preflight, B4U can route submit through a configured external tool instead of its native submit workflow. The tool receives changelist and connection context and is responsible for the real submission.

This is intentionally explicit. It lets a team make the client match the policy instead of relying on everyone to remember the correct external step.

## Where P4V Is Still Stronger

B4U is not a full P4V clone, and pretending otherwise would be wrong.

Use P4V when you need:

- The broadest official client coverage across streams, labels, jobs, branch mappings, remote mappings, and admin-adjacent workflows.
- The mature P4V Revision Graph or Time-lapse View feature set.
- P4 Merge behavior that B4U does not expose directly yet.
- P4V custom-tool features that B4U has not matched, such as the full prompt/shortcut/import-export ergonomics.
- A P4V-specific process your team already depends on and has not recreated in B4U.
- A server-side P4 Code Review or Swarm screen that B4U does not expose yet.

The intended migration path is pragmatic: use B4U for the high-frequency developer loop, and keep P4V available for workflows where its breadth or official tooling is still better.

## Practical Migration Map

| If You Do This In P4V | Use This In B4U |
|-----------------------|-----------------|
| Open recent or favorite connections | Header connection selector, tray connection switcher, or connection manager |
| Import existing P4V connection setup | Onboarding or connection manager import |
| Browse depot or workspace files | [Nav](tools/nav.md) |
| Manage pending changelists and opened files | [Pending](tools/pending.md) |
| Organize many active pending changelists | [Change Groups](features/change-groups.md) inside Pending |
| Inspect submitted history | [History](tools/history.md) and [Change Details](tools/change-details.md) |
| Diff workspace, submitted, or shelved content | [Diff](tools/diff.md) |
| Keep multiple diffs available | Diff snapshot tabs |
| Request or inspect reviews | [Code Review](tools/code-review.md) and [Swarm Integration](features/swarm.md) |
| Investigate line ownership | [Blame](tools/blame.md) |
| Use Time-lapse View for timeline-heavy analysis | Keep using P4V Time-lapse View |
| Resolve conflicts | [Resolve](tools/resolve.md) |
| Search changelists | [Search](tools/search.md) |
| Track command output and failures | [Command Log](tools/command-log.md) |
| Run custom tools | [External Tools](features/external-tools.md) |
| Enforce a custom submit wrapper | External tool submit override |
| Arrange the client for different tasks | [Layouts](features/layouts.md) and the layout sidebar |
| Inspect revision relationships | [Revision Graph](tools/revision-graph.md) |

## P4V Baseline Used For This Comparison

This comparison assumes P4V 2026.1 behavior as documented by Perforce, including the three-pane layout, Log tab, Activity Monitor, recent/favorite connections, P4 Code Review integration, custom tools, Revision Graph, Time-lapse View, and 2026.1 workspace/cancellation/diff progress improvements.

Useful Perforce references:

- [P4V documentation](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/Home-p4v.html)
- [Navigate P4V](https://help.perforce.com/helix-core/server-apps/p4v/2026.1/Content/P4V/using.navigating.html)
- [What's new in P4V 2026.1](https://help.perforce.com/helix-core/server-apps/p4v/2026.1/Content/P4V/whats-new-2026-1.html)
- [Integration with P4 Code Review](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/chapter.swarm.html)
- [Configure custom tools](https://help.perforce.com/helix-core/server-apps/p4v/current/Content/P4V/advanced_options.custom.html)

## Related Help

- [Core Concepts](core-concepts.md)
- [Tools Overview](tools/README.md)
- [Features and Settings](features/README.md)
- [Daily Perforce Workflow](workflows/daily-perforce.md)
- [Troubleshooting](troubleshooting/README.md)
