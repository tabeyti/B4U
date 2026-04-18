# B4UTools Documentation

This section contains documentation for each tool in the B4Uapplication.

For the shared tool model, launcher bar, and tool switcher behavior, see [Tools Overview](tools.md).

## Tools Index

| Tool | Description | Singleton |
|------|-------------|-----------|
| [Nav](nav.md) | Depot and workspace tree browser | Yes |
| [Pending](pending.md) | Pending changelists with grouping | Yes |
| [History](history.md) | File/directory revision history | Yes |
| [Diff](diff.md) | Side-by-side diff viewer | Yes |
| [Blame](blame.md) | Per-line changelist attribution | Yes |
| [Change Details](change-details.md) | Submitted changelist details | Yes |
| [CommandLog](command-log.md) | P4 command execution log | Yes |
| [Search](search.md) | Changelist search | Yes |
| [Workspaces](workspaces.md) | Workspace browser and switcher | Yes |
| [Users](users.md) | User browser | Yes |
| [Bookmarks](bookmarks.md) | Quick access bookmarks | Yes |
| [Resolve](resolve.md) | File conflict resolution | Yes |
| [Branches](branches.md) | Branch specifications (planned) | Yes |

## Architecture

All tools follow the same architectural pattern:

1. **ViewModel**: Extends `ToolViewModelBase` in `B4U/ViewModels/Tools/`
2. **View**: Extends `ReactiveUserControl<TViewModel>` in `B4U/Views/Tools/`
3. **Registration**: Lazy singleton in `App.axaml.cs`
4. **View Mapping**: Entry in `ViewLocator.cs`
5. **Dock Integration**: Added to layout in `DockFactory.cs`

## Adding a New Tool

See [Adding a Tool](../development/adding-a-tool.md) for step-by-step instructions.

## Tool Interactions

Tools communicate through:
- **AppState**: Shared navigation/session context (`B4U/State/AppState.cs`)
- **CommandRelayManager**: Cross-tool orchestration (`B4U/Services/CommandRelayManager.cs`)
- **Services**: Business logic via DI-injected services
