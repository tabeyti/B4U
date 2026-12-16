# Architecture Overview

B4U follows a layered MVVM architecture for a desktop Perforce client. The codebase is organized around passive Avalonia views, testable ViewModels, focused workflow services, and a Perforce integration layer that owns command execution and parsing.

For a visual dependency guide, see [Dependency Map](dependency-map.md).

## Layers

| Layer | Location | Responsibility |
| --- | --- | --- |
| UI | `src/B4U/Views`, `src/B4U/Styles`, `src/B4U/Behaviors`, `src/B4U.UI/Styles` | Avalonia XAML composition, view-only interaction glue, app-specific styles, shared UI resources, and controls. |
| Presentation | `src/B4U/ViewModels`, `src/B4U/State` | Tool state, commands, reactive subscriptions, shared navigation/session state, and dockable documents. |
| Application services | `src/B4U/Services`, `src/B4U/Services/Workflows` | Cross-tool orchestration, dialogs, refresh coordination, file operations, tool navigation, Swarm workflows, and settings-backed services. |
| Integration | `B4U.Perforce`, `native/` | Perforce command facade, command execution pipeline, record parsing, native bridge integration, progress callbacks, and authentication retry behavior. |
| Shared core | `B4U.Core` | Shared models, interfaces, and utility extensions used by multiple projects. |
| Validation | `B4U.Tests`, `B4U.Seeding` | Unit tests, Avalonia Headless tests, live functional tests, and seeded Perforce fixture setup. |

## Project Structure

| Project | Purpose |
| --- | --- |
| `src/B4U/` | Main Avalonia application. |
| `src/B4U.Core/` | Shared core types and utilities. |
| `src/B4U.UI/` | Shared Avalonia resources, theme schemes, semantic resource dictionaries, and generic control styles used by B4U-family apps. |
| `src/B4U.Diagnostics.Core/` | Shared diagnostics parsing, log discovery, and telemetry models used outside the main shell. |
| `src/B4U.Diagnostics/` | Companion diagnostics viewer for log tailing, slow-operation inspection, and live telemetry. |
| `src/B4U.ExternalToolsProbe/` | Helper executable for external tool probing. |
| `src/B4U.NativeNotifications.Abstractions/` | Cross-platform native notification request models and service contracts. |
| `src/B4U.Platform.Windows/` | Optional Windows native notification backend. |
| `src/B4U.Perforce/` | Perforce integration library and native bridge integration. |
| `src/B4U.Seeding/` | Repeatable Perforce fixture setup and verification. |
| `src/B4U.Shaders/` | Shared shader definitions and GLSL-to-SkSL adaptation used by production and tooling. |
| `src/B4U.ShaderGenerator/` | Incremental source generator that validates shader metadata and emits production definitions. |
| `src/B4U.ShaderWorkbench/` | Companion application for shader editing, preview, validation, and preset handoff. |
| `src/B4U.SplashPreview/` | Focused preview application for startup animation work. |
| `src/B4U.Tests/` | Unit, parser, workflow, headless UI, and functional tests. |

## UI And Presentation

Views are expected to stay passive. They derive from `ReactiveUserControl<TViewModel>` and bind to ViewModel properties, commands, and behaviors. Code-behind should be limited to `InitializeComponent()`, activation wiring, and view-only integration details that cannot live cleanly in XAML.

ViewModels inherit from `ViewModelBase` or `ToolViewModelBase`. Reactive properties and commands use `ReactiveUI.SourceGenerators`:

```csharp
[Reactive]
private string _queryText = string.Empty;

[ReactiveCommand]
private async Task RefreshAsync()
{
    // Tool-specific orchestration.
}
```

Shared navigation/session context lives in `src/B4U/State/AppState.cs`. Tool-specific result sets stay in the owning ViewModel or service. Tools communicate through shared context or explicit workflow/navigation services instead of directly coupling ViewModels to each other.

## Tool Pattern

Dockable tools follow a consistent path:

1. Create a `ToolViewModelBase` implementation under `src/B4U/ViewModels/Tools/`.
2. Create a matching `ReactiveUserControl<TViewModel>` under `src/B4U/Views/Tools/`.
3. Register the ViewModel in the composition root, normally through `ToolRegistrations`.
4. Add the ViewModel-to-View mapping in `ViewLocator`.
5. Add the tool to `ToolCatalogService` when it is a registered dockable sidebar/default-layout tool.
6. Add cross-tool actions through workflow services or tool navigation services.

This convention makes it easier to add tools and makes repeated AI-assisted changes less expensive because the expected file locations and wiring steps are explicit.

