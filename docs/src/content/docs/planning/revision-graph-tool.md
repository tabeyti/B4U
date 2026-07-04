# Revision Graph Tool Plan

## Current Intent

Build a modern revision graph tool for B4U that makes Perforce file history and integration flow easier to understand than P4V. The first usable version should answer three questions quickly:

1. What revisions exist for this file?
2. Where did this file branch, merge, copy, rename, delete, or get undone?
3. What action should I take next: diff, open changelist, sync/get revision, blame, show related path, or jump to merge/copy context?

This is not a stream-management project. Streams can become one source of context later, but the graph should be useful today for normal depot files, classic branches, renamed files, and files that receive/carry integrations.

## Status Update (2026-05-09)

Milestone 0, Milestone 1, and Milestone 2 are implemented in the current branch.

Implemented now:

- Local package consumed: `NodifyAvalonia.12.0.0-b4u.1`.
- Tool registration is active in DI, `ViewLocator`, `ToolCatalogService`, and dock layout.
- `IRevisionGraphService` + `RevisionGraphService` loads bounded file revisions from `p4 filelog`.
- Revision graph canvas is backed by `NodifyEditor` with draggable nodes.
- Connections are now attached to real Nodify node connectors (`NodeInput`/`NodeOutput`) rather than synthetic edge points.
- Editor controls are present: `Fit`, `Focus` (bring selected into view), and `Reset Layout`.
- Node-level changelist open is available from each node card via `OpenSubmittedChangeByIdAsync`.
- Deterministic layout service exists and is tested.
- Focused tests added: `RevisionGraphLayoutServiceTests` and `RevisionGraphProjectionTests`.
- First-degree integration edges are loaded from `p4 integrated` and normalized into distinct edge kinds.
- Related-file lanes and placeholder integration endpoint nodes are projected when needed.
- Graph legend panel, selected-node relationship list, and selected-edge details are available.
- Selection-driven relationship highlighting is implemented, plus `Related only` filtering.
- Edge color semantics are now mapped by edge kind and exposed in the legend.

Known current limits:

- No follow-branch/content-history mode toggles yet.
- Edge labels are currently shown through edge tooltips and right-pane relationship details, not inline canvas text.

## Performance Update (2026-06-08)

Large revision sets exposed a UI-side projection bottleneck: the revision graph tool was mutating the bound `LaneGraphModel` one item at a time, which caused the Gantt lane graph control to reload its full visual tree for each lane, node, and edge addition. Selection from the left revision list also rebuilt the graph projection even when `Related only` was disabled.

The revision graph ViewModel now builds node and edge snapshots, projects a fresh unbound `LaneGraphModel`, and swaps it into the view once per graph refresh. Selection uses precomputed node-to-edge adjacency and skips graph projection rebuilds unless `Related only` filtering requires visible graph contents to change. The graph binds only the lightweight selected lane node, so list selection can focus the matching graph node without rebuilding the lane graph.

## Integration Edge Update (2026-06-10)

Ancestors-and-descendants mode now queries both regular `p4 integrated` output and `p4 integrated --into-only`, then de-duplicates records before projection. Placeholder integration endpoint nodes use the integration changelist when available so cross-branch edges align to the changelist column axis instead of falling back to raw revision numbers.

## Status Checkpoint (2026-05-29)

The implementation has advanced beyond the original milestone notes, but this plan was not fully updated afterward.

Confirmed current implementation state from code:

- Graph domain records are in place under `B4U/Models/RevisionGraph/`.
- `IRevisionGraphService` + `RevisionGraphService` are wired and active.
- Revision sequence edges and first-degree integration edges are projected.
- Integration edge-kind normalization exists (`RevisionGraphIntegrationNormalizer`), with focused tests.
- Deterministic layout service exists (`IRevisionGraphLayoutService` + `RevisionGraphLayoutService`) with tests.
- Nodify projection models for nodes/connectors/edges are implemented.
- Revision Graph tool is registered in composition/tool catalog/view locator and has a real view.
- Implemented actions include: open changelist, show in history, diff previous, get revision, blame revision, copy revision spec.

Remaining gaps to treat as active plan scope:

- `RevisionGraphRequest.HistoryMode` and `Direction` are defined but currently not used to vary Perforce query behavior.
- Include/exclude path filters are defined in request shape but not yet applied in service projection.
- No `Diff Selected` two-node workflow yet.
- No lane visibility/filter panel yet.
- No explicit query-cost messaging tied to `FollowBranches`/`ContentHistory` because those modes are not surfaced.
- No cancellation token source wiring in ViewModel for superseding/abort of in-flight loads; current guard is load-version based.
- No minimap/navigator and no async lane hydration strategy yet.

