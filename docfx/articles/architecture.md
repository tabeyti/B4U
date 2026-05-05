# Architecture Overview

B4Ufollows a strict layered architecture with MVVM and SOLID principles at its core.

## Layering

```
┌─────────────────────────────────────────────────────────┐
│  UI Layer (Avalonia Views + XAML)                       │
│  - Visual composition only                              │
│  - No code-behind logic                                 │
├─────────────────────────────────────────────────────────┤
│  Presentation Layer (ViewModels)                        │
│  - State, commands, reactive composition                │
│  - UI-framework agnostic and testable                   │
├─────────────────────────────────────────────────────────┤
│  Domain/Services Layer                                  │
│  - Business logic, parsing, validation                  │
│  - Cross-tool coordination                              │
├─────────────────────────────────────────────────────────┤
│  Infrastructure Layer                                   │
│  - File system, persistence                             │
│  - Perforce integration                                 │
└─────────────────────────────────────────────────────────┘
```

## Project Structure

### B4U/ (Main Application)

| Folder | Purpose |
| --- | --- |
| `ViewModels/` | All ViewModels, including `Tools/` subfolder |
| `Views/` | All XAML Views, mirroring ViewModel structure |
| `Services/` | Service implementations |
| `Services/Base/` | Service interfaces |
| `State/` | `AppState.cs` - shared navigation/session context |
| `Configuration/` | Settings classes |
| `Models/` | Data models |
| `Behaviors/` | Avalonia behaviors |
| `Converters/` | Value converters |

### B4U.Core/

Shared utilities and extensions used across projects.

### B4U.Perforce/

| Folder | Purpose |
| --- | --- |
| `Records/` | P4 command response records |
| `Extensions/` | `PerforceServiceExtensions.*.cs` - P4 API methods |
| `Models/` | Perforce-specific models |

## Key Components

### AppState

`B4U/State/AppState.cs` is a DI singleton containing shared navigation/session context:

```csharp
// Example properties
[Reactive] private string? _currentDepotPath;
[Reactive] private FStatRecord? _activeFileRecord;
[Reactive] private InfoRecord _userInfo;
```

Tools subscribe via `WhenAnyValue` to react to shared selections and session changes.
Tool-specific result sets stay in the owning ViewModel or service.

### Workflow Services

Cross-tool orchestration is split across explicit workflow services under `B4U/Services/Workflows/`:

- `ToolNavigationService` owns show/open flows between tools.
- `FileOpenService` owns opening depot and local files.
- `PendingFileWorkflowService` owns pending-file prompts before file operations.
- `SyncWorkflowService`, `SubmitWorkflowService`, `ReconcileWorkflowService`, and `UndoWorkflowService` own long-running Perforce workflows.
- `ResolveWorkflowService` and `BookmarkWorkflowService` own focused tool launch and bookmark flows.
- `FileContextMenuCommandRelay` is only a thin adapter from file context-menu builders to those services.

Startup and session lifecycle are handled by `ApplicationStartupService` and `ConnectionSessionCoordinator`, after the main shell has been assigned.

### PerforceService

`B4U.Perforce/PerforceService.cs` is the single point for all P4 operations:

- Never shell out to P4 directly from ViewModels
- All operations wrapped with loading state
- Extension methods in `PerforceServiceExtensions.*.cs`

The service now uses an internal execution pipeline so command lifecycle behavior is centralized:

- `PerforceCommandRequest` carries command, connection, output mode, and progress/input options.
- `IPerforceCommandExecutor` implementations handle native and CLI transport execution.
- Decorators (`TelemetryPerforceCommandExecutor`, `AuthenticationRetryPerforceCommandExecutor`) apply cross-cutting rules in one place.
- `PerforceCommandTextFormatter` centralizes command sanitization and preview formatting.

This keeps `PerforceService` as the facade while transport details stay in focused internal components.

### Perforce Parsing

Tagged JSON parsing is centralized in `B4U.Perforce/Parsing/PerforceJsonRecordParser.cs`.

Diff parsing is also centralized in `B4U.Perforce/Parsing/PerforceDiffParser.cs`:

- `diff` / `diff2` parsing and depot-extension extraction live in one parser.
- Extension call sites (including annotate/diff flows) should call `PerforceDiffParser` directly.
- `PerforceService` keeps facade compatibility but does not own diff parsing behavior.

Extension methods should use:

- `ParseRecords<T>(...)` for list-style responses
- `ParseSingle<T>(...)` for first-match/single responses

Avoid per-method `Split('\n') + JsonSerializer.Deserialize<T>(...)` loops.

### Native Pool Plumbing

