# Dependency Map

B4U is large enough that one graph would be less useful than a few focused views. These diagrams show the main dependency direction and the runtime collaboration points a reviewer should understand first.

## Shape Legend

The flowcharts use shape as a quick visual cue:

- parallelogram: UI or user input surface
- rounded or stadium node: ViewModel or presentation state
- subroutine node: service, coordinator, or workflow component
- diamond or hexagon: app-owned interface or abstraction boundary
- cylinder: shared state, cache, settings, or typed data
- asymmetric node: external system, command transport, or generated output

## System Layers

The strongest rule is that UI depends inward on presentation and services. Perforce, Swarm, native notifications, and diagnostics sit behind app-owned service contracts.

```mermaid
graph TB
    UI[/"UI<br/>Views, app styles, controls, behaviors"/]
    SharedUI[/"Shared UI<br/>B4U.UI resources, themes, generic styles"/]
    VM(["Presentation<br/>ViewModels, AppState, dock documents"])
    AppSvc[["Application Services<br/>workflows, dialogs, refresh, navigation, settings"]]
    Integration>"Integration<br/>Perforce, Swarm, native notifications, diagnostics"]
    Core[("Shared Core<br/>common models and utilities")]
    Tests{{"Validation<br/>unit, headless UI, parser, workflow, functional tests"}}

    UI --> SharedUI
    UI --> VM
    VM --> AppSvc
    VM --> Core
    AppSvc --> Integration
    AppSvc --> Core
    Integration --> Core
    Tests --> UI
    Tests --> VM
    Tests --> AppSvc
    Tests --> Integration
```

## Composition And Runtime Shell

Startup is split into registration modules so the object graph can be scanned by responsibility. Splat is the container; constructor injection is the normal dependency path. Runtime service location should stay at startup or framework boundaries.

```mermaid
graph TB
    App[["AppComposition<br/>RegisterServices"]]
    Splat[("Splat container")]
    Settings[["SettingsRegistrations"]]
    Infra[["InfrastructureRegistrations"]]
    Workflow[["WorkflowRegistrations"]]
    ContextMenus[["ContextMenuRegistrations"]]
    Dialogs[["DialogRegistrations"]]
    Tools[["ToolRegistrations"]]
    DockFactory[["DockFactory"]]
    ToolCatalog[["ToolCatalogService<br/>lazy tool definitions"]]
    ToolPalette[["ToolPaletteService<br/>Ctrl+P activation"]]
    MainWindow(["MainWindowViewModel"])

    App --> Settings
    App --> Infra
    App --> Workflow
    App --> ContextMenus
    App --> Dialogs
    App --> Tools
    Settings --> Splat
    Infra --> Splat
    Workflow --> Splat
    ContextMenus --> Splat
    Dialogs --> Splat
    Tools --> Splat
    Tools --> ToolCatalog
    Tools --> ToolPalette
    Tools --> DockFactory
    Splat --> MainWindow
    Splat --> DockFactory
    ToolPalette --> DockFactory
    DockFactory --> ToolCatalog
```

## Shared State And Tool Coordination

Tools do not generally reach into each other. Cross-tool behavior flows through shared navigation state, workflow services, tool navigation, and refresh plans.

```mermaid
graph LR
    User[/"User action"/]
    ToolVM(["Tool ViewModel"])
    AppState[("AppState<br/>shared session and selection state")]
    WorkflowSvc[["Workflow service<br/>sync, submit, reconcile, undo, labels, pending files"]]
    ToolNav[["ToolNavigationService"]]
    Refresh[["RefreshCoordinator"]]
    OtherTools(["Other tool ViewModels"])
    Notifications{{"INotificationService"}}

    User --> ToolVM
    ToolVM --> AppState
    ToolVM --> WorkflowSvc
    ToolVM --> ToolNav
    WorkflowSvc --> Refresh
    WorkflowSvc --> Notifications
    ToolNav --> OtherTools
    Refresh --> OtherTools
    OtherTools --> AppState
```

## Perforce Command Boundary

Perforce command execution is intentionally behind `PerforceService`. ViewModels and workflow services ask for typed operations; the integration layer owns command text, transport, telemetry, retry, parsing, and progress mapping.

