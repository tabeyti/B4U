# Merge & Copy Tool — Planning & Implementation

**Date**: 2026-04-29  
**Status**: Planning  
**Related**: `docs/src/content/docs/tools/merge-copy.md`, `docs/src/content/docs/tools/branches.md`, `docs/src/content/docs/tools/resolve.md`

---

## Executive Summary (for humans)

This document plans a unified **Merge & Copy** tool that replaces P4V's disjointed branch-mapping tab, integrate menu items, and modal dialogs with a single, cohesive workflow surface.

### What's wrong with P4V

- **Branch specs are orphaned data.** P4V shows them in a flat, unsearchable list with no context about integration state, last merge direction, or pending changes. You stare at "hopper-main-to-upgrade" and have no idea if it's 200 changelists behind or fully caught up.
- **Integration is buried.** Copy, merge, and integrate are separate menu items scattered across context menus. You have to already know which command to use and manually type depot paths or remember branch spec names.
- **No preview.** There's no inline way to see *what* would be integrated before pulling the trigger. `p4 interchanges` exists but P4V doesn't surface it naturally.
- **Modal, form-based editing.** Creating or editing a branch spec opens a modal dialog that looks like a configuration file editor. The view mapping is a raw text area with no validation, no autocomplete, and no visual feedback.
- **No integration history at a glance.** You can't see the last N merges that used a branch spec, who did them, or when.
- **Streams and classic depots are two different worlds.** Stream users use `p4 merge`/`p4 copy` with implicit mappings; classic depot users use `p4 integrate` with explicit branch specs. P4V treats these as completely separate workflows.

### What we're building

A single dockable tool with two integrated workflows:

1. **Branch Specs** — Browse, search, create, edit, and delete branch mapping specifications. Each spec shows live integration state (pending changelists in each direction) so you can see at a glance what needs merging.

2. **Merge/Copy Operations** — A guided workflow to preview, configure, and execute integration operations. Supports both branch-spec-based integration (classic depots) and stream-based merge/copy. Shows `interchanges` preview before execution, routes results to the existing Resolve tool for conflict resolution, and logs everything to Command Log.

The tool is **not** a branch visualizer or stream graph — that's a separate future effort. This tool is the *operational workhorse* for day-to-day integration tasks.

### Key UX improvements over P4V

- **Live integration state on every branch spec** — see pending changelist counts per direction without running a separate command.
- **Interchanges preview** — before any integration, see exactly which changelists and files will be affected. Filter, search, and inspect individual changes.
- **Guided operation builder** — instead of remembering `p4 integrate -b branchspec -s fromFile toFile -c change`, build operations through a step-by-step panel with validated inputs and sensible defaults.
- **Unified classic + stream** — one tool adapts its UI based on whether you're in a stream depot or classic depot. Stream users get `merge`/`copy` semantics; classic users get `integrate` with branch specs. The mental model is the same.
- **Inline branch spec editing** — no modal dialogs. Edit branch specs in a detail panel with depot path autocomplete, mapping validation, and live preview of which files the mapping covers.
- **Integration history** — see recent integrations that used a branch spec, with links to the changelists they produced.

---

## Architecture Overview

```
┌─────────────────────────────────────────────────────────┐
│  MergeCopyToolView (singleton dockable tool)            │
│  ┌─────────────┐  ┌──────────────────────────────────┐  │
│  │ Branch List  │  │ Detail Panel (right)             │  │
│  │ (left)       │  │  ┌────────────────────────────┐  │  │
│  │              │  │  │ Branch Spec Detail          │  │  │
│  │ TreeDataGrid │  │  │  OR                        │  │  │
│  │              │  │  │ Operation Builder           │  │  │
│  │              │  │  │  OR                        │  │  │
│  │              │  │  │ Interchanges Preview       │  │  │
│  │              │  │  └────────────────────────────┘  │  │
│  └─────────────┘  └──────────────────────────────────┘  │
└─────────────────────────────────────────────────────────┘
         │                        │
         ▼                        ▼
   IBranchService          IMergeOperationService
   (branch CRUD +          (integrate/merge/copy
    interchanges)           execution + preview)
         │                        │
         ▼                        ▼
   PerforceService          PerforceService
   (p4 branches,            (p4 integrate, p4 merge,
    p4 branch,               p4 copy, p4 interchanges,
    p4 interchanges,         p4 integrated)
    p4 istat)
```

### Layer Breakdown

| Layer | Components |
|-------|-----------|
| **UI** | `MergeCopyToolView.axaml` — main tool layout; `BranchSpecDetailView` — inline branch editing; `OperationBuilderView` — merge/copy operation setup; `InterchangesPreviewView` — changelist preview grid |
| **Presentation** | `MergeCopyToolViewModel` — tool shell, branch list, selection; `BranchSpecDetailViewModel` — spec viewing/editing; `OperationBuilderViewModel` — operation configuration and execution; `InterchangesPreviewViewModel` — preview results display |
| **Domain/Services** | `IBranchService` / `BranchService` — branch spec CRUD, interchanges queries, integration history; `IMergeOperationService` / `MergeOperationService` — operation execution, progress, result routing |
| **Infrastructure** | `PerforceServiceExtensions.Branch.cs` — new P4 API extension methods; `BranchSpecRecord`, `InterchangeRecord`, `IntegratedRecord` — new records |

---

## P4 API Surface Required

### New Extension Methods (`PerforceServiceExtensions.Branch.cs`)

These follow the established pattern in `PerforceServiceExtensions.Admin.cs` — extension methods on `PerforceService` using `RunAsync`/`RunRawAsync` and `PerforceJsonRecordParser`.