`PerforceConnectionPool` uses shared internal invocation helpers for native command execution:

- `NativeArgumentArray`
- `NativeCallbackRegistration`
- `NativeRequestRegistration`
- `InvokePooledCommand(...)`

`RunDetailed`, `RunRawDetailed`, `RunWithProgressDetailed`, and `RunWithInputDetailed` are thin wrappers over this common path.

Progress accounting is unified for sync and submit in `B4U.Perforce/Progress/NativeTransferProgressMapper.cs`:

- Shared constants: `NativeProgressConstants`
- Shared transfer state contract: `INativeTransferProgressState`
- Shared transfer accounting implementation: `NativeTransferProgressMapper`

Operation-specific phase classification still stays in operation code, while byte/file transfer rollups use one shared implementation.

Reconcile and status-preview extension APIs were moved out of `PerforceServiceExtensions.Admin.cs` into `PerforceServiceExtensions.Reconcile.cs` so admin and reconcile responsibilities are separated.

Cancellation hardening now includes callback-lifetime protection in both native and managed layers:

- Native `CallbackSink` stops accepting new callbacks and waits for in-flight invocations before teardown.
- Managed callback dispatch in `PerforceConnection` validates callback handle lifetime and captures callback exceptions.
- Native pool execution guarantees `JsonUser` teardown runs before connection discard/finalization during cancellation paths.

### DockFactory

`B4U/ViewModels/DockFactory.cs` creates and initializes the dock layout:

- Creates tool instances
- Defines default layout
- Handles layout persistence

## Dependency Injection

B4Uuses Splat for DI:

```csharp
// Registration in App.axaml.cs
SplatRegistrations.RegisterLazySingleton<IPerforceService, PerforceService>();
SplatRegistrations.RegisterLazySingleton<PendingViewModel>();

// Resolution
var vm = Locator.Current.GetService<PendingViewModel>();
```

## Tool Architecture

Every tool follows this pattern:

1. **ViewModel**: `ToolViewModelBase` in `ViewModels/Tools/`
2. **View**: `ReactiveUserControl<TViewModel>` in `Views/Tools/`
3. **Registration**: Lazy singleton in `App.axaml.cs`
4. **View Mapping**: Entry in `ViewLocator.cs`
5. **Dock Integration**: Added to layout in `DockFactory.cs`

## Reactive Patterns

### Source Generators (Mandatory)

```csharp
// Properties
[Reactive] private string _name = string.Empty;

// Commands
[ReactiveCommand]
private async Task SaveAsync() { ... }
```

### State Subscriptions

```csharp
this.WhenAnyValue(x => x._appState.CurrentDepotPath)
    .Where(path => !string.IsNullOrEmpty(path))
    .Subscribe(path => LoadHistory(path));
```

### Deferred Async Subscriptions (Avalonia 12)

When a Subscribe callback triggers async work (especially P4 calls) in response to
dock activation properties (`IsActive`, `IsSelected`), use `Dispatcher.UIThread.Post`
to defer execution. This prevents the async work from blocking the dock framework's
tab activation in Avalonia 12's dispatcher model.

```csharp
// WRONG – async void Subscribe blocks tab switching in Avalonia 12
.Subscribe(async _ => await RefreshAsync());

// CORRECT – deferred dispatch; tab switch completes before refresh starts
.Subscribe(_ =>
{
    Dispatcher.UIThread.Post(
        () => _ = RefreshAsync(),
        DeferredDispatchPriority);   // ToolViewModelBase property
});
```

`ToolViewModelBase.DeferredDispatchPriority` defaults to `DispatcherPriority.Background`
in production, which yields to input, rendering, and layout work before running the
deferred P4 refresh. Tests override it to `DispatcherPriority.Default` because the
Avalonia headless dispatcher does not pump Background-priority items during
`Task.Delay` polls.

### Performance Diagnostics

`DispatcherLatencyMonitor` (`B4U/Services/DispatcherLatencyMonitor.cs`) is a lightweight
service that probes UI thread responsiveness every 500 ms. When dispatch latency exceeds
32 ms (~2 frames), it logs a `[Perf]` warning via Serilog. It starts automatically during
application startup and has negligible overhead.

`RefreshCoordinator.RefreshVisibleToolsAsync` logs `[Perf]` timing for each tool refresh
and the total duration, helping identify which P4-backed refreshes cause UI congestion.

## Next Steps

- [Engineering Guide](development/agents.md) - Full coding standards
- [Adding a Tool](development/adding-a-tool.md) - Create a new tool
- [Tools Guide](tools/README.md) - Existing tool documentation