```mermaid
graph TB
    VM(["ViewModels"])
    Workflows[["Workflow services"]]
    P4Facade[["PerforceService<br/>facade"]]
    Extensions[["PerforceServiceExtensions.*<br/>domain APIs"]]
    Executor{{"IPerforceCommandExecutor"}}
    Decorators[["Telemetry and auth retry decorators"]]
    Native>"NativePerforceCommandExecutor"]
    Cli>"CliPerforceCommandExecutor"]
    Parsers[["Parsers<br/>JSON records, diffs, specs"]]
    Records[("Typed records and models")]
    CommandLog[("CommandLogService")]
    Progress[("Progress accumulators and native progress mapper")]

    VM --> P4Facade
    Workflows --> P4Facade
    P4Facade --> Extensions
    Extensions --> Decorators
    Decorators --> Executor
    Executor --> Native
    Executor --> Cli
    Extensions --> Parsers
    Parsers --> Records
    Decorators --> CommandLog
    Native --> Progress
    Progress --> Workflows
```

## Sync Progress Flow

Sync progress is intentionally split between the UI workflow and the Perforce integration layer. The workflow owns queueing, cancellation, UI sampling, notifications, and refresh. The Perforce layer owns command execution, streamed sync output records, native progress callbacks, and mapping those events into a thread-safe accumulator.

```mermaid
sequenceDiagram
    participant User as User action
    participant Workflow as SyncWorkflowService
    participant Queue as ProgressQueueViewModel
    participant ProgressItem as ProgressViewModel
    participant P4 as PerforceService
    participant SyncExt as PerforceServiceExtensions.Sync
    participant Native as Native P4 API
    participant Accumulator as SyncProgressAccumulator
    participant Presenter as WorkflowProgressPresenter
    participant Refresh as RefreshCoordinator/tools

    User->>Workflow: Get Latest / Sync Revision
    Workflow->>Queue: enqueue progress work item
    Queue->>ProgressItem: create active progress item
    Workflow->>ProgressItem: Start("Starting sync")
    Workflow->>Accumulator: initialize scanning state
    Workflow->>Workflow: start 100ms sampling timer

    Workflow->>P4: SyncWithAccumulatorAsync(paths, revision, options, accumulator)
    P4->>SyncExt: build sync args and run native command
    SyncExt->>Native: p4 sync with progress + output callbacks

    par Live output records
        Native-->>SyncExt: output stat { depotFile, action, fileSize, ... }
        SyncExt->>SyncExt: classify action as delete / transfer
        SyncExt->>Accumulator: update planned delete/copy totals
    and Native progress callbacks
        Native-->>SyncExt: progress { type, units, current, total, description }
        SyncExt->>SyncExt: map native callback to sync phase/counts
        SyncExt->>Accumulator: update active phase and completed counts
    and UI sampling
        Workflow->>Accumulator: GetSnapshot()
        Accumulator-->>Workflow: SyncProgress snapshot
        Workflow->>Presenter: ApplySyncProgress(progress item, snapshot)
        Presenter->>ProgressItem: title/details/progress percent
    end

    Native-->>SyncExt: command complete
    SyncExt-->>P4: IReadOnlyList<SyncRecord>
    P4-->>Workflow: sync results
    Workflow->>Accumulator: final snapshot / completed state
    Workflow->>Presenter: apply final progress
    Workflow->>Refresh: refresh statuses, pending, diffs
    Workflow->>ProgressItem: Stop()
```

## Swarm And Code Review Slice

Swarm is split by capability so callers do not have to depend on the full API surface. `ISwarmService` remains as a compatibility facade, but new code should prefer the focused contracts.

