# B4U vs P4V

B4U and P4V both work with Helix Core, but they are built around different assumptions. 

P4V is the established general-purpose Perforce desktop client and was built around the assumption that time stopped in 2005. B4U is a workflow client: it keeps related tools in one application shell, lets you shape that shell around the way you work, and tries to reduce the number of times you have to leave the app to diff, review, search, resolve, or diagnose a Perforce operation.

Use this page to understand where B4U is intended to be better, where it is still catching up, and how common P4V workflows map to B4U tools.

## Where B4U Is Different

### Multi-Connection Workflow

P4V is usually centered around one active connection per instance of the tool. B4U keeps multiple saved connections in the same application instance and lets you switch between them at will.

This matters when you move between projects, streams, users, clients, or servers during the day. Switching connections resets connection-scoped tools and keeps the rest of the application shell available, instead of treating every connection as a separate client session.

B4U can also import connection settings from P4V during onboarding or from the connection manager.

### Tool-Based Design

B4U is organized around tools rather than fixed tabs and nested dialog chains.

Tools are dockable, reusable surfaces for tasks such as Pending, Diff, Code Review, Search, Resolve, Blame, History, and Command Log. The goal is that a workflow can move from one tool to another without losing context:

- Pending can open a file in Diff, start a resolve flow, or jump to a related review.
- Code Review can show review files through the same diffing surface used elsewhere.
- Search results can hand off to History or Change Details.
- Command Log can stay visible while another tool runs Perforce or Swarm operations.

Not every handoff is complete yet, but the product direction is explicit: tools should work together, not behave like isolated windows.

### Layouts And Customization

Layouts are one of B4U's biggest differences from P4V. A layout is a named arrangement of tools, docks, and visibility that appears in the side navigation and tool switcher.

Use layouts for different modes of work:

- Daily pending work with Pending, Diff, and Command Log visible.
- Review work with Code Review and Diff side by side.
- Investigation work with Search, History, Change Details, Blame, and Revision Graph.
- Large integration work with wide file grids and resolve tools.

Layouts are persisted as configuration and are intended to be transferable between B4U instances or shipped with the binary when a team wants standard layouts.

B4U also supports broader UI personalization than P4V:

- Multiple themes, including dark, light, and aqua variants.
- Customizable top-bar animation, including selectable animation styles and tweakable parameters.
- Customizable tool icons.
- Layout-specific tool placement instead of a single global shell arrangement.

### Built-In Diffing

P4V can launch external diff tools and provides basic comparison workflows. B4U treats diffing as a first-class editor surface.

The [Diff tool](tools/diff.md) is designed to be useful enough that you do not need to leave B4U for normal review and change inspection. It supports document tabs, syntax highlighting, change navigation, snapshot tabs, and selective line-oriented workflows such as line reverting where supported.

B4U still supports external diff viewers, but the built-in Diff tool is the preferred path for day-to-day work because it is integrated with Pending, Code Review, History, Change Details, and other tools.

### Code Review

P4V users often move into Swarm or another browser-based review system for code review. B4U includes a [Code Review tool](tools/code-review.md) that aims to replace that context switch, or at minimum sit beside Swarm as a desktop companion.

The review tool is built around the same integrated workflow model as the rest of B4U:

- Review files open through the in-app diff surface.
- Pending work can jump to related review state.
- Review activity, comments, reactions, participants, votes, and state transitions live in the app.
- Review discussion can stay close to the file content being reviewed.

The tool is still moving toward full Swarm parity. When server-side review features are not exposed in B4U yet, use the open-in-Swarm action as the fallback.

### Blame

B4U includes a [Blame tool](tools/blame.md) built around the same syntax-highlighted editor foundation as Diff. The intent is to make attribution and file-history investigation feel like part of the same code-reading workflow, not a separate utility window.

### Search

P4V search workflows can be powerful, but they often require you to know which view or command shape is safe for the size of the depot.

B4U's [Search tool](tools/search.md) is built to be more explicit about scope and cost. It supports structured changelist searching by ID, range, path, user, client, status, and description, and it explains expensive or broad searches before running them.

The goal is comprehensive search that is performance-aware by default, especially on large depots.

### Pending Changelist Organization

B4U's [Pending tool](tools/pending.md) supports local changelist groups. Groups let you bucket changelists into named sections with descriptions and colors, which is useful when you have many active changes or are juggling feature work, fixes, experiments, and integrations.

Large file lists are also handled with filtering and pagination so thousands of files remain manageable instead of turning the Pending view into a slow flat list.

### Resolve

B4U's [Resolve tool](tools/resolve.md) is intended to make conflict resolution less modal and easier to reason about. It keeps the queue, available actions, compare options, and command output in one docked tool, with support for batch actions when appropriate.

Advanced merge editing may still depend on external tools, but B4U tries to make the decision workflow clearer before you hand off to a merge editor.

### Command Visibility And Cancellation

P4V has log output. B4U has a dedicated [Command Log tool](tools/command-log.md) for Perforce and Swarm activity, including command status, timing, output, filtering, details, and operation cancellation where the running workflow supports it.

This is useful for troubleshooting, but it is also useful during normal work: you can keep command activity visible while submits, searches, reviews, resolves, or refreshes are running.

### External Tools

P4V calls these custom tools. B4U extends the idea with deeper placement and routing options.

External tools can be registered for specific context menus, navigation surfaces, or toolbar/sidebar entry points. They can also replace selected core operations, such as Submit, when a team has a required wrapper or preflight flow.

External tools can use their own app icon or select from B4U's internal icon provider.

### User Identity

B4U supports user avatars from the configured P4 Code Review or Swarm server, with Gravatar and generated initials fallback behavior. This gives user-heavy surfaces such as reviews, users, and activity views clearer visual identity than plain usernames alone.

## Practical Migration Map

| If You Do This In P4V | Use This In B4U |
|-----------------------|-----------------|
| Manage connections and workspaces | Top-bar connection selector, connection manager, and onboarding import |
| Browse depot or workspace files | [Nav](tools/nav.md) |
| Manage opened files and changelists | [Pending](tools/pending.md) |
| Organize many pending changelists | Pending changelist groups |
| Inspect submitted history | [History](tools/history.md) and [Change Details](tools/change-details.md) |
| Review file diffs | [Diff](tools/diff.md) |
| Keep several diffs open | Diff document tabs and snapshots |
| Review Swarm changes | [Code Review](tools/code-review.md) |
| Investigate file ownership | [Blame](tools/blame.md) |
| Resolve conflicts | [Resolve](tools/resolve.md) |
| Search for changelists | [Search](tools/search.md) |
| Track command output | [Command Log](tools/command-log.md) |
| Customize custom tools | B4U external tools |
| Arrange the client for different workflows | Saved layouts and the layout sidebar |

## When P4V May Still Be The Right Tool

B4U is not a full P4V clone. Some workflows are still incomplete, and some advanced Perforce operations may remain better served by P4V, the command line, or Swarm until the corresponding B4U tool reaches parity.

Use P4V or another external tool when:

- A B4U tool page lists the behavior as a current limitation.
- You need a server-side Swarm feature that B4U does not expose yet.
- You need an advanced visual merge editor beyond B4U's current resolve workflow.
- Your team depends on a P4V-specific custom workflow that has not been recreated as a B4U external tool.

## Related Help

- [Core Concepts](core-concepts.md)
- [Tools Overview](tools/README.md)
- [Daily Perforce Workflow](workflows/daily-perforce.md)
- [Troubleshooting](troubleshooting/README.md)