| Method | P4 Command | Returns | Purpose |
|--------|-----------|---------|---------|
| `BranchesAsync(filter?, owner?, maxResults?)` | `p4 branches [-e filter] [-u owner] [-m max]` | `IReadOnlyList<BranchRecord>` | List branch specs |
| `GetBranchSpecAsync(name)` | `p4 branch -o <name>` | `BranchSpecRecord?` | Get branch spec form |
| `SaveBranchSpecAsync(spec)` | `p4 branch -i` | `SpecSaveResult` | Create/update branch spec |
| `DeleteBranchSpecAsync(name)` | `p4 branch -d <name>` | `bool` | Delete branch spec |
| `InterchangesAsync(branchSpec?, fromPath?, toPath?, maxResults?)` | `p4 interchanges [-b branch] [from to]` | `IReadOnlyList<InterchangeRecord>` | Preview pending integrations |
| `IntegratedAsync(path)` | `p4 integrated <path>` | `IReadOnlyList<IntegratedRecord>` | Integration history for a path |
| `IntegratePreviewAsync(...)` | `p4 integrate -n [args]` | `IReadOnlyList<IntegratePreviewRecord>` | Dry-run integrate |
| `IntegrateWithBranchAsync(branchSpec, changelist?, reverse?, preview?)` | `p4 integrate -b <branch> [-r] [-c CL] [-n]` | `string?` | Execute integration via branch spec |
| `CopyAsync(fromPath, toPath, changelist?)` | `p4 copy [args]` | `string?` | Stream-aware copy |
| `CopyWithBranchAsync(branchSpec, changelist?, reverse?)` | `p4 copy -b <branch> [-r] [-c CL]` | `string?` | Copy using branch spec |
| `IstatAsync(stream)` | `p4 istat <stream>` | `IstatRecord?` | Stream integration status |

### New Records (`B4U.Perforce/Records/`)

#### `BranchRecord.cs`
Returned by `p4 branches` (JSON tagged output):
```csharp
public sealed class BranchRecord
{
    public string Branch { get; set; } = string.Empty;    // branch spec name
    public string Owner { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Update { get; set; } = string.Empty;    // date modified
    public string Access { get; set; } = string.Empty;    // date accessed
}
```

#### `BranchSpecRecord.cs`
Returned by `p4 branch -o` (form-parsed):
```csharp
public sealed class BranchSpecRecord
{
    public string Branch { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Options { get; set; } = string.Empty;   // "locked" or "unlocked"
    public string ViewText { get; set; } = string.Empty;  // multiline view mapping
    public string Update { get; set; } = string.Empty;
    public string Access { get; set; } = string.Empty;

    // Parsed convenience properties
    public bool IsLocked => Options.Contains("locked", StringComparison.OrdinalIgnoreCase);
    public IReadOnlyList<BranchViewMapping> ViewMappings => ParseViewMappings(ViewText);
}
```

#### `BranchViewMapping.cs`
Parsed from view text lines:
```csharp
public sealed class BranchViewMapping
{
    public string LeftPath { get; set; } = string.Empty;   // source depot path
    public string RightPath { get; set; } = string.Empty;  // target depot path
    public bool IsExclusion { get; set; }                   // line starts with "-"
}
```

#### `InterchangeRecord.cs`
Returned by `p4 interchanges`:
```csharp
public sealed class InterchangeRecord
{
    public string Change { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public string Desc { get; set; } = string.Empty;       // truncated description
}
```

#### `IntegratedRecord.cs`
Returned by `p4 integrated`:
```csharp
public sealed class IntegratedRecord
{
    public string FromFile { get; set; } = string.Empty;
    public string FromRev { get; set; } = string.Empty;
    public string ToFile { get; set; } = string.Empty;
    public string ToRev { get; set; } = string.Empty;
    public string How { get; set; } = string.Empty;        // "copy from", "merge from", "branch from", etc.
    public string Change { get; set; } = string.Empty;
}
```

#### `IntegratePreviewRecord.cs`
Returned by `p4 integrate -n`:
```csharp
public sealed class IntegratePreviewRecord
{
    public string DepotFile { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;     // "integrate", "branch", "delete"
    public string FromFile { get; set; } = string.Empty;
    public string StartFromRev { get; set; } = string.Empty;
    public string EndFromRev { get; set; } = string.Empty;
}
```

#### `IstatRecord.cs`
Returned by `p4 istat`:
```csharp
public sealed class IstatRecord
{
    public string Stream { get; set; } = string.Empty;
    public string Parent { get; set; } = string.Empty;
    public string ParentType { get; set; } = string.Empty;
    public bool ToParentMerge { get; set; }
    public bool ToParentCopy { get; set; }
    public bool FromParentMerge { get; set; }
    public bool FromParentCopy { get; set; }
    // firm/firmerThanParent status
}
```

---

## Milestones

### Milestone 1: P4 API Layer — Branch Specs & Interchanges

**Goal:** Wire up all P4 commands needed for branch spec management and integration preview.

**Files to create:**
- `B4U.Perforce/Records/BranchRecord.cs`
- `B4U.Perforce/Records/BranchSpecRecord.cs`
- `B4U.Perforce/Records/BranchViewMapping.cs`
- `B4U.Perforce/Records/InterchangeRecord.cs`
- `B4U.Perforce/Records/IntegratedRecord.cs`
- `B4U.Perforce/Records/IntegratePreviewRecord.cs`
- `B4U.Perforce/Records/IstatRecord.cs`
- `B4U.Perforce/Extensions/PerforceServiceExtensions.Branch.cs`

**Implementation details:**

1. **`BranchesAsync`** — `p4 branches` returns JSON tagged output. Parse with `PerforceJsonRecordParser.ParseRecords<BranchRecord>()`. Support optional `-e` (name filter), `-u` (owner filter), `-m` (max results) flags.

2. **`GetBranchSpecAsync`** — `p4 branch -o <name>` returns a form. Parse with `PerforceFormUtilities` (same pattern as `GetStreamSpecAsync` in `PerforceServiceExtensions.Admin.cs`). Read fields: Branch, Owner, Description, Options, Update, Access. Read the `View` multiline field for the mapping text.

3. **`SaveBranchSpecAsync`** — Load template via `p4 branch -o <name>`, update fields with `PerforceFormUtilities.ReplaceSingleLineField/ReplaceMultilineField`, then `RunWithInputAsync("branch", ["-i"], () => updatedSpec)`. Return `SpecSaveResult` using the existing `SaveSpecAsync` helper.

4. **`DeleteBranchSpecAsync`** — `RunRawAsync("branch", ["-d", name])`. Return true on success.

5. **`InterchangesAsync`** — `p4 interchanges` supports two forms:
   - With branch spec: `p4 interchanges -b branchspec` (forward) or `-b branchspec -r` (reverse)
   - With paths: `p4 interchanges //from/... //to/...`
   - Parse JSON tagged output as `InterchangeRecord`.