Practical resume point: continue from Milestone 3 with mode/direction/filter execution, then Milestone 4 workflow completion (`Diff Selected` and optional Merge & Copy handoff).

## Why This Tool Matters

The value is not "draw P4V again." B4U should make the revision graph an investigation surface:

- **Audit change flow**: see whether a fix reached release, upgrade, stabilization, or feature branches.
- **Explain file lineage**: show where a file came from after branch/copy/rename history gets confusing.
- **Spot propagation gaps**: identify branches that have received older integrations but not the selected revision.
- **Reduce context switching**: let users diff, open changelists, get revisions, blame, or start merge/copy work from the graph.
- **Make integration semantics readable**: labels like "merge from", "copy into", "ignored", and "undone by" should be visible without forcing users to decode raw `p4 integrated` output.

P4V already proves the core data model: revisions as nodes, integration/copy/branch/undo relationships as edges, filters, navigator, legend, and detail panes. B4U should keep those semantics but improve prioritization, visual clarity, and actions.

## References Consulted

- P4V Revision Graph help: https://help.perforce.com/helix-core/server-apps/p4v/2025.2/Content/P4V/advanced_files.revgraph.html
- `p4 filelog` CLI help: https://help.perforce.com/helix-core/server-apps/cmdref/current/Content/CmdRef/p4_filelog.html
- `p4 integrated` CLI help: https://help.perforce.com/helix-core/server-apps/cmdref/2025.1/Content/CmdRef/p4_integrated.html
- Local screenshots: `tmp/revision-graph/*.png`
- Local Nodify source: sibling checkout outside this repository.
- Local Avalonia/Nodify revision graph sample: sibling checkout outside this repository.

## AvaGraph Spike Findings

A separate sample project exists at:

`<sibling-checkouts>\ava-graph`

It is not B4U-ready code, but it proves the basic interaction model for an Avalonia 12 + Nodify revision graph:

- `AvaGraph/Views/RevisionGraphView.axaml` wires `NodifyEditor` to `Nodes` and `Edges` collections.
- `ItemContainerTheme` binds each node container's `Location` and `IsSelected` two-way.
- `StepConnection` with `SourcePosition="Right"` and `TargetPosition="Left"` gives the desired horizontal revision-graph feel.
- Node anchor points are computed from `Location`, `Width`, and `Height`; edges subscribe to source/target node anchor changes so connections follow when nodes move.
- `RevisionLayout.Compute(...)` uses a simple longest-path column plus per-branch lane row assignment.
- The sample compiles against Avalonia 12 with Nodify resources included from `avares://Nodify/Themes/Generic.xaml` and `avares://Nodify/Themes/Nodify.xaml`.
- The sample handoff says visual rendering was not verified, so B4U still needs an actual Windows render check or headless smoke test.

### What To Reuse Conceptually

Use these ideas in B4U:

- A projection layer that turns domain nodes/edges into Nodify-specific node and edge ViewModels.
- Fixed node size constants in one place so anchor calculations and `ItemContainerTheme` dimensions cannot drift.
- Two-way `Location` binding to `ItemContainer.Location` so future node dragging can work without custom canvas code.
- Derived `InputAnchor` and `OutputAnchor` points on the node projection model.
- Edge projection models that subscribe to source/target anchors and dispose subscriptions when the graph is replaced.
- Horizontal `StepConnection` edges for the first implementation.
- A simple deterministic layout first: column = graph depth or ordered changelist/time index, row = lane/file path.

### What Not To Copy Into B4U

Do not copy these sample choices directly:

- Do not use raw `SemiColor*`, hardcoded brushes, or raw style values in B4U feature XAML. Convert them to app-owned `AppBrush.*`, `AppVar.*`, and `AppIcon.*` resources.
- Do not use manual `ReactiveObject` property boilerplate in B4U ViewModels. Use `ReactiveUI.SourceGenerators` with `[Reactive]` and `[ReactiveCommand]`.
- Do not make the graph ViewModel create sample data. B4U must load through `IRevisionGraphService` and `PerforceService`.
- Do not use project references to the external Nodify clone in B4U. Package it into `packages/` and use a `PackageReference`.
- Do not use broad code-behind UI logic. A tiny code-behind bridge for Nodify viewport methods can be acceptable only if no bindable command API exists; keep it to `InitializeComponent()` plus direct editor viewport calls such as `FitToScreen`, `ZoomIn`, and `ZoomOut`.
- Do not use demo branch names or Git commit semantics as B4U domain concepts. B4U lanes are depot files/paths, not Git branches.

