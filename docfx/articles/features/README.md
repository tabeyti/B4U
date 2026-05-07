# B4UFeatures Documentation

This section contains documentation for cross-cutting features in the B4Uapplication.

## Features Index

| Feature | Description | Status |
|---------|-------------|--------|
| [Authentication](authentication.md) | Automatic password handling and ticket-based auth | Implemented |
| [Change Groups](change-groups.md) | User-defined changelist groupings | Implemented |
| [Context Menus](context-menus.md) | Dynamic context menu system | Implemented |
| [Drag and Drop](drag-drop.md) | Drag-drop operations across tools | Implemented |
| [Layouts](layouts.md) | Named dock layouts with per-layout persistence and switching | Implemented |
| [Reconcile Offline Work](reconcile.md) | Preview and apply offline edits, adds, deletes, and move pairs | Implemented |
| [Syncing](syncing.md) | Get Latest and Get Revision operations | Planned |
| [External Tools](external-tools.md) | Custom external tool integration | Planned |
| [Dialog System](dialog-system.md) | Ursa-based dialog framework | Implemented |
| [Swarm Integration](swarm.md) | Helix Swarm code review integration | Implemented |
| [Tool Settings](tool-settings.md) | Per-tool settings framework | Implemented |
| [Top-Bar Animation](top-bar-animation.md) | Runtime shader-backed header animation settings | Implemented |

## Architecture

Features are implemented through:
- **Services**: Business logic in `B4U/Services/`
- **Workflow services**: Focused cross-tool coordination
- **AppState**: Shared navigation/session context
- **Configuration**: Settings persistence in `usersettings.json`, `appsettings.json`