6. **`IntegratePreviewAsync`** — `p4 integrate -n` (preview mode). Accepts the same args as real integrate but adds `-n`. Parse output for file actions.

7. **`IntegrateWithBranchAsync`** — Real execution of `p4 integrate -b <branch>`. Supports `-r` (reverse), `-c CL` (target changelist). Returns raw output for logging.

8. **`CopyAsync` / `CopyWithBranchAsync`** — `p4 copy` variants. Same pattern.

9. **`IntegratedAsync`** — `p4 integrated <path>` for history. Parse tagged output.

10. **`IstatAsync`** — `p4 istat <stream>` for stream integration status. Parse tagged output.

**Tests (`B4U.Tests/BranchApiTests.cs`):**
- Parse `BranchRecord` from sample JSON
- Parse `BranchSpecRecord` from sample form text
- Parse `BranchViewMapping` from view text (including exclusions)
- Parse `InterchangeRecord` from sample JSON
- Parse `IntegratePreviewRecord` from sample JSON
- Parse `IstatRecord` from sample JSON
- Validate `BranchSpecRecord.ViewMappings` parsed correctly
- Validate `BranchSpecRecord.IsLocked` computed property

**Exit criteria:** All records parse correctly from sample P4 output. Extension methods compile and follow the established pattern.

---

### Milestone 2: Branch Service Layer

**Goal:** Create the domain service that the tool's ViewModels will consume.

**Files to create:**
- `B4U/Services/Base/IBranchService.cs`
- `B4U/Services/BranchService.cs`

**`IBranchService` interface:**

```csharp
public interface IBranchService
{
    // Branch spec CRUD
    Task<IReadOnlyList<BranchRecord>> ListBranchesAsync(
        string? nameFilter = null,
        string? ownerFilter = null,
        int maxResults = 500,
        CancellationToken ct = default);

    Task<BranchSpecRecord?> GetBranchSpecAsync(string name, CancellationToken ct = default);
    Task<SpecSaveResult> SaveBranchSpecAsync(BranchSpecRecord spec, CancellationToken ct = default);
    Task<bool> DeleteBranchSpecAsync(string name, CancellationToken ct = default);

    // Integration preview
    Task<IReadOnlyList<InterchangeRecord>> GetInterchangesAsync(
        string branchSpec,
        bool reverse = false,
        int maxResults = 200,
        CancellationToken ct = default);

    Task<IReadOnlyList<InterchangeRecord>> GetInterchangesByPathAsync(
        string fromPath,
        string toPath,
        int maxResults = 200,
        CancellationToken ct = default);

    // Integration history
    Task<IReadOnlyList<IntegratedRecord>> GetIntegrationHistoryAsync(
        string depotPath,
        CancellationToken ct = default);

    // Integration preview (dry run)
    Task<IReadOnlyList<IntegratePreviewRecord>> PreviewIntegrateAsync(
        string branchSpec,
        bool reverse = false,
        string? targetChangelist = null,
        CancellationToken ct = default);

    // Stream integration status
    Task<IstatRecord?> GetStreamIntegrationStatusAsync(
        string stream,
        CancellationToken ct = default);
}
```

**`BranchService` implementation:**
- Constructor takes `PerforceService` (DI injected).
- Each method delegates to the corresponding `PerforceServiceExtensions.Branch` method.
- Wraps calls with structured logging via `SerilogTimings`.
- Validates inputs (null/empty checks) before hitting P4.

**DI registration** in `App.axaml.cs`:
```csharp
SplatRegistrations.RegisterLazySingleton<IBranchService, BranchService>();
```

**Tests (`B4U.Tests/BranchServiceTests.cs`):**
- Test input validation (empty branch name returns null/empty)
- Test that methods delegate to P4 service correctly (using a stub/mock PerforceService if feasible, or testing at the parsing layer)

**Exit criteria:** `IBranchService` is registered, compiles, and tests pass.

---

### Milestone 3: Merge Operation Service Layer

**Goal:** Create the service that orchestrates merge/copy/integrate execution.

**Files to create:**
- `B4U/Services/Base/IMergeOperationService.cs`
- `B4U/Services/MergeOperationService.cs`
- `B4U/Models/MergeCopy/MergeOperationRequest.cs`
- `B4U/Models/MergeCopy/MergeOperationResult.cs`
- `B4U/Models/MergeCopy/MergeOperationType.cs`

**Models:**

```csharp
public enum MergeOperationType
{
    Integrate,  // p4 integrate — classic, respects branch spec directions
    Merge,      // p4 merge — stream-aware merge
    Copy        // p4 copy — propagate without merge (no resolve needed)
}

public sealed class MergeOperationRequest
{
    public MergeOperationType Type { get; init; }
    public string? BranchSpec { get; init; }           // null for path-based or stream ops
    public string? FromPath { get; init; }             // explicit source path
    public string? ToPath { get; init; }               // explicit target path
    public string? TargetChangelist { get; init; }     // null = default CL
    public bool Reverse { get; init; }                 // swap source/target direction
    public bool PreviewOnly { get; init; }             // -n flag
}

public sealed class MergeOperationResult
{
    public bool Success { get; init; }
    public string RawOutput { get; init; } = string.Empty;
    public int FilesAffected { get; init; }
    public int FilesNeedingResolve { get; init; }
    public string? TargetChangelist { get; init; }
    public string? ErrorMessage { get; init; }
}
```

**`IMergeOperationService` interface:**

```csharp
public interface IMergeOperationService
{
    Task<MergeOperationResult> ExecuteAsync(
        MergeOperationRequest request,
        CancellationToken ct = default);

    Task<MergeOperationResult> PreviewAsync(
        MergeOperationRequest request,
        CancellationToken ct = default);
}
```

**`MergeOperationService` implementation:**
- Constructor takes `PerforceService` and `ICommandLogService`.
- `ExecuteAsync` dispatches to `IntegrateWithBranchAsync`, `MergeFromStreamAsync`, or `CopyWithBranchAsync` based on `MergeOperationType`.
- Parses raw output to extract affected file count, resolve-needed count, and target changelist.
- Logs the operation to `ICommandLogService`.
- `PreviewAsync` calls `ExecuteAsync` with `PreviewOnly = true` forced.