### Recommended B4U Projection Types

Keep domain graph records independent from Avalonia and Nodify. Add UI projection types under:

`B4U/ViewModels/Tools/RevisionGraph/`

Suggested projection types:

```csharp
public sealed partial class RevisionGraphNodeViewModel : ViewModelBase
{
    public const double NodeWidth = 220;
    public const double NodeHeight = 96;

    public RevisionGraphNode Node { get; }

    [Reactive] private Point _location;
    [Reactive] private bool _isSelected;

    public RevisionGraphConnectorViewModel InputConnector { get; }
    public RevisionGraphConnectorViewModel OutputConnector { get; }
    public IReadOnlyList<RevisionGraphConnectorViewModel> Inputs { get; }
    public IReadOnlyList<RevisionGraphConnectorViewModel> Outputs { get; }
}

public sealed class RevisionGraphEdgeViewModel : ViewModelBase
{
    public RevisionGraphEdge Edge { get; }
    public RevisionGraphNodeViewModel SourceNode { get; }
    public RevisionGraphNodeViewModel TargetNode { get; }
    public RevisionGraphConnectorViewModel Output { get; }
    public RevisionGraphConnectorViewModel Input { get; }
}
```

The projection layer should be rebuilt whenever the domain `RevisionGraph` changes. In the current implementation, connectors publish anchors through Nodify control themes using `Anchor` with `Mode=OneWayToSource`, and connections bind to `Output.Anchor` and `Input.Anchor`.

## P4V Behaviors Worth Preserving

From P4V docs and screenshots:

- One revision is represented by a visual shape; the shape communicates action.
- Branch, merge, copy, delete, edit, and undo actions have distinct shape/edge meanings.
- Related integrations for the selected revision are available in a lower details pane.
- Selecting two revisions enables diff-oriented workflows.
- Large graphs need zoom, pan, navigator/minimap, and filters.
- Users can filter visible files/paths and collapse/expand branch/file lines.
- Users can toggle between linear ancestor/descendant view and fuller history.
- P4V exposes a legend because integration action semantics are not self-evident.

## B4U Product Direction

### Positioning

Call the tool **Revision Graph**. It is a dockable investigation tool, not a modal clone of P4V.

Primary location:

- Add a single-instance dockable tool in the primary tool dock.
- Open it from file context menus and History file revision rows.
- Keep History as the tabular history tool; Revision Graph owns relationship visualization.

### First User Flow

1. User selects a file in Nav or a file revision in History.
2. User invokes `Revision Graph`.
3. B4U loads a bounded graph around that file using `p4 filelog` and `p4 integrated` data.
4. The graph opens focused on the active file/revision.
5. Selecting a node updates the details pane and AppState active change/revision context when appropriate.
6. Context actions include `Open Changelist`, `Diff Previous`, `Diff Selected`, `Get Revision`, `Blame`, `Show in History`, `Copy Revision Spec`, and later `Merge/Copy from Here`.

### What To Improve Over P4V

- Use a timeline rail with clear branch lanes instead of dense gray stripes.
- Use explicit edge labels and color semantics for `from` vs `into`, merge vs copy, and undo paths.
- Provide summary chips: "7 revisions", "3 related branches", "2 merges out", "1 possible gap".
- Provide one primary details pane with progressive disclosure rather than four always-visible tab groups.
- Offer focused modes: `Lineage`, `Integration Flow`, `Selected Revision Impact`, and `Full Graph`.
- Make graph filter options explain cost and scope before running expensive full-history commands.

## Non-Goals For Initial Implementation

- Do not build stream graph management.
- Do not replace History, Diff, Blame, or Merge & Copy.
- Do not attempt whole-depot graphing.
- Do not automatically run unbounded `//depot/...` filelog queries.
- Do not implement custom graph controls before validating NodifyAvalonia can carry the interaction model.
- Do not persist graph layouts in user settings until the graph model and projection are stable.

## Package Track: Local NodifyAvalonia 12

The repo currently consumes local packages from `./packages` via `NuGet.config`. Existing local packages use fixed patch versions such as `12.0.0.2`.

Nodify source lives at:

`<sibling-checkouts>\nodify-avalonia`

Observed package metadata:

- Project: `Nodify/Nodify.csproj`
- Package ID: `NodifyAvalonia`
- Current source package version: `6.6.0`
- Target framework: `net8.0`
- Avalonia version property: `12.0.2`
- Resource include required by package docs: `avares://Nodify/Theme.axaml`

### Package Decision

Create a local B4U-owned package version instead of referencing the external project directly.

Recommended package version:

`NodifyAvalonia.12.0.0-b4u.1`

Reasoning:

- Makes the Avalonia 12 compatibility explicit.
- Avoids confusion with upstream `6.6.0` compatibility notes.
- Allows future local patch versions without pretending to be upstream releases.
- Keeps B4U's restore path consistent with local `packages/` usage.

### Package Tasks

1. Build/package `<sibling-checkouts>\nodify-avalonia\Nodify\Nodify.csproj` in Release.
2. Override package version to `12.0.0-b4u.1` during pack, or update the local fork metadata if this package will be rebuilt repeatedly.
3. Copy `.nupkg` and `.snupkg` to `B4U/packages/`.
4. Add `<PackageReference Include="NodifyAvalonia" Version="12.0.0-b4u.1" />` to `B4U/B4U.csproj`.
5. Prefer the package resource includes proven by the sample: `avares://Nodify/Themes/Generic.xaml` and `avares://Nodify/Themes/Nodify.xaml`. Verify the final package still exposes these paths.
6. Merge Nodify resources in `App.axaml` without bypassing B4U's app-owned resource layer for feature XAML.
7. Add a smoke view or focused test that instantiates a simple Nodify editor with one node and one connection under Avalonia Headless.
8. If Nodify viewport commands are not command-bindable in Avalonia 12, allow a tiny view code-behind bridge for `FitToScreen()`, `ZoomIn()`, and `ZoomOut()` only.

### Package Validation

Before building B4U, verify the package exposes the expected resource paths from the AvaGraph spike:

- `avares://Nodify/Themes/Generic.xaml`
- `avares://Nodify/Themes/Nodify.xaml`

Do not assume `avares://Nodify/Theme.axaml` is still the right include path for the local Avalonia 12 package; that appears in the upstream README, while the working sample used the two theme dictionary includes above.

Use the repo build constraints from `agents/AGENTS_TESTING_BUILD.md`:

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
$env:AVALONIA_TELEMETRY_OPTOUT='1'
dotnet build B4U\B4U.csproj -nologo --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=
```

If restore is required after adding the package, run restore explicitly against the solution with the same environment variables.

## Data Acquisition Strategy

### Current State

B4U already has:

- `PerforceService.FileLogAsync(path, maxNumRevisions)` using `p4 filelog -mN path`.
- `FileLogRecord` with depot file, revisions, actions, changes, times, descriptions, users, and file types.
- `IntegratedAsync(depotPath)` using `p4 integrated depotPath`.
- `IntegratedRecord` with `FromFile`, `FromRev`, `ToFile`, `ToRev`, `How`, and `Change`.
- History file rows built from `FileLogRecord`.

### Required Improvements

The current `FileLogAsync` is enough for flat file history but not enough for a graph.

Add a dedicated revision graph query API instead of overloading History:

```csharp
public sealed record RevisionGraphRequest(
    string DepotFile,
    int MaxRevisions,
    RevisionGraphHistoryMode HistoryMode,
    RevisionGraphDirection Direction,
    IReadOnlyList<string> IncludePathFilters,
    IReadOnlyList<string> ExcludePathFilters);

public enum RevisionGraphHistoryMode
{
    Linear,
    FollowBranches,
    ContentHistory
}

public enum RevisionGraphDirection
{
    AncestorsAndDescendants,
    AncestorsOnly,
    DescendantsOnly
}
```

Recommended Perforce calls by phase:

- M1: `p4 filelog -l -t -mN file` for selected file revisions.
- M2: `p4 filelog -i -l -t -mN file` for followed branch/file history.
- M2: `p4 integrated file` for first-degree integration edges.
- M3: `p4 integrated --into-only file` and/or `p4 integrated -s change --into-only file` for outward flow from a selected change/revision.
- M4: optional `p4 filelog -h` for content history mode when the user explicitly requests content ancestry.

Use bounded defaults. Full branch history and content history can be expensive.

### Parsing Risks

`p4 integrated` tagged output has a documented caveat: tagged `toFile` and `fromFile` can appear opposite to non-tagged output presentation. The graph builder must normalize edge direction from the tagged fields and `How` semantics deliberately, not by guessing from UI labels.

Add tests with sample JSON/tagged records for:

- `branch from` / `branch into`
- `merge from` / `merge into`
- `copy from` / `copy into`
- `ignored`
- `delete from` / `delete into`
- `undid` / `undone by`
- revision ranges like `#3,#5`, `#none,#1`, and single revisions