```mermaid
graph TB
    CRVM(["Code Review ViewModels"])
    Avatar[["UserAvatarService<br/>SwarmAvatarProvider"]]
    Pending[["PendingDataRefreshService"]]
    Lifecycle[["ConnectionSessionCoordinator"]]
    Nav[["ToolNavigationService"]]
    CRSvc[["ICodeReviewService<br/>CodeReviewService"]]

    Conn{{"ISwarmConnectionState"}}
    Browser{{"ISwarmBrowserService"}}
    Status{{"ISwarmReviewStatusService"}}
    Query{{"ISwarmReviewQueryService"}}
    Files{{"ISwarmReviewFileService"}}
    Comments{{"ISwarmReviewCommentService"}}
    Mutations{{"ISwarmReviewMutationService"}}
    Directory{{"ISwarmDirectoryService"}}
    Facade{{"ISwarmService<br/>compatibility facade"}}
    Context[("SwarmRequestContext<br/>auth, config, request logging, status cache")]
    Api{{"ISwarmApiClient"}}
    Log[("SwarmCommandLogService")]
    Swarm>"Helix Swarm API"]

    CRVM --> CRSvc
    CRSvc --> Query
    CRSvc --> Files
    CRSvc --> Comments
    CRSvc --> Mutations
    Avatar --> Conn
    Avatar --> Directory
    Pending --> Conn
    Pending --> Status
    Lifecycle --> Conn
    Nav --> Conn
    Nav --> Browser

    Facade --> Conn
    Facade --> Browser
    Facade --> Status
    Facade --> Query
    Facade --> Files
    Facade --> Comments
    Facade --> Mutations
    Facade --> Directory

    Conn --> Context
    Browser --> Conn
    Status --> Context
    Query --> Context
    Files --> Context
    Comments --> Context
    Mutations --> Context
    Directory --> Context
    Context --> Api
    Api --> Log
    Api --> Swarm
```

## Dockable Tool Pattern

Most feature surfaces follow this path. The pattern is deliberately repetitive so a new tool has obvious places to live.

```mermaid
graph LR
    View[/"ReactiveUserControl<br/>src/B4U/Views/Tools"/]
    VM(["ToolViewModelBase<br/>src/B4U/ViewModels/Tools"])
    Services[["Focused services<br/>src/B4U/Services"]]
    Locator{{"ViewLocator<br/>VM to View map"}}
    Catalog[["ToolCatalogService<br/>lazy dock metadata"]]
    Palette[["ToolPaletteService<br/>tool activation"]]
    Dock[["DockFactory<br/>default and restored layouts"]]
    Settings[("ToolPreferenceService<br/>optional tool-local state")]

    View --> VM
    VM --> Services
    VM --> Settings
    Locator --> View
    Catalog --> VM
    Palette --> Catalog
    Palette --> Dock
    Dock --> Catalog
    Dock --> VM
```

## Context Menu Command Flow

Context menus are built from context models and routed into workflow services. This keeps the same operation behavior available from Nav, Pending, History, Change Details, Labels, and related surfaces.

```mermaid
sequenceDiagram
    participant Surface as Tool surface
    participant Behavior as XAML behavior
    participant Context as Context model
    participant Builder as Context menu service/builder
    participant Relay as FileContextMenuCommandRelay
    participant Workflow as Workflow service
    participant P4 as PerforceService
    participant Refresh as RefreshCoordinator

    Surface->>Behavior: right-click selection
    Behavior->>Context: resolve selected files/change/workspace
    Context->>Builder: build menu items
    Builder->>Relay: execute selected command
    Relay->>Workflow: run owning workflow
    Workflow->>P4: typed Perforce operation
    Workflow->>Refresh: apply targeted refresh plan
```

## Validation Map

Fast tests protect local refactors. Functional tests are separated because they require live Perforce or Swarm infrastructure.

```mermaid
graph TB
    Script[["scripts/b4u.ps1"]]
    BuildApp>"Build App"]
    BuildTests>"Build Tests"]
    Unit{{"Unit tests<br/>services, parsers, ViewModels"}}
    Headless{{"Avalonia Headless tests"}}
    Functional{{"Functional tests<br/>Category=Functional"}}
    Seeding[["B4U.Seeding"]]
    Live>"Live Perforce or Swarm"]
    Logs[("Logs and diagnostic captures")]

    Script --> BuildApp
    Script --> BuildTests
    Script --> Unit
    Script --> Headless
    Functional --> Seeding
    Functional --> Live
    Live --> Logs
    Logs --> Unit
```

## How To Read The Repo

For a reviewer, the fastest path is:

1. Start with `src/B4U/Composition/*` to see what exists.
2. Pick one tool under `src/B4U/ViewModels/Tools`.
3. Follow that tool into `src/B4U/Services` or `src/B4U/Services/Workflows`.
4. Follow Perforce calls into `src/B4U.Perforce/Extensions`.
5. Follow Swarm/code-review calls into the focused Swarm interfaces and `CodeReviewService`.
6. Confirm behavior in the matching `B4U.Tests` files.