**Tests (`B4U.Tests/MergeOperationServiceTests.cs`):**
- Test request validation
- Test correct P4 command dispatch per `MergeOperationType`
- Test result parsing from sample P4 output

**Exit criteria:** Service compiles, is DI-registered, and tests pass.

---

### Milestone 4: Tool Shell — Branch List & Detail Panel

**Goal:** Create the dockable tool with a branch spec list on the left and a detail panel on the right.

**Files to create:**
- `B4U/ViewModels/Tools/MergeCopy/MergeCopyToolViewModel.cs`
- `B4U/ViewModels/Tools/MergeCopy/BranchListItemViewModel.cs`
- `B4U/ViewModels/Tools/MergeCopy/BranchSpecDetailViewModel.cs`
- `B4U/Views/Tools/MergeCopy/MergeCopyToolView.axaml`
- `B4U/Views/Tools/MergeCopy/MergeCopyToolView.axaml.cs`
- `B4U/Views/Tools/MergeCopy/BranchSpecDetailView.axaml`
- `B4U/Views/Tools/MergeCopy/BranchSpecDetailView.axaml.cs`

**Files to modify:**
- `B4U/App.axaml.cs` — DI registration
- `B4U/ViewLocator.cs` — VM→View mapping
- `B4U/Composition/ToolRegistrations.cs` — lazy tool catalog entry
- `B4U/ViewModels/DockFactory.cs` — dock placement

#### `MergeCopyToolViewModel`

Inherits `ToolViewModelBase`. This is the tool shell.

**Properties:**
| Property | Type | Description |
|----------|------|-------------|
| `Branches` | `ObservableCollection<BranchListItemViewModel>` | All loaded branch specs |
| `BranchesSource` | `FlatTreeDataGridSource<BranchListItemViewModel>` | TreeDataGrid source |
| `SelectedBranch` | `BranchListItemViewModel?` | Currently selected branch |
| `NameFilter` | `string` | Filter branch list by name |
| `OwnerFilter` | `string` | Filter by owner (default: all) |
| `ShowMyBranchesOnly` | `bool` | Quick toggle to filter to current user |
| `IsLoading` | `bool` | Loading indicator |
| `DetailPanel` | `BranchSpecDetailViewModel` | Right-side detail |
| `IsStreamMode` | `bool` | True when connected to a stream depot |

**Commands:**
| Command | Trigger | Description |
|---------|---------|-------------|
| `RefreshCommand` | Button / F5 | Reload branch list |
| `NewBranchCommand` | Button | Open detail panel in create mode |
| `DeleteBranchCommand` | Context menu / Delete key | Delete selected branch spec |
| `MergeUsingBranchCommand` | Context menu / button | Open operation builder for selected branch |

**Behavior:**
- On load/refresh, calls `IBranchService.ListBranchesAsync()`.
- Populates `Branches` collection; TreeDataGrid renders them.
- On selection change, loads full spec via `IBranchService.GetBranchSpecAsync()` into `DetailPanel`.
- `NameFilter` and `OwnerFilter` drive reactive filtering of the `BranchesSource` — use `WhenAnyValue` with debounce (300ms) to avoid hammering the server.

**TreeDataGrid columns:**
| Column | Width | Content |
|--------|-------|---------|
| Name | 250* | Branch spec name |
| Owner | 120 | Owner username |
| Description | 300* | Truncated description |
| Updated | 140 | Last modified date |
| Pending ← | 60 | Count of interchanges forward (lazy-loaded) |
| Pending → | 60 | Count of interchanges reverse (lazy-loaded) |

The **Pending ←/→ columns** are the killer feature. They show how many changelists are waiting to be integrated in each direction. These are loaded asynchronously per-row after the initial branch list loads, to avoid blocking. Use `ValueTask` and a background queue to batch these `interchanges` queries (they can be expensive on large repos).

#### `BranchListItemViewModel`

Small VM for each row in the branch list.

```csharp
public sealed class BranchListItemViewModel : ViewModelBase
{
    public string Name { get; }
    public string Owner { get; }
    public string Description { get; }
    public DateTimeOffset? Updated { get; }
    public DateTimeOffset? Accessed { get; }

    [Reactive] private int? _pendingForward;     // interchanges count (source → target)
    [Reactive] private int? _pendingReverse;     // interchanges count (target → source)
    [Reactive] private bool _isLoadingCounts;
}
```

#### `BranchSpecDetailViewModel`

Displays and edits a single branch spec in the right panel.

**Properties:**
| Property | Type | Description |
|----------|------|-------------|
| `BranchName` | `string` | Spec name (editable in create mode) |
| `Owner` | `string` | Owner (editable) |
| `Description` | `string` | Description (editable) |
| `IsLocked` | `bool` | Locked option |
| `ViewMappings` | `ObservableCollection<BranchViewMappingViewModel>` | Parsed view lines |
| `IsEditing` | `bool` | Whether in edit mode |
| `IsNewSpec` | `bool` | Whether creating a new spec |
| `IsDirty` | `bool` | Whether there are unsaved changes |
| `HasError` | `string?` | Validation error message |

**Commands:**
| Command | Trigger | Description |
|---------|---------|-------------|
| `EditCommand` | Button | Toggle edit mode |
| `SaveCommand` | Button | Save spec via `IBranchService.SaveBranchSpecAsync` |
| `CancelEditCommand` | Button / Escape | Discard changes, exit edit mode |
| `AddMappingLineCommand` | Button | Add a new view mapping row |
| `RemoveMappingLineCommand` | Button per row | Remove a mapping row |
| `MergeForwardCommand` | Button | Open operation builder: source → target |
| `MergeReverseCommand` | Button | Open operation builder: target → source |

**View mapping editing:**

Each mapping line is a `BranchViewMappingViewModel` with:
- `LeftPath` (string, editable TextBox with depot autocomplete)
- `RightPath` (string, editable TextBox with depot autocomplete)
- `IsExclusion` (bool, toggle)

In edit mode, mappings are displayed as editable rows in a mini-grid. In view mode, they're displayed as styled text with source/target alignment.

#### `MergeCopyToolView.axaml`