The current dockable catalog is centralized in `ToolCatalogService`. The catalog stores stable tool IDs and lazy factories, then resolves the singleton ViewModel only when a shell path actually needs that tool. This avoids constructing the entire tool graph during startup while still keeping sidebar visibility, default dock membership, docking capabilities, and palette activation in one registry. `DockFactory` consumes that catalog to create the default two-dock layout:

- primary dock: workflow and browsing tools such as Nav, Pending, Streams, Labels, Workspaces, Search, History, Resolve, Command Log, Revision Graph, Time-lapse, and Merge & Copy;
- secondary dock: document-oriented investigation tools such as Diff, Blame, Change Details, and Code Review.

Floating dock windows are intentionally disabled. Saved layouts are restored inside the main shell, and `DockFactory` replaces deserialized document-tool shells with DI-created instances for tools that need live services.

Document-oriented tools such as Diff, Blame, Change Details, and Code Review share `DocumentToolViewModelBase` and `DocumentToolShellView`. The base owns the nested `IDocumentDock`, `Factory`, root layout, active-document command, document activation, snapshot removal, and Dock initialization helpers. Each concrete tool only supplies domain-specific document creation, preview/snapshot matching, and load behavior.

## Layouts And Tool Preferences

Layouts are user-owned shell arrangements managed by `LayoutService`, `LayoutSettings`, `LayoutSidebarViewModel`, and `DockFactory`.

- Layout metadata stores name, description, icon, color, default state, and the associated dock-layout file.
- Each saved layout has its own dock JSON so tools can be arranged independently per workflow.
- Layout switching saves the current arrangement and restores the selected layout.
- The sidebar exposes layout create, edit, save, switch, and delete operations.

Tool preferences are narrower than layouts. They persist tool-local state such as filters, page sizes, view modes, graph sizing, and layout modes through `ToolPreferenceService` when a tool opts in.

## Workflow Services

Cross-tool orchestration is split into services under `src/B4U/Services/Workflows/`.

Important examples:

- `ToolNavigationService` owns show/open flows between tools.
- `GoToSpecService` owns the Ctrl+G P4V-style spec lookup flow and routes existing specs into the appropriate docked tool.
- `FileOpenService` owns depot/local file opening behavior.
- `PendingFileWorkflowService` owns pending-file prompts before file operations.
- `SyncWorkflowService`, `SubmitWorkflowService`, `ReconcileWorkflowService`, and `UndoWorkflowService` own long-running Perforce workflows.
- `ResolveWorkflowService`, `BookmarkWorkflowService`, and `LabelWorkflowService` own focused feature workflows.
- `FileContextMenuCommandRelay` adapts menu requests to workflow services.

`RefreshCoordinator` centralizes refresh plans so file operations can refresh the right tools without each command knowing every affected screen.

Context menus are composed by context-specific services and builders, then routed into workflow services rather than directly into ViewModels. This keeps file operations, changelist operations, external tools, sync, reconcile, submit, resolve, Swarm, and navigation behavior consistent across Nav, Pending, History, Change Details, Labels, and related surfaces.

## Perforce Integration

`src/B4U.Perforce/PerforceService.cs` is the facade for Perforce operations. ViewModels should not shell out to `p4` directly.

The integration layer is split into focused pieces:

- `PerforceServiceExtensions.*.cs` groups Perforce APIs by domain, such as sync, submit, streams, labels, users, and workspaces.
- `src/B4U.Perforce/Records/` contains typed command response records.
- `PerforceJsonRecordParser` centralizes tagged JSON record parsing.
- `PerforceDiffParser` centralizes diff and diff2 parsing.
- `IPerforceCommandExecutor` implementations handle native and CLI transport execution.
- Executor decorators such as telemetry and authentication retry apply cross-cutting behavior once.
- Native progress mapping is centralized in `NativeTransferProgressMapper` and operation-specific accumulators.

This keeps command transport, parsing, telemetry, authentication, and progress concerns from leaking into ViewModels.

## Swarm And Code Review

Swarm integration lives in application services and models under `src/B4U/Services/Tools`, `src/B4U/Models/Swarm`, and Code Review ViewModels under `src/B4U/ViewModels/Tools/CodeReview`.

The code review tool uses the same application patterns as Perforce tools:

- service-backed API access,
- command logging,
- document ViewModels,
- cross-tool navigation to diffs and review files,
- tests for mapping, file state, comments, and workflow behavior.

## Dependency Injection

B4U uses Splat for dependency registration. The composition root is `App.axaml.cs`, where services, settings, and ViewModels are registered.

The preferred dependency flow is constructor injection. Runtime service location should be limited to framework boundaries, startup paths, or places where the Avalonia/Dock lifecycle makes direct construction impractical.

Registration is split into small composition classes:

- `InfrastructureRegistrations` for platform, command, clipboard, logging-adjacent, and low-level services.
- `SettingsRegistrations` for app, user, layout, external tool, context-menu, animation, native notification, and related settings.
- `DialogRegistrations` for dialog facades and coordinators.
- `ContextMenuRegistrations` for menu composers, registries, and command relays.
- `WorkflowRegistrations` for cross-tool workflow services.
- `ToolRegistrations` for tool ViewModels, tool services, the lazy tool catalog, the Ctrl+P tool palette, and `DockFactory`.

The split keeps the app startup path readable while still leaving Splat as the single runtime container.

Optional platform implementations are loaded through app-owned abstractions instead of making the main app platform-specific. Native notifications follow this pattern: `B4U` depends on `B4U.NativeNotifications.Abstractions`, while `B4U.Platform.Windows` is built into the app output on Windows and loaded dynamically by `NativeNotificationServiceLoader`. Unsupported platforms receive a no-op `INativeNotificationService`.

## Configuration And Diagnostics

Settings are split by responsibility:

- `AppSettings` contains application-level configuration.
- `UserSettings` aggregates durable user preferences.
- `LayoutSettings` stores named layout metadata and per-layout dock layout files.
- Feature settings such as external tools, context menus, auto-refresh, history, search, top-bar animation, native logging, native notifications, onboarding, and stream workspaces live under `src/B4U/Configuration`.
- Native notification preferences live in `NativeNotificationSettings` under `UserSettings.NativeNotifications` and are surfaced from Settings > Notifications.

Shared UI resources are split from the main app. `B4U.UI` owns app-wide semantic resource dictionaries such as `AppIconResources.axaml`, `AppVariableResources.axaml`, `AppColorResources.axaml`, theme schemes, token overrides, Semi overrides, and generic control styles. `B4U` still owns app-specific styles such as Dock integration, markdown overrides, compact mode, and controls that depend on B4U types. This lets the diagnostics viewer reuse the same visual language without depending on the main app shell.

Markdown content is rendered as native Avalonia controls with `MarkView.Avalonia`. Startup configures the shared Markdig pipeline with MarkView's supported CommonMark/GFM extensions, alert blocks, and footnotes. All markdown surfaces bind their ViewModel strings directly to `MarkdownViewer.Markdown`; semantic element classes are themed in `src/B4U/Styles/Controls/Markdown.axaml` through app-owned brush and layout tokens.

Diagnostics are exposed through several layers:

- Serilog-backed file logs for application troubleshooting.
- `CommandLogService` for Perforce command entries and grouped workflow entries.
- `SwarmCommandLogService` for Swarm HTTP/API diagnostics.
- Perforce executor telemetry around command text, timing, output, warnings, errors, and authentication retry.
- Native notification diagnostics for optional backend loading, platform availability, dependency resolution, and toast failures.
- `DiagnosticsTelemetryService` for optional local UDP export of live app metrics and completed command/request activity.
- `B4U.Diagnostics` as the out-of-process companion viewer for log tailing, warning/error filtering, slow-operation inspection, and live telemetry sessions.

Live diagnostics are opt-in through `UserSettings.Diagnostics.EnableUdpTelemetry`. Launching the companion viewer from the header status action enables the setting for the current profile, starts the exporter, and opens `B4U.Diagnostics.exe` from the app output or diagnostics build output. The companion uses `B4U.Diagnostics.Core` for log discovery, log tailing, and Serilog text parsing so those pieces stay usable without depending on the main application shell.

## Validation Architecture

Validation is intentionally layered:

- Fast build and non-functional test runs use `scripts/b4u.ps1`.
- Unit tests cover parsers, services, ViewModels, workflow rules, and command planning.
- Avalonia Headless tests cover UI-dependent ViewModel/view behavior without launching the full app.
- Functional tests are tagged with `Category=Functional` and require explicit permission because they use live Perforce or Swarm infrastructure.
- `B4U.Seeding` creates repeatable Perforce fixture data for functional validation.
- Diagnostic capture/replay can record Perforce and Swarm service-boundary traffic for reproduction.

See [Testing For Reviewers](testing-for-reviewers.md) for the safe reviewer path.

## Known Architecture Pressure

The architecture is deliberately layered, but some high-velocity areas still need decomposition:

- Some large tool ViewModels should continue moving orchestration into focused services.
- Dialog handling has already been split into a small Ursa host, a stable facade, and focused coordinators under `src/B4U/Services/Dialogs`. The remaining dialog cleanup is narrower: split the broad Perforce workflow coordinator further only if it starts hiding feature-specific behavior.
- Remaining service locator calls should be audited and replaced with constructor injection where practical.
- Larger code-behind files should be kept clearly view-only or moved into behaviors/services.

These are active cleanup targets, not signs that the architecture is absent. The current structure already provides the seams needed to keep extracting responsibilities safely.
