# Streams Phase 3 Handoff (2026-05-27)

This file is a continuation handoff for Stream integration Phase 3.

## Completed in this session

- Added stream workspace behavior settings:
  - `B4U/Configuration/StreamWorkspaceSettings.cs`
  - `UserSettings.StreamWorkspaces` (with clone support)
- Added Perforce helper for stream-bound workspaces:
  - `PerforceServiceExtensions.Workspace.StreamWorkspacesAsync(stream)` using `p4 clients -S <stream>`
- Added stream workspace workflow service:
  - `IStreamWorkspaceService`
  - `StreamWorkspaceService`
  - registered in `WorkflowRegistrations`
- Added `IStreamService.SwitchStreamAsync(StreamSwitchRequest)` and implementation.
- Extended Streams tool actions:
  - `Work in this Stream`
  - `New Workspace`
  - `Show in Depot Tree`
  - wired to context menu and command descriptors.

## Current behavior details

- 2026-06-10 metro graph update:
  - Streams graph mode now uses `B4U/Controls/StreamMetroGraphControl.cs`, a first-party pan/zoom metro-map renderer for stream relationships.
  - The Streams ViewModel keeps its existing `GraphNodes`/`GraphEdges` collections and renders them directly, with no lane-graph projection in the Streams tool.
  - Graph mode now chooses a directed focus context by default: selected stream, workspace stream, visible mainline, then first visible stream.
  - Stream graph selection no longer auto-loads merge/copy hints with `p4 istat`; the details panel shows cheap selected-stream context instead.
- 2026-06-10 lane graph diagnostics update:
  - Settings > Performance now has a `Lane graph diagnostics` toggle. `B4U_LANE_GRAPH_DIAGNOSTICS=1` also enables the process-level diagnostics at startup.
  - Streams graph selection logs through the normal Streams tool logger.
  - Streams graph selection no longer rebuilds a lane graph projection; selected-node visuals are updated directly by the metro graph control.
  - The Streams metro graph includes a lower-right minimap for jumping around large stream maps.
  - Lane graph edge style changes are applied to existing edge visuals so selected stream highlighting updates without a full graph reload.
- `Work in this Stream` behavior is driven by `UserSettings.StreamWorkspaces.WorkInStreamBehavior`:
  - `Ask`: confirmation dialog chooses reuse vs different workspace.
  - `ReuseCurrentWorkspace`: calls `p4 switch` via `IStreamService.SwitchStreamAsync`.
  - `UseDifferentWorkspace`: tries stream workspaces (`clients -S`), filters to current user.
    - one workspace: switches active workspace.
    - none: opens create-workspace dialog, binds stream, saves, then switches to newest matching workspace.
    - many: asks user to choose in Workspaces tool (warning only for now).

## Phase 3 completion status

Phase 3 is complete for the planned core scope:

- stream workspace behavior settings model is in place and persisted (`UserSettings.StreamWorkspaces`)
- workspace workflow service exists and is registered
- stream-bound workspace discovery via `clients -S` is integrated
- `p4 switch` flow is integrated through stream workflow
- Streams tool actions are wired:
  - `Work in this Stream`
  - `New Workspace`
  - `Show in Depot Tree`

## Follow-ups carried forward

These were originally listed under remaining Phase 3 work, but are now explicit follow-ups:

- Add UI in Settings dialog for stream workspace behavior/options:
  - `WorkInStreamBehavior`
  - `NoSyncOnSwitch`
  - `AllowUnrelatedOnSwitch`
- Improve multi-workspace selection path:
  - add picker dialog instead of warning-only fallback.
- Validate stream switch flow against real server edge cases:
  - numbered changelist blocking behavior
  - unrelated stream switch messaging.
- Consider refresh coordination after stream workspace switch:
  - currently Streams tool refreshes itself; broader tool refresh could be centralized if needed.

Recommended ownership:

- Keep settings UI and multi-workspace picker in the next stream UX pass (can land alongside early Phase 4 graph work if desired).
- Keep switch edge-case validation in functional/manual verification checklist.

## Suggested next commands

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
$env:AVALONIA_TELEMETRY_OPTOUT='1'
dotnet test B4U.Tests\B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts= --filter "FullyQualifiedName~StreamsToolViewModelTests|FullyQualifiedName~StreamsToolViewTests|FullyQualifiedName~StreamApiTests|FullyQualifiedName~SettingsDialogViewModelTests"
```