Layout: `DrawerPage` or `Grid ColumnDefinitions="*,Auto,2*"` with:
- **Left panel**: Filter bar (TextBox + "My Branches" toggle) + TreeDataGrid of branches
- **Splitter**: `GridSplitter` for resizing
- **Right panel**: `BranchSpecDetailView` (or empty state with "Select a branch spec")

The right panel switches content based on state:
- No selection → empty state with icon and "Select a branch mapping to view details"
- Branch selected → `BranchSpecDetailView` showing spec details
- Operation in progress → `OperationBuilderView` (Milestone 6)

#### Docking Registration

Follow the standard pattern from AGENTS.md § 6:

1. Register `MergeCopyToolViewModel` as lazy singleton in `App.axaml.cs`.
2. Map `MergeCopyToolViewModel` → `MergeCopyToolView` in `ViewLocator.cs`.
3. Add to `ToolCatalogService` with icon `mdi-source-merge`, title "Merge & Copy".
4. Inject into `DockFactory` and place into a `ToolDock`.
5. Add to right-hand tool sidebar.

**Tests (`B4U.Tests/MergeCopyToolViewModelTests.cs`):**
- Test that refresh populates `Branches` collection
- Test that filter changes trigger re-query
- Test that selection loads detail spec
- Test that "My Branches" toggle sets `OwnerFilter` to current user
- Test `NewBranchCommand` puts detail in create mode
- Test `DeleteBranchCommand` calls service and removes from list

**Tests (`B4U.Tests/BranchSpecDetailViewModelTests.cs`):**
- Test loading a spec populates all fields
- Test edit mode toggling
- Test save calls service with correct data
- Test cancel reverts to original values
- Test `IsDirty` tracking
- Test mapping add/remove
- Test validation (empty name rejected, empty view rejected)

**Exit criteria:** Tool appears in dock, loads branch list, selection shows detail, edit/save/delete work end-to-end. Tests pass.

---

### Milestone 5: Interchanges Preview

**Goal:** When a branch spec is selected, show pending integration changelists in each direction. Provide a preview grid the user can browse before initiating an operation.

**Files to create:**
- `B4U/ViewModels/Tools/MergeCopy/InterchangesPreviewViewModel.cs`
- `B4U/Views/Tools/MergeCopy/InterchangesPreviewView.axaml`
- `B4U/Views/Tools/MergeCopy/InterchangesPreviewView.axaml.cs`

#### `InterchangesPreviewViewModel`

**Properties:**
| Property | Type | Description |
|----------|------|-------------|
| `BranchSpec` | `string` | The branch spec being previewed |
| `Direction` | `IntegrationDirection` | Forward or Reverse |
| `Interchanges` | `ObservableCollection<InterchangeItemViewModel>` | Pending changelists |
| `InterchangesSource` | `FlatTreeDataGridSource<InterchangeItemViewModel>` | TreeDataGrid source |
| `IsLoading` | `bool` | Loading indicator |
| `TotalCount` | `int` | Total pending changelists |
| `SelectedInterchange` | `InterchangeItemViewModel?` | Selected changelist for inspection |

```csharp
public enum IntegrationDirection
{
    Forward,  // source → target (normal)
    Reverse   // target → source (-r flag)
}
```

**Commands:**
| Command | Trigger | Description |
|---------|---------|-------------|
| `RefreshCommand` | Button | Reload interchanges |
| `IntegrateAllCommand` | Button | Initiate integration of all pending changes |
| `IntegrateSelectedCommand` | Button | Integrate only selected changelists |
| `ShowChangeDetailsCommand` | Double-click / Enter | Open change details for selected CL |

**TreeDataGrid columns:**
| Column | Width | Content |
|--------|-------|---------|
| Change | 80 | Changelist number (link to Change Details) |
| User | 100 | Author |
| Date | 140 | Submit date |
| Description | *fill | Truncated description |

**Behavior:**
- Loaded lazily when user clicks "Show Pending" or selects the Interchanges tab in the detail panel.
- Calls `IBranchService.GetInterchangesAsync(branchSpec, reverse, maxResults: 500)`.
- Double-clicking a changelist opens it in the Change Details tool (via `IToolNavigationService` or `CommandRelayManager`).
- "Integrate All" and "Integrate Selected" route to the Operation Builder (Milestone 6).

#### `InterchangeItemViewModel`

```csharp
public sealed class InterchangeItemViewModel
{
    public int ChangeNumber { get; }
    public string User { get; }
    public DateTimeOffset Date { get; }
    public string Description { get; }
}
```

**Integration into detail panel:**

The `BranchSpecDetailView` right panel uses a `TabbedPage` with:
- **Details tab** — spec metadata, view mappings, edit controls
- **Pending → tab** — `InterchangesPreviewView` (forward direction)
- **← Pending tab** — `InterchangesPreviewView` (reverse direction)
- **History tab** — recent integrations using this branch spec (Milestone 7)

The tab headers show the pending counts: "Pending → (42)" and "← Pending (7)" so the user immediately sees the magnitude.

**Tests (`B4U.Tests/InterchangesPreviewViewModelTests.cs`):**
- Test loading interchanges populates grid
- Test empty result shows appropriate message
- Test direction flag correctly passed
- Test "Integrate All" creates correct `MergeOperationRequest`
- Test change selection routes to Change Details

**Exit criteria:** Interchanges tabs appear in detail panel, load correctly, and counts display in tab headers. Tests pass.

---

### Milestone 6: Operation Builder

**Goal:** A guided panel for configuring and executing merge/copy/integrate operations. This replaces P4V's scattered menu items with a focused, step-by-step workflow.

**Files to create:**
- `B4U/ViewModels/Tools/MergeCopy/OperationBuilderViewModel.cs`
- `B4U/Views/Tools/MergeCopy/OperationBuilderView.axaml`
- `B4U/Views/Tools/MergeCopy/OperationBuilderView.axaml.cs`

#### `OperationBuilderViewModel`

This is the core UX improvement. Instead of typing P4 commands or navigating menus, the user fills in a structured form.