## Domain Model

Create graph-specific models outside the ViewModel. Suggested folder:

`B4U/Models/RevisionGraph/`

Core records:

```csharp
public sealed record RevisionGraph(
    IReadOnlyList<RevisionGraphLane> Lanes,
    IReadOnlyList<RevisionGraphNode> Nodes,
    IReadOnlyList<RevisionGraphEdge> Edges,
    RevisionGraphNodeId? FocusNodeId,
    RevisionGraphSummary Summary);

public sealed record RevisionGraphNode(
    RevisionGraphNodeId Id,
    string DepotFile,
    long Revision,
    long Change,
    string Action,
    DateTimeOffset SubmittedAt,
    string User,
    string FileType,
    string Description,
    RevisionGraphNodeKind Kind);

public sealed record RevisionGraphEdge(
    RevisionGraphNodeId SourceId,
    RevisionGraphNodeId TargetId,
    RevisionGraphEdgeKind Kind,
    string How,
    string? Change,
    bool IsContentFlow,
    bool IsUndoFlow);
```

Use value objects for IDs to avoid stringly typed joins:

```csharp
public readonly record struct RevisionGraphNodeId(string DepotFile, long Revision);
```

Node kinds:

- Add
- Edit
- Delete
- Branch
- Merge
- Copy
- MoveAdd
- MoveDelete
- Import
- Undo
- Unknown

Edge kinds:

- RevisionNext
- BranchFrom
- BranchInto
- MergeFrom
- MergeInto
- CopyFrom
- CopyInto
- Ignored
- DeleteFrom
- DeleteInto
- Undo
- UndoneBy
- Rename
- UnknownIntegration

Note: current implementation uses `Unknown` for fallback edge kind.

## Service Design

Add a small interface:

`B4U/Services/Base/IRevisionGraphService.cs`

Responsibilities:

- Build a `RevisionGraphRequest` from active file/revision context.
- Query Perforce through `PerforceService` only.
- Parse Perforce records into `RevisionGraph` domain objects.
- Apply include/exclude filters before projection.
- Return graph data independent of Avalonia/Nodify types.

Implementation:

`B4U/Services/RevisionGraphService.cs`

Keep these concerns separate:

- `RevisionGraphService`: orchestration and Perforce calls.
- `RevisionGraphBuilder`: pure model assembly and edge normalization.
- `RevisionGraphLayoutService`: pure lane/order/position projection that emits Avalonia-independent layout coordinates. Convert to `Avalonia.Point` only in the Nodify projection ViewModels.
- `RevisionGraphActionService` or existing workflow services: command execution from selected nodes.

This keeps Perforce parsing testable without Avalonia Headless.

## ViewModel Design

Add:

`B4U/ViewModels/Tools/RevisionGraph/RevisionGraphToolViewModel.cs`

Derive from `ToolViewModelBase`.

State:

- `CurrentPath`
- `CurrentRevisionSpec`
- `Graph`
- `Nodes` projected as `ObservableCollection<RevisionGraphNodeViewModel>` for Nodify
- `Edges` projected as `ObservableCollection<RevisionGraphEdgeViewModel>` for Nodify
- `SelectedNode`
- `SelectedNodes`
- `SelectedEdge`
- `IsLoading`
- `StatusText`
- `HistoryMode`
- `Direction`
- `MaxRevisions`
- `PathFilterText`
- `ShowOnlyRelatedToSelection`
- `ShowIntegrationLabels`
- `SummaryText`

Commands:

- `LoadFromActiveFileCommand`
- `RefreshCommand`
- `OpenChangelistCommand`
- `ShowInHistoryCommand`
- `DiffPreviousCommand`
- `DiffSelectedCommand`
- `GetRevisionCommand`
- `BlameRevisionCommand`
- `CopyRevisionSpecCommand`
- `ExpandRelatedFileCommand`
- `ToggleFullHistoryCommand`
- `ResetViewCommand`

ViewModel should not directly perform diff/sync/blame. Route through existing services:

- `IToolNavigationService` for History, submitted change, Blame.
- `IDiffCoordinatorService` for diffs.
- `ISyncWorkflowService` for get revision.
- `IClipboardService` for copy.

Use `[Reactive]` and `[ReactiveCommand]` from ReactiveUI.SourceGenerators.

## View Design

Add:

- `B4U/Views/Tools/RevisionGraph/RevisionGraphToolView.axaml`
- `B4U/Views/Tools/RevisionGraph/RevisionGraphToolView.axaml.cs`
- Optional node templates under `B4U/Views/Tools/RevisionGraph/` if Nodify templates are large.

Layout:

- Top toolbar: path, mode toggles, max revisions, refresh, reset zoom, legend toggle.
- Left narrow panel: path/file filter tree or simple checklist in M3; initially a collapsible filter panel is enough.
- Center: Nodify editor canvas with revision nodes and integration connections. Use the AvaGraph spike pattern: `ItemsSource` bound to node projections, `Connections` bound to edge projections, `ItemContainerTheme` binding `Location` and `IsSelected` two-way, and `StepConnection` bound to source/target anchor points.
- Right panel: selected node/edge details and primary actions.
- Bottom status strip: result counts, query mode, elapsed time, warning if history is bounded/truncated.

Visual language:

- Nodes should be compact horizontal revision cards, not generic flowchart boxes.
- Use semantic app-owned resources only: `AppIcon.*`, `AppBrush.*`, `AppVar.*`.
- Add new resource keys before use; do not use raw Semi brushes or raw icon literals in feature XAML.
- Use a legend, but keep it collapsible and interactive.
- Selected revision should be visually obvious and should highlight ancestors/descendants/integration partners.

Suggested node content:

- Revision number badge: `#6`
- Changelist chip: `999922`
- Action glyph + action text
- First line of description on hover/details, not always inline
- User/time small metadata in details pane

Suggested edge color semantics:

- Revision sequence: neutral/subtle
- Branch/copy: cool accent
- Merge: success/accent
- Ignored: muted/dashed
- Undo: warning/danger/dashed
- Selected contribution path: high-contrast highlight

## Graph Layout Direction

Avoid auto-layout perfection in M1. Deterministic simple layout is enough:

- X-axis: changelist/time/revision order.
- Y-axis: file/lane path.
- One lane per depot file path.
- Main selected file lane is pinned to the top or center.
- Related files appear below, ordered by first relationship time and path.
- Revision nodes on the same lane connect via `RevisionNext` edges.
- Integration edges cross lanes from source revision to target revision.

Initial layout algorithm, adapted from the AvaGraph spike:

1. Build a dictionary of nodes by `RevisionGraphNodeId`.
2. Assign each node a column. For single-file M1, column can be revision order. For multi-lane graphs, use longest-path depth from roots or changelist/time order, whichever produces fewer backward edges.
3. Assign each lane a row in first-seen order, with the focused file lane pinned to row 0.
4. Emit positions using constants such as `ColumnWidth`, `RowHeight`, `OriginX`, and `OriginY` in one layout service.
5. Project those coordinates into Nodify node `Location` values.

If Nodify's built-in interaction works well, use fixed coordinates generated by `RevisionGraphLayoutService`. Avoid users accidentally dragging nodes in M1 unless drag is harmless and resettable. If dragging remains enabled, provide `Reset Layout` and keep edge anchors reactive so dragged nodes do not break connections.

## Interaction Details

Selection:

- Single node: show revision details, integrations, and actions.
- Two nodes: enable `Diff Selected` if compatible.
- Edge: show integration action, source/target file specs, changelist, and direction.

Highlight menu:

- `Contributed to selected revision`
- `Received from selected revision`
- `Same changelist`
- `Same file only`
- `Clear highlight`

Filtering:

- Path include/exclude text should use depot path patterns.
- Checkbox tree can come later; M1 can expose text filters and lane visibility toggles.
- Always show when results are truncated by `MaxRevisions`.

Context menu actions:

- Open Changelist
- Show in History
- Diff Previous
- Diff Selected
- Get Revision
- Blame at Revision
- Copy Revision Spec
- Copy Depot Path
- Expand Related File

## Tool Registration Tasks

A smaller implementation agent should follow these registration steps:

