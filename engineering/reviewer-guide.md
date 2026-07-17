# Reviewer Guide

This guide is for people evaluating B4U source from a portfolio, architecture, or hiring perspective.

## What This Project Is

B4U is a modern Avalonia desktop client for Perforce workflows. It explores a faster and more integrated alternative to P4V with dockable tools, connected navigation, Swarm code review integration, command telemetry, large-list handling, and workflow-focused Perforce operations.

The app is not a runtime AI product. The AI story is about engineering process: the repository uses agent instructions, local conventions, repeatable scripts, and validation gates to make AI-assisted development safer and less context-heavy.

## Current Evidence Baseline

The safe reviewer path was verified on 2026-07-16:

- `.\scripts\b4u.ps1 -Task Build -Project App`: 0 warnings, 0 errors.
- `.\scripts\b4u.ps1 -Task Test`: 819 passed, 0 failed.

The test command excludes `Category=Functional`; it does not claim to replace
live Perforce or Swarm validation.

## Fast Reading Path

1. Read the root `README.md` for product intent and setup.
2. Read [Architecture Overview](architecture.md) for project boundaries and major services.
3. Use [Dependency Map](dependency-map.md) for a visual pass through layers, tool wiring, Perforce, Swarm, context menus, and validation.
4. Skim the root `AGENTS.md` to understand the AI-assisted engineering rules.
5. Read [Testing For Reviewers](testing-for-reviewers.md) to understand safe checks versus live infrastructure checks.
6. Inspect `B4U.Perforce/PerforceService.cs` and `B4U.Perforce/Extensions/` for the Perforce boundary.
7. Inspect one representative slice from the list below.
8. Inspect `B4U/Services/Workflows/` to see how cross-tool actions are being extracted from ViewModels.

## Best Code Slices To Inspect

These paths give a reviewer useful signal without requiring a full read of the application:

- **Perforce command boundary**: `B4U.Perforce/PerforceService.cs`, `B4U.Perforce/Extensions/`, `B4U.Perforce/Records/`, and parser tests. This shows typed command modeling, parsing, telemetry, authentication retry, and native progress integration.
- **Workflow orchestration**: `B4U/Services/Workflows/SubmitWorkflowService.cs`, `SyncWorkflowService.cs`, `ReconcileWorkflowService.cs`, `UndoWorkflowService.cs`, and `RefreshCoordinator`. This shows how cross-tool operations are moving out of large ViewModels.
- **Dialog decomposition**: `B4U/Services/DialogService.cs`, `B4U/Services/Dialogs/DialogFacade.cs`, and the focused coordinators under `B4U/Services/Dialogs/`. This shows the current split between raw Ursa hosting, stable app-facing dialog API, and feature-specific dialog construction.
- **Swarm/code review**: `B4U/Services/CodeReviewService.cs`, `B4U/Services/Tools/SwarmService.cs`, and `B4U/ViewModels/Tools/CodeReview/`. This shows a differentiated product area beyond standard Perforce file operations.
- **Search to navigation handoff**: `B4U/ViewModels/Tools/SearchToolViewModel.cs` and `B4U/Services/Base/IToolNavigationService.cs`. This is a smaller slice for query state, result projection, and connected navigation.

## What To Look For

Strong signals:

- Clear separation between UI, ViewModels, workflow services, and Perforce integration.
- Typed Perforce records and centralized parsing.
- Command logging, authentication retry, native progress callbacks, and diagnostic capture/replay.
- Broad tests across parsers, ViewModels, workflow services, Avalonia Headless, and live functional scenarios.
- Explicit AI-agent instructions that reduce repeated explanation and local convention drift.

Known tradeoffs:

- Some ViewModels and services are still large because the app grew quickly across many Perforce workflows.
- Some framework lifecycle boundaries still use service location.
- Some code-behind files contain view integration glue that should stay clearly separated from business logic.
- `IDialogService` remains intentionally broad as a compatibility facade, even though dialog implementation now lives in smaller coordinators.

## AI-Assisted Development

The repository uses AI assistance as a constrained engineering workflow:

- `AGENTS.md` contains global architecture rules.
- `agents/AGENTS_*.md` files are loaded only for the area being changed.
- Repetitive tasks have checklists for adding tools, services, AppState properties, and Perforce APIs.
- `scripts/b4u.ps1` gives agents and humans one build/test entry point.
- Functional tests and diagnostic replay reduce the need to repeatedly describe external Perforce or Swarm state in prompts.

That structure is intended to reduce token use and improve consistency across repeated implementation sessions.

## Safe Local Checks

Use the repository script rather than raw `dotnet` commands:

```powershell
.\scripts\b4u.ps1 -Task Build -Project App
.\scripts\b4u.ps1 -Task Test
```

The default test command excludes functional tests. Functional tests require a seeded live Perforce or Swarm environment and should not be run as a casual reviewer check.

## Suggested Discussion Questions

- How does B4U isolate Perforce command execution from UI logic?
- Which workflow services replaced direct ViewModel orchestration?
- What parts of the app still need decomposition?
- How does the project distinguish fast deterministic tests from live infrastructure validation?
- What agent-guide rules most reduce AI-assisted development drift?