**Properties:**
| Property | Type | Description |
|----------|------|-------------|
| `OperationType` | `MergeOperationType` | Integrate / Merge / Copy |
| `SourceMode` | `SourceMode` | BranchSpec / DirectPaths / Stream |
| `BranchSpecName` | `string?` | Selected branch spec (if SourceMode = BranchSpec) |
| `FromPath` | `string?` | Source depot path (if SourceMode = DirectPaths) |
| `ToPath` | `string?` | Target depot path (if SourceMode = DirectPaths) |
| `SourceStream` | `string?` | Source stream (if SourceMode = Stream) |
| `IsReverse` | `bool` | Reverse direction |
| `TargetChangelist` | `string?` | Target CL (null = default) |
| `AvailableChangelists` | `ObservableCollection<string>` | Pending CLs for selection |
| `PreviewResults` | `ObservableCollection<IntegratePreviewItemViewModel>` | Dry-run results |
| `PreviewSource` | `FlatTreeDataGridSource<...>` | TreeDataGrid for preview |
| `IsPreviewLoaded` | `bool` | Whether preview has been run |
| `IsExecuting` | `bool` | Operation in progress |
| `Result` | `MergeOperationResult?` | Last operation result |
| `HasFilesNeedingResolve` | `bool` | Result has unresolved files |

```csharp
public enum SourceMode
{
    BranchSpec,    // using a named branch spec
    DirectPaths,   // explicit from/to depot paths
    Stream         // stream-based merge/copy
}
```

**Commands:**
| Command | Trigger | Description |
|---------|---------|-------------|
| `PreviewCommand` | Button | Run dry-run integration, populate preview grid |
| `ExecuteCommand` | Button | Execute the integration for real |
| `CancelCommand` | Button / Escape | Close the operation builder |
| `OpenResolveCommand` | Button (shown after execute) | Navigate to Resolve tool |
| `BrowseBranchSpecCommand` | Button | Open branch spec picker |
| `SelectTargetChangelistCommand` | Dropdown | Pick or create target CL |

**Workflow:**

```
Step 1: Configure
  ├── Choose operation type (Integrate / Merge / Copy)
  ├── Choose source mode (Branch Spec / Direct Paths / Stream)
  ├── Fill in source/target details
  └── Choose target changelist (optional)
           │
Step 2: Preview
  ├── Click "Preview" button
  ├── Dry-run shows affected files in a TreeDataGrid
  ├── Each row: depot file, action (integrate/branch/delete), source revision range
  └── User reviews the list
           │
Step 3: Execute
  ├── Click "Execute" button
  ├── Progress indicator during execution
  ├── Result summary: X files integrated, Y need resolve
  └── If files need resolve → "Open Resolve Tool" button
```

**View layout:**

The Operation Builder is a panel that replaces the detail panel in the right side of the tool. It has a vertical flow:

1. **Header bar** — Operation type selector (segmented button: Integrate | Merge | Copy) + Close button
2. **Source configuration** — Adaptive form based on `SourceMode`:
   - BranchSpec: branch spec name ComboBox/AutoComplete + Reverse toggle
   - DirectPaths: From path TextBox + To path TextBox (with depot autocomplete)
   - Stream: Source stream selector
3. **Target changelist** — ComboBox with "Default" + pending CLs
4. **Preview button** — "Preview Changes" with file count badge after preview
5. **Preview grid** — TreeDataGrid of affected files (hidden until preview runs)
6. **Execute button** — "Execute Integration" (disabled until preview is reviewed)
7. **Result panel** — Success/error message + "Open Resolve Tool" button if needed

**Key UX decisions:**
- **Preview is mandatory before execution.** The Execute button is disabled until the user has run a preview. This prevents accidental large integrations.
- **Operation type adapts to context.** If connected to a stream depot, default to Merge. If classic, default to Integrate. Copy is always available.
- **Pre-filled from branch spec.** When launched from a branch spec's "Merge Forward" button, the operation builder opens pre-configured with that branch spec and direction.
- **Target CL selection** shows existing pending CLs (from `PerforceService`) plus a "New Changelist..." option that creates one on the fly.

**Tests (`B4U.Tests/OperationBuilderViewModelTests.cs`):**
- Test preview calls service with correct request
- Test execute is disabled until preview is loaded
- Test result populates correctly
- Test pre-fill from branch spec
- Test operation type switching clears preview
- Test reverse toggle
- Test target changelist selection
- Test "Open Resolve" navigates to Resolve tool
- Test cancel closes the builder

**Exit criteria:** Operation builder opens from branch detail, previews work, execute triggers real P4 operation, result routes to Resolve tool. Tests pass.

---

### Milestone 7: Integration History & Polish

**Goal:** Add integration history tab, refine UX, add context menu integrations with other tools.

**Files to create:**
- `B4U/ViewModels/Tools/MergeCopy/IntegrationHistoryViewModel.cs`
- `B4U/Views/Tools/MergeCopy/IntegrationHistoryView.axaml`
- `B4U/Views/Tools/MergeCopy/IntegrationHistoryView.axaml.cs`

**Files to modify:**
- `B4U/Services/FileContextMenuService.cs` — add "Merge/Copy Using Branch Spec..." context menu item
- `B4U/Services/CommandRelayManager.cs` — add cross-tool integration methods

#### Integration History Tab

The fourth tab in the branch spec detail panel. Shows recent integrations that used this branch spec.

**Data source:** Combine `p4 changes -i` (submitted changes that touch the target side of the branch mapping) or parse `p4 integrated` output to find changelists that resulted from integrations through this branch spec.

**TreeDataGrid columns:**
| Column | Width | Content |
|--------|-------|---------|
| Change | 80 | Resulting changelist |
| Direction | 80 | → or ← |
| User | 100 | Who performed the integration |
| Date | 140 | When |
| Files | 60 | File count |
| Description | *fill | CL description |

#### Context Menu Integration

Add to `FileContextMenuService.BuildFor`:
- **"Integrate/Merge..."** — available on depot file/directory selections. Opens the Merge & Copy tool's Operation Builder pre-filled with the selected path as the source.

Add to Pending tool changelist context menu:
- **"Integrate Into..."** — opens the Operation Builder with the selected CL's files as the source, allowing the user to pick a target via branch spec.

#### Cross-Tool Navigation

Add to `CommandRelayManager`:
- `ShowMergeCopyToolAsync()` — activates the Merge & Copy tool.
- `ShowMergeCopyForBranchAsync(string branchSpec)` — activates tool and selects the given branch spec.
- `OpenOperationBuilderAsync(MergeOperationRequest request)` — opens the Operation Builder pre-configured.