1. Add `RevisionGraphToolViewModel` as a lazy singleton in `B4U/App.axaml.cs`.
2. Map `RevisionGraphToolViewModel` to `RevisionGraphToolView` in `B4U/ViewLocator.cs`.
3. Inject the tool into `ToolCatalogService` and include it in the primary dock/sidebar.
4. Inject into `DockFactory` if required by current layout construction.
5. Add `AppIcon.Tool.RevisionGraph` in `B4U.UI/Styles/AppIconResources.axaml` and `B4U/Common/AppIconKeys.cs`.
6. Add context menu entry from file contexts and History file revision contexts.
7. Route cross-tool activation through `CommandRelayManager` or `IToolNavigationService`, not direct ViewModel coupling.
8. Document the final tool in `docs/src/content/docs/tools/revision-graph.md` and add it to the Astro tools navigation when implemented.

## Phased Implementation Plan

### Milestone 0: Local Package Spike

Goal: prove NodifyAvalonia can be consumed by B4U.

Deliverables:

- Local `NodifyAvalonia.12.0.0-b4u.1` package in `packages/`.
- B4U package reference.
- Nodify theme resource included only if needed.
- Minimal hidden/scratch view or test demonstrating one node and one connection can render under Avalonia, using the sample-proven `ItemContainerTheme` plus `StepConnection` pattern.

Acceptance:

- `dotnet restore B4U.slnx` succeeds against local package source.
- `dotnet build B4U\B4U.csproj --no-restore` succeeds.
- No raw Semi resource violations introduced in B4U feature XAML.

### Milestone 1: File Revision Graph MVP (Completed)

Goal: graph one selected file's own revisions.

Deliverables:

- `IRevisionGraphService` and `RevisionGraphService`.
- `RevisionGraphBuilder` that turns `FileLogRecord` into revision nodes and sequential edges.
- `RevisionGraphToolViewModel` with load/refresh/select actions.
- `RevisionGraphToolView` with Nodify canvas and details pane. Start from the AvaGraph wiring pattern, but replace raw resources and manual ReactiveUI code with B4U conventions.
- Entry point from file context menu or History file history row.

Scope:

- Use `p4 filelog -l -t -mN file` equivalent.
- One lane only.
- Sequential revision edges only.
- Node selection, details, open changelist, diff previous, get revision, copy revision spec.

Acceptance:

- Selecting a file and opening Revision Graph shows bounded revisions in order.
- Selecting a node shows changelist, user, date, action, file type, description.
- `Open Changelist`, `Diff Previous`, and `Get Revision` route through existing workflow services.
- Unit tests cover graph builder ordering, node IDs, and revision edge creation.

Completion notes:

- Canvas moved from list-only prototype to `NodifyEditor` with node/edge projection.
- Endpoint attachment issue fixed by using Nodify connector anchors instead of synthetic point math.
- Toolbar now includes editor viewport/layout controls needed for investigation workflows.

### Milestone 2: First-Degree Integration Edges

Goal: show related branch/merge/copy/undo edges for the selected file.

Deliverables:

- Extend Perforce API if needed for integration query options.
- Normalize `IntegratedRecord` into graph edges.
- Add related file lanes and edge labels.
- Add selected node relationship highlighting.
- Add legend panel.

Scope:

- Query `p4 integrated file` for first-degree integration records.
- Create placeholder nodes for related revisions when full filelog data is unavailable.
- Hydrate exact missing integration endpoint revisions with bounded `filelog file#rev` calls before projection.

Acceptance:

- Branch, merge, copy, ignored, and undo relationships display with distinct edge kinds.
- Edge details show source/target revision specs and integration action.
- Tests cover tagged `fromFile`/`toFile` normalization and revision range parsing.

Completion notes:

- `RevisionGraphIntegrationNormalizer` maps `How` strings to `RevisionGraphEdgeKind` and parses representative revisions from ranges like `#3,#5` and `#none,#1`.
- `RevisionGraphService` creates integration edges, adds lanes for related files, hydrates missing endpoint revision metadata when Perforce returns an integration endpoint outside the bounded filelog set, and only emits placeholder nodes when that exact `file#rev` lookup is unavailable.
- ViewModel/view now provide legend, relationship highlighting, selected-edge details, and a related-only visibility mode.

### Milestone 3: Follow Branch History And Filters (In Progress)

Goal: make the tool useful on real branch-heavy files without overwhelming the user.

Deliverables:

- History mode toggle: `Linear`, `Follow Branches`, `Content History`.
- Direction toggle: `Ancestors + Descendants`, `Ancestors`, `Descendants`.
- Include/exclude path filters.
- Lane visibility panel.
- Truncation and query-cost messaging.

