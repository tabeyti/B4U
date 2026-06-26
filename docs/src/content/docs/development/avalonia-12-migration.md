# Avalonia 12 Migration

Last updated: 2026-04-24

## Scope

This document records the migration work split across the previous local migration commit and the current follow-up commit. The goal was not just "make it compile on Avalonia 12", but to make the upgraded app behave correctly under Avalonia 12's dispatcher, test, and packaging model.

## What Changed

### Package and runtime baseline

- Main app packages moved to the Avalonia 12 line.
- The app now consumes `TreeDataGrid` 12.0.0 instead of the old `TreeDataGrid.Avalonia` package name.
- A repo-local `nuget.config` points at `./packages` so the checked-in TreeDataGrid package can be restored reliably.
- Test packages moved to `Avalonia.Headless.XUnit` and xUnit v3.

### UI-thread and dispatcher behavior

Avalonia 12 made some existing patterns more expensive or outright unsafe:

- `TreeDataGrid` selection models are dispatcher-affine, so tests that construct or mutate grid-backed sources must run on the Avalonia UI thread.
- Tool activation flows that kicked off async work directly from reactive subscriptions could interfere with tab activation and visual responsiveness.
- Theme access from background threads became a sharper edge.

The migration addressed this by:

- documenting and standardizing deferred async subscription dispatch via `Dispatcher.UIThread.Post`,
- adding `ToolViewModelBase.DeferredDispatchPriority` so tests can override the production background priority,
- hardening `ThemeResourceResolver` so off-thread callers fall back to `ThemeVariant.Default` instead of touching UI-owned state,
- adding `DispatcherLatencyMonitor` plus refresh timing logs to catch UI congestion regressions.

### Tool/view-model follow-up fixes

Several tools needed behavioral follow-up after the base package upgrade:

- `NavToolViewModel`
- `HistoryToolViewModel`
- `PendingViewModel`
- `CommandLogViewModel`

The important patterns in this follow-up were:

- defer refresh work until after dock activation completes,
- reduce `TreeDataGrid` churn with throttled collection/filter updates,
- keep rendering allocations down in custom controls such as `RibbonBackground`.

### Test infrastructure

The old headless test setup was not sufficient once the upgraded controls required a real Avalonia dispatcher context.

The new baseline is:

- `Avalonia.Headless.XUnit`
- xUnit v3
- `[AvaloniaFact]` for dispatcher-bound tests
- `TestApp.cs` module initialization for ReactiveUI
- `StubPerforceService` for tests that need a harmless `PerforceService` instance without shelling out

This is now the required pattern for tests that touch:

- `TreeDataGrid`
- view creation
- dispatcher scheduling
- ViewModels that create UI-thread-bound sources during construction

### Native bridge and build workflow

The native side was cleaned up alongside the Avalonia migration so the branch is reproducible:

- legacy batch scripts were replaced with `native/setup.ps1` and `native/build.ps1`,
- OpenSSL runtime DLLs are staged from vcpkg into `native/`,
- `B4U.Perforce.csproj` now links those runtime DLLs from `native/`,
- `native/README.md` documents the supported setup/build flow,
- old setup/build plan files that no longer describe the real workflow were removed.

## Operational Rules

If you touch code in the upgraded surfaces, keep these rules in mind:

1. Use compiled bindings and keep views passive.
2. Treat `TreeDataGrid` sources and selection models as UI-thread-bound.
3. Do not start async refresh work inline from activation subscriptions; defer it.
4. Use `[AvaloniaFact]` when a test constructs dispatcher-bound controls or sources.
5. Keep the local package feed and checked-in `TreeDataGrid` artifacts in sync if the package version changes.
6. Use the PowerShell native scripts, not the removed batch scripts.

## Files Worth Reading

- [AGENTS.md](../../../AGENTS.md)
- [../architecture.md](../architecture.md)
- [testing.md](testing.md)
- [../tools/tools.md](../tools/tools.md)
- [../../../native/README.md](../../../native/README.md)

## Remaining Risks

- Any new tool that refreshes on activation can reintroduce dispatcher stalls if it ignores the deferred-dispatch pattern.
- Test coverage still needs discipline: plain `[Fact]` is wrong for dispatcher-bound grid/view tests even if it sometimes appears to pass locally.
- If the local TreeDataGrid package is updated without also updating the checked-in package artifacts and docs, restore/build behavior will become confusing again.