Add to `IToolNavigationService`:
- `OpenMergeCopyAsync(string? branchSpec = null)` — entry point for other tools.

#### Stream Integration Status

When connected to a stream depot, the tool header or a banner shows the current stream's integration status from `p4 istat`:
- "Merge from parent available" / "Copy to parent available" / "Up to date"
- Quick-action buttons: "Merge Down" / "Copy Up" that open the Operation Builder pre-configured for the stream merge/copy.

#### Polish Items

- **Loading states** — Skeleton loaders for branch list and detail panel.
- **Error handling** — Toast notifications for failed operations via `INotificationService`.
- **Empty states** — Illustrated empty states for "No branch specs found" and "No pending integrations".
- **Keyboard shortcuts** — F5 refresh, Delete for delete spec, Ctrl+N for new spec, Ctrl+Enter for execute in operation builder.
- **Column persistence** — TreeDataGrid column widths saved in `UserSettings`.

**Tests:**
- Integration history loading and display
- Context menu item visibility conditions
- Cross-tool navigation routing
- Stream integration status display

**Exit criteria:** Full tool is polished and integrated with the rest of B4U. All tests pass.

---

### Milestone 8: Stream-Aware Enhancements

**Goal:** Enhance the tool for stream depot workflows — the other half of the user base.

**When connected to a stream depot:**

1. **Stream integration panel** replaces branch spec list as the primary view. Shows:
   - Current stream name and type
   - Parent stream
   - Integration status (from `p4 istat`)
   - Quick-action buttons: "Merge Down" (from parent), "Copy Up" (to parent)
   - Recent integration history for this stream

2. **Branch specs still accessible** via a toggle/tab ("Branch Specs" / "Stream Integration"). Some stream users still use branch specs for cross-stream integrations that don't follow the parent/child hierarchy.

3. **Stream merge/copy operations** use `p4 merge` and `p4 copy` instead of `p4 integrate`. The Operation Builder adapts:
   - Source mode defaults to "Stream" instead of "BranchSpec"
   - "From stream" selector pre-filled with parent stream
   - Direction shown as "Merge Down" / "Copy Up" with clear labeling

4. **Interchanges for streams** — `p4 interchanges -S stream [-r]` to show pending changes between stream and parent.

**Tests:**
- Stream mode detection
- `p4 istat` parsing and display
- Stream merge/copy operation dispatch
- Mode toggle between Stream Integration and Branch Specs

**Exit criteria:** Stream users have a first-class experience. Tests pass.

---

## File Inventory (all milestones)

### New Files

| File | Milestone | Purpose |
|------|-----------|---------|
| `B4U.Perforce/Records/BranchRecord.cs` | M1 | `p4 branches` output |
| `B4U.Perforce/Records/BranchSpecRecord.cs` | M1 | `p4 branch -o` form |
| `B4U.Perforce/Records/BranchViewMapping.cs` | M1 | Parsed view mapping line |
| `B4U.Perforce/Records/InterchangeRecord.cs` | M1 | `p4 interchanges` output |
| `B4U.Perforce/Records/IntegratedRecord.cs` | M1 | `p4 integrated` output |
| `B4U.Perforce/Records/IntegratePreviewRecord.cs` | M1 | `p4 integrate -n` output |
| `B4U.Perforce/Records/IstatRecord.cs` | M1 | `p4 istat` output |
| `B4U.Perforce/Extensions/PerforceServiceExtensions.Branch.cs` | M1 | P4 branch/integrate API methods |
| `B4U/Services/Base/IBranchService.cs` | M2 | Branch service interface |
| `B4U/Services/BranchService.cs` | M2 | Branch service implementation |
| `B4U/Services/Base/IMergeOperationService.cs` | M3 | Merge operation service interface |
| `B4U/Services/MergeOperationService.cs` | M3 | Merge operation service implementation |
| `B4U/Models/MergeCopy/MergeOperationType.cs` | M3 | Operation type enum |
| `B4U/Models/MergeCopy/MergeOperationRequest.cs` | M3 | Operation request model |
| `B4U/Models/MergeCopy/MergeOperationResult.cs` | M3 | Operation result model |
| `B4U/ViewModels/Tools/MergeCopy/MergeCopyToolViewModel.cs` | M4 | Tool shell VM |
| `B4U/ViewModels/Tools/MergeCopy/BranchListItemViewModel.cs` | M4 | Branch list row VM |
| `B4U/ViewModels/Tools/MergeCopy/BranchSpecDetailViewModel.cs` | M4 | Branch spec detail VM |
| `B4U/Views/Tools/MergeCopy/MergeCopyToolView.axaml` | M4 | Tool shell view |
| `B4U/Views/Tools/MergeCopy/MergeCopyToolView.axaml.cs` | M4 | Tool shell code-behind |
| `B4U/Views/Tools/MergeCopy/BranchSpecDetailView.axaml` | M4 | Branch detail view |
| `B4U/Views/Tools/MergeCopy/BranchSpecDetailView.axaml.cs` | M4 | Branch detail code-behind |
| `B4U/ViewModels/Tools/MergeCopy/InterchangesPreviewViewModel.cs` | M5 | Interchanges preview VM |
| `B4U/Views/Tools/MergeCopy/InterchangesPreviewView.axaml` | M5 | Interchanges preview view |
| `B4U/Views/Tools/MergeCopy/InterchangesPreviewView.axaml.cs` | M5 | Interchanges preview code-behind |
| `B4U/ViewModels/Tools/MergeCopy/OperationBuilderViewModel.cs` | M6 | Operation builder VM |
| `B4U/Views/Tools/MergeCopy/OperationBuilderView.axaml` | M6 | Operation builder view |
| `B4U/Views/Tools/MergeCopy/OperationBuilderView.axaml.cs` | M6 | Operation builder code-behind |
| `B4U/ViewModels/Tools/MergeCopy/IntegrationHistoryViewModel.cs` | M7 | Integration history VM |
| `B4U/Views/Tools/MergeCopy/IntegrationHistoryView.axaml` | M7 | Integration history view |
| `B4U/Views/Tools/MergeCopy/IntegrationHistoryView.axaml.cs` | M7 | Integration history code-behind |
| `B4U.Tests/BranchApiTests.cs` | M1 | P4 record parsing tests |
| `B4U.Tests/BranchServiceTests.cs` | M2 | Branch service tests |
| `B4U.Tests/MergeOperationServiceTests.cs` | M3 | Merge operation service tests |
| `B4U.Tests/MergeCopyToolViewModelTests.cs` | M4 | Tool shell VM tests |
| `B4U.Tests/BranchSpecDetailViewModelTests.cs` | M4 | Branch detail VM tests |
| `B4U.Tests/InterchangesPreviewViewModelTests.cs` | M5 | Interchanges preview tests |
| `B4U.Tests/OperationBuilderViewModelTests.cs` | M6 | Operation builder tests |

