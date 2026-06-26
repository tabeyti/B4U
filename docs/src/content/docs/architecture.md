# Architecture Overview

B4U follows a layered MVVM architecture for a desktop Perforce client. The codebase is organized around passive Avalonia views, testable ViewModels, focused workflow services, and a Perforce integration layer that owns command execution and parsing.

## Layers

| Layer | Location | Responsibility |
| --- | --- | --- |
| UI | `B4U/Views`, `B4U/Styles`, `B4U/Behaviors` | Avalonia XAML composition, view-only interaction glue, resources, and controls. |
| Presentation | `B4U/ViewModels`, `B4U/State` | Tool state, commands, reactive subscriptions, shared navigation/session state, and dockable documents. |
| Application services | `B4U/Services`, `B4U/Services/Workflows` | Cross-tool orchestration, dialogs, refresh coordination, file operations, tool navigation, Swarm workflows, and settings-backed services. |
| Integration | `B4U.Perforce`, `native/` | Perforce command facade, command execution pipeline, record parsing, native bridge integration, progress callbacks, and authentication retry behavior. |
| Shared core | `B4U.Core` | Shared models, interfaces, and utility extensions used by multiple projects. |
| Validation | `B4U.Tests`, `B4U.Seeding` | Unit tests, Avalonia Headless tests, live functional tests, and seeded Perforce fixture setup. |

## Project Structure

| Project | Purpose |
| --- | --- |
| `B4U/` | Main Avalonia application. |
| `B4U.Core/` | Shared core types and utilities. |
| `B4U.Perforce/` | Perforce integration library and native bridge integration. |
| `B4U.Seeding/` | Repeatable Perforce fixture setup and verification. |
| `B4U.Tests/` | Unit, parser, workflow, headless UI, and functional tests. |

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

Shared navigation/session context lives in `B4U/State/AppState.cs`. Tool-specific result sets stay in the owning ViewModel or service. Tools communicate through shared context or explicit workflow/navigation services instead of directly coupling ViewModels to each other.

## Tool Pattern

Dockable tools follow a consistent path:

1. Create a `ToolViewModelBase` implementation under `B4U/ViewModels/Tools/`.
2. Create a matching `ReactiveUserControl<TViewModel>` under `B4U/Views/Tools/`.
3. Register the ViewModel in the composition root.
4. Add the ViewModel-to-View mapping in `ViewLocator`.
5. Add the tool to `DockFactory` or the relevant document/tool creation flow.
6. Add cross-tool actions through workflow services or tool navigation services.

This convention makes it easier to add tools and makes repeated AI-assisted changes less expensive because the expected file locations and wiring steps are explicit.

## Workflow Services

Cross-tool orchestration is split into services under `B4U/Services/Workflows/`.

Important examples:

- `ToolNavigationService` owns show/open flows between tools.
- `FileOpenService` owns depot/local file opening behavior.
- `PendingFileWorkflowService` owns pending-file prompts before file operations.
- `SyncWorkflowService`, `SubmitWorkflowService`, `ReconcileWorkflowService`, and `UndoWorkflowService` own long-running Perforce workflows.
- `ResolveWorkflowService`, `BookmarkWorkflowService`, and `LabelWorkflowService` own focused feature workflows.
- `FileContextMenuCommandRelay` adapts menu requests to workflow services.

`RefreshCoordinator` centralizes refresh plans so file operations can refresh the right tools without each command knowing every affected screen.

## Perforce Integration

`B4U.Perforce/PerforceService.cs` is the facade for Perforce operations. ViewModels should not shell out to `p4` directly.

The integration layer is split into focused pieces:

- `PerforceServiceExtensions.*.cs` groups Perforce APIs by domain, such as sync, submit, streams, labels, users, and workspaces.
- `B4U.Perforce/Records/` contains typed command response records.
- `PerforceJsonRecordParser` centralizes tagged JSON record parsing.
- `PerforceDiffParser` centralizes diff and diff2 parsing.
- `IPerforceCommandExecutor` implementations handle native and CLI transport execution.
- Executor decorators such as telemetry and authentication retry apply cross-cutting behavior once.
- Native progress mapping is centralized in `NativeTransferProgressMapper` and operation-specific accumulators.

This keeps command transport, parsing, telemetry, authentication, and progress concerns from leaking into ViewModels.

## Swarm And Code Review

Swarm integration lives in application services and models under `B4U/Services/Tools`, `B4U/Models/Swarm`, and Code Review ViewModels under `B4U/ViewModels/Tools/CodeReview`.

The code review tool uses the same application patterns as Perforce tools:

- service-backed API access,
- command logging,
- document ViewModels,
- cross-tool navigation to diffs and review files,
- tests for mapping, file state, comments, and workflow behavior.

## Dependency Injection

B4U uses Splat for dependency registration. The composition root is `App.axaml.cs`, where services, settings, and ViewModels are registered.

The preferred dependency flow is constructor injection. Runtime service location should be limited to framework boundaries, startup paths, or places where the Avalonia/Dock lifecycle makes direct construction impractical.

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
- `DialogService` is a useful candidate for splitting into smaller dialog or settings coordinators.
- Remaining service locator calls should be audited and replaced with constructor injection where practical.
- Larger code-behind files should be kept clearly view-only or moved into behaviors/services.

These are active cleanup targets, not signs that the architecture is absent. The current structure already provides the seams needed to keep extracting responsibilities safely.

