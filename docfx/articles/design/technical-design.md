# B4UTechnical Design Document

## Purpose and Scope

This document describes the architecture of the B4U desktop client (Avalonia 12, .NET 10) and sets conventions for building tools and commands consistently across the app.

---

## Application Purpose

B4Uis an alternative P4 client for users to interact with Perforce besides P4V. It aims to fill many shortcomings of P4V while providing a better UX, a more modern UI, and making things modular. It's made of tools that interact with each other, can be grouped into views, and can be extended by the user.

---

## Architecture Overview

### Key Components

| Component | Purpose |
|-----------|---------|
| `AppState` | Shared navigation/session context for cross-tool selections and connection metadata |
| Workflow services | Focused coordination for user-initiated mutations and cross-tool actions |
| `PerforceService` | Integration point for Perforce operations |
| `DragDropService` | Centralized drag-drop routing |
| `ConnectionManager` | Manages Perforce connections |
| `LayoutService` | Manages dock layouts |

### Layering

- **UI Layer**: Avalonia Views + XAML
- **Presentation Layer**: ViewModels (thin, bind and delegate to services)
- **Service Layer**: Business logic and coordination
- **Perforce Layer**: P4 API integration via native DLL

---

## Cross-Cutting Guidelines

### State and Reactivity
- `AppState` holds shared selections and session context
- Keep tool-owned data inside the owning ViewModel/service
- Subscribe to `AppState` in coordinator services or other tools when they need shared context changes

### Commands and Mutations
- User-initiated mutations go through focused workflow services such as `SyncWorkflowService`, `SubmitWorkflowService`, `ReconcileWorkflowService`, `UndoWorkflowService`, and `PendingFileWorkflowService`
- Tools and UI entry points should call the narrow service interface that owns the user-visible workflow
- Avoid duplicating Perforce calls in view code

### Perforce Integration
- Keep `PerforceService` free of UI concerns
- Tools should not call mutating P4 operations directly
- Read-only operations may be called by tools for display

### Drag and Drop
- Use `SimpleTreeDataGridDragBehavior` (drag source) and `DropTargetBehavior` (target)
- `IDragDropService` centralizes routing and drop-target registration
- Routing is type-based, not string ID-based

### Refresh and Performance
- Prefer targeted refresh over global reloads
- Use `ProgressQueueViewModel` for long-running tasks
- Make all Perforce calls async

### Error Handling
- Use `INotificationService` for user-facing errors
- Log exceptions with Serilog

---

## How to Add a New Tool

1. Create the ViewModel deriving from `ToolViewModelBase`
2. Create the View (XAML) and bind to your ViewModel
3. Add drag/drop behaviors if needed
4. Surface commands through the workflow service that owns the action
5. Use `AppState` for cross-tool selections and shared session context
6. Keep refresh targeted

---

## Conventions

- **Naming**: Tool VMs in `B4U/ViewModels/Tools/<ToolName>/`, Views in `B4U/Views/Tools/<ToolName>/`
- **Perforce commands**: Live in `PerforceServiceExtensions`
- **Mutations**: Owned by focused workflow services
- **State propagation**: Use `AppState` for shared context and explicit request/command flows for tool-owned data
- **Logging**: Use Serilog; wrap user-facing messages with `INotificationService`

---

## Glossary

- **Tool**: A feature-specific view/model set (e.g., Pending, Depot Tree, History, Diff)
- **Layout**: A user-defined arrangement of tools
- **Command**: A user operation that mutates Perforce state
- **Workflow**: A multi-step higher-level command
- **AppState**: Reactive navigation/session context shared across tools
- **External Tool**: A user-defined CLI program/script that integrates with B4U