Scope:

- `Follow Branches` uses `p4 filelog -i`.
- `Content History` uses `p4 filelog -h` only on explicit request.
- `Descendants` can use `p4 integrated --into-only` where appropriate.

Acceptance:

- Users can reduce graph density without re-opening the tool.
- Expensive modes are explicit and visible.
- Filtered-out lanes do not break selected node details or command routing.

### Milestone 4: Workflow Integration (Partially Implemented)

Goal: connect graph insights to existing B4U tools.

Deliverables:

- Context menu and toolbar actions for cross-tool navigation.
- `Show in History` for selected file/lane/revision.
- `Blame at Revision` for selected node.
- `Diff Selected` for two compatible nodes.
- Optional `Open Merge & Copy` seeded by selected edge/source/target.

Implemented subset:

- `Show in History`, `Blame at Revision`, `Open Changelist`, `Diff Previous`, `Get Revision`, and `Copy Revision Spec`.

Remaining for milestone completion:

- `Diff Selected` from two compatible selected nodes.
- Optional Merge & Copy handoff from selected relationship/node context.

Acceptance:

- Graph actions do not duplicate workflow logic.
- All cross-tool behavior routes through existing services or `CommandRelayManager`.
- Multi-select diff is disabled or warns clearly when file specs are incompatible.

### Milestone 5: Polish And Scale

Goal: handle larger real-world graphs comfortably.

Deliverables:

- Navigator/minimap if Nodify supports it or a simple overview panel if not.
- Async hydration for related file lanes.
- Cancellation for in-flight graph loads.
- Query elapsed time and command log integration.
- Saved user preferences for max revisions, mode, and label visibility.

Acceptance:

- Large histories remain responsive during loading.
- Refresh cancels or supersedes older loads safely.
- Tool reset on connection/workspace changes clears stale graph data.

## Testing Plan

Unit tests:

- `RevisionGraphBuilderTests`
- `RevisionGraphEdgeNormalizerTests`
- `RevisionGraphLayoutServiceTests`
- `RevisionGraphProjectionTests` for anchor recomputation and edge subscription disposal
- `RevisionGraphToolViewModelTests`

Avalonia Headless tests:

- View can instantiate with compiled bindings.
- Nodify editor can display minimal graph data.
- Selection updates details pane.

Functional tests:

- Mark with `[Trait("Category", "Functional")]`.
- Use only with explicit permission.
- Seed or identify a real Perforce file with branch/merge/copy history.
- Validate live `p4 integrated` direction and `filelog -i` behavior against actual server output.

## Documentation Updates

When implementation begins, update or create:

- `docs/src/content/docs/tools/revision-graph.md`
- `docs/src/content/docs/tools/README.md`
- `docs/src/data/docsNavigation.ts`
- Existing context menu docs if a new `Revision Graph` action is added.

Keep planning updates in this file until implementation starts. Do not add root-level `docs/` files.

## Open Questions

- Should Revision Graph open automatically for active file changes, or only on explicit user action? Recommendation: explicit action only for M1 to avoid expensive surprise queries.
- Should node positions be user-draggable? Recommendation: fixed deterministic layout in M1, optional drag later.
- Should graph data be cached per file? Recommendation: no persistent cache in M1; in-memory last-result cache can come later if refresh cost is painful.
- Should full content history be default? Recommendation: no. Make `filelog -h` explicit because it can change graph semantics and cost.
- Should this be integrated with Merge & Copy early? Recommendation: not before M4. First prove graph readability and basic actions.

## Smaller-Agent Handoff Summary

Start with Milestone 0, then Milestone 1. Do not attempt full P4V parity first.

Implementation order:

1. Package and reference `NodifyAvalonia.12.0.0-b4u.1` locally.
2. Verify Nodify resource includes using the AvaGraph sample paths.
3. Add graph domain records and pure builder tests.
4. Add `IRevisionGraphService` using existing `PerforceService.FileLogAsync` or a new graph-specific filelog overload with `-l -t` options.
5. Add `RevisionGraphLayoutService` based on the sample longest-path/lane strategy.
6. Add Nodify projection ViewModels with reactive anchors and disposable edge subscriptions.
7. Add `RevisionGraphToolViewModel` and a minimal Nodify view.
8. Register the tool and add one explicit entry point from file context/history file revision context.
9. Validate build and focused tests.
10. Only then add integration edges with `p4 integrated`.