### Modified Files

| File | Milestone | Change |
|------|-----------|--------|
| `B4U/App.axaml.cs` | M2, M3, M4 | DI registrations for services and VM |
| `B4U/ViewLocator.cs` | M4 | VM→View mapping |
| `B4U/Composition/ToolRegistrations.cs` | M4 | Lazy tool catalog entry |
| `B4U/ViewModels/DockFactory.cs` | M4 | Dock placement |
| `B4U/Services/FileContextMenuService.cs` | M7 | Context menu item |
| `B4U/Services/CommandRelayManager.cs` | M7 | Cross-tool navigation |
| `B4U/Services/Base/IToolNavigationService.cs` | M7 | `OpenMergeCopyAsync` |
| `B4U/Services/Workflows/ToolNavigationService.cs` | M7 | `OpenMergeCopyAsync` impl |
| `docs/src/content/docs/tools/merge-copy.md` | M4 | Updated tool documentation |
| `docs/src/content/docs/tools/branches.md` | M4 | Updated to reference Merge & Copy tool |

---

## Testing Strategy

All milestones follow the project's testing rules (AGENTS.md § 11):

- **Unit tests** (`[Fact]`): Service methods, VM logic, record parsing.
- **Avalonia tests** (`[AvaloniaFact]`): VMs that construct `TreeDataGrid` sources (dispatcher-affine in Avalonia 12+).
- **Functional tests** (`[Trait("Category", "Functional")]`): Tests requiring a live Perforce server for real `p4 branches`, `p4 interchanges`, etc. These require explicit permission to run.
- **Stubs**: `StubBranchService`, `StubMergeOperationService` for VM tests that don't need real P4.

### Test Count Targets

| Milestone | Expected Tests |
|-----------|---------------|
| M1 | 8–12 (record parsing) |
| M2 | 4–6 (service validation) |
| M3 | 6–8 (operation dispatch, result parsing) |
| M4 | 12–16 (tool VM + detail VM) |
| M5 | 6–8 (interchanges preview) |
| M6 | 10–14 (operation builder) |
| M7 | 6–8 (history, navigation) |
| M8 | 6–8 (stream enhancements) |
| **Total** | **~60–80 tests** |

---

## Design Decisions & Rationale

### Why not a separate Branches tool?

The existing `branches.md` planned a standalone Branches tool. We're **merging that into Merge & Copy** because:
1. Branch specs are useless without integration operations. Nobody browses branch specs for fun.
2. Keeping them together creates a natural workflow: find branch → see what's pending → integrate → resolve.
3. One fewer tool in the dock reduces cognitive overhead.

The `branches.md` doc will be updated to redirect here.

### Why mandatory preview before execute?

Accidental large integrations are one of the most common P4 mistakes in large repos. A forced preview step (similar to Git's `--dry-run`) adds 2 seconds to the workflow but prevents hours of cleanup. The preview grid also serves as documentation of what happened.

### Why not a wizard/dialog?

Wizards (multi-step modal dialogs) break flow and hide context. The operation builder is an inline panel in the tool, so the user can still see the branch spec, pending counts, and other context while configuring the operation. No modals except for confirmation of destructive operations (delete branch spec).

### Why lazy-load pending counts?

`p4 interchanges` can be expensive on repos with millions of files and thousands of changelists. Loading counts synchronously for every branch in the list would make the tool unusable. The async-per-row approach:
1. Shows the branch list immediately.
2. Fires off background queries for each visible row.
3. Updates counts as they arrive.
4. Respects cancellation when the user scrolls away or selects a different branch.

### Integration with existing Resolve tool

After an integrate/merge/copy operation, files may need conflict resolution. Instead of building a second resolve surface, the tool routes users to the existing `ResolveToolViewModel` via `CommandRelayManager`. The Resolve tool already handles all resolve actions, interactive sessions, and diff integration. The Merge & Copy tool shows the result summary and a "Open Resolve" button when `FilesNeedingResolve > 0`.

---

## Rough Effort Estimates

| Milestone | Scope | Effort |
|-----------|-------|--------|
| M1: P4 API Layer | Records + extension methods | 1–2 days |
| M2: Branch Service | Service interface + impl | 0.5–1 day |
| M3: Merge Operation Service | Operation models + service | 1 day |
| M4: Tool Shell | VM + View + detail panel + docking | 2–3 days |
| M5: Interchanges Preview | Preview VM + View + tabs | 1–2 days |
| M6: Operation Builder | Builder VM + View + workflow | 2–3 days |
| M7: History & Polish | History tab, context menus, navigation | 1–2 days |
| M8: Stream Enhancements | Stream-aware UI + istat | 1–2 days |
| **Total** | | **~10–16 days** |

---

## Open Questions

1. **Pending count batching strategy** — Should we use a fixed concurrency limit (e.g., 3 concurrent `interchanges` queries) or a single sequential queue? Large repos may have hundreds of branch specs visible.

2. **Branch spec favorites/pinning** — Should users be able to pin frequently-used branch specs to the top of the list? This could live in `UserSettings`.

3. **Integration with Streams tool** — If/when a Streams tool is built, should stream-based merge/copy operations live there instead of here? Current plan: Merge & Copy is the single tool for all integration operations regardless of depot type.

4. **Cherry-pick integration** — `p4 integrate` supports cherry-picking specific changelists (`-c CL`). Should the Operation Builder support selecting specific changelists from the interchanges list to integrate? This is a power-user feature that would be very valuable.

5. **Branch spec templates** — For teams with naming conventions (e.g., `{project}-{source}-to-{target}`), should the "New Branch" flow offer templates or auto-suggestion?
