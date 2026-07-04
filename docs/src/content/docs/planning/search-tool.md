# Search Tool - Planning & Implementation

**Date**: 2026-05-03  
**Status**: Planning  
**Related**: `docs/src/content/docs/tools/search.md`, `docs/src/content/docs/tools/history.md`, `B4U/ViewModels/Tools/SearchToolViewModel.cs`, `B4U.Perforce/Extensions/PerforceServiceExtensions.Changes.cs`

---

## Executive Summary

The current Search tool is a thin form over `p4 changes -l <filespec>@start,@end`. It can find submitted changelists in a range, but it does not help users choose a performant query shape, does not explain search cost, and pushes all results into the History tool without enough search-specific context.

The target Search tool should be a dockable investigation surface for changelists, files, and content. It should be more useful than P4V by making fast Perforce query paths the default, showing why a search is fast or slow before it runs, enriching results only when needed, and routing selected results into History, Diff, Submitted Change, Blame, Sync, Merge & Copy, and Code Review workflows.

The most important design rule: **search must be planned before it is executed**. The ViewModel should not concatenate whatever fields are filled into one broad command. It should normalize the user's intent into a `SearchQuery`, create a `SearchQueryPlan`, show a cost classification, and execute the cheapest valid Perforce command sequence.

---

## Problems With The Current Tool

- It requires both start and end changelist values, even when the user wants "recent changes under this path" or "CL 12345".
- It defaults to `//...` when no path is supplied, which is often the most expensive possible depot scope.
- It uses `-l` for long descriptions for every result, even when the UI only needs short row text.
- It has no server-side user, client, status, date, or max-result controls beyond the hidden behavior of History settings.
- It cannot distinguish a fast exact changelist lookup from a slow global description text scan.
- It does not show the command strategy or warn when a query will force broad client-side filtering.
- It has no native results surface, no saved searches, no query history, and no result grouping.
- It leaks search results into History without preserving the query, cost, elapsed time, scope, or refresh semantics in the Search tool.

---

## P4V Gaps To Beat

P4V exposes many Perforce operations, but it does not make query performance visible. Users can easily create broad searches without knowing whether the server can apply their filters efficiently. B4U should improve on that:

- **Search cost preview**: show Fast, Bounded, Expensive, or Blocked before running.
- **Scoped defaults**: default to current selected path, workspace view, current stream, or recent user activity instead of `//...`.
- **Progressive enrichment**: fetch lightweight rows first, then fetch descriptions, file lists, Swarm review state, or file diffs only for visible or selected results.
- **Cross-tool actions**: results should open directly in History, Submitted Change, Diff, Blame, Code Review, Merge & Copy, and external tools.
- **Explainable commands**: advanced users should be able to inspect the planned P4 commands without reading Command Log.
- **Saved searches with guardrails**: saved searches should preserve scope and limits, not silently become depot-wide scans on another connection.

---

## Goals

1. Provide a useful unified search surface for submitted changelists, pending/shelved changelists, depot files, and optional file-content search.
2. Prefer server-side filters and bounded filespecs over broad result retrieval plus client-side filtering.
3. Make expensive searches explicit and recoverable by suggesting a narrower path, date range, changelist range, user, status, or result limit.
4. Keep the UI responsive through cancellation, incremental result updates, paging, cached lightweight rows, and lazy detail loading.
5. Preserve MVVM boundaries: views bind only to ViewModels; ViewModels orchestrate services; Perforce command construction lives in service/infrastructure code.
6. Support implementation by small incremental milestones with unit tests around query planning and command generation.

## Non-Goals

- Do not build a full text-search index in the first release.
- Do not run unbounded `//...` description or file-content searches by default.
- Do not call `p4 describe` for every result row during initial search.
- Do not make the Search tool own all history behavior. History remains the canonical changelist-history grid, while Search owns query planning, result context, and search-specific filtering.
- Do not introduce reflection or UI code-behind logic.

---

## Performance Model

Classify every search before execution. The classification should be computed from the normalized query, not from raw text-box state.

| Cost | Query shape | Command strategy | UI behavior |
|------|-------------|------------------|-------------|
| Fast | Exact CL IDs, small explicit CL list, current file history, bounded path plus CL/date range and max | `p4 changes -m 1 <path>@=<change>`, `p4 changes -m ... <path>@range`, existing file history APIs | Run immediately |
| Bounded | User/client/status filtered changes with max, bounded depot path, current stream/workspace scope | `p4 changes -u/-c/-s/-m [-t] <path>` | Run immediately, show cost details |
| Expensive | Description contains, file action/type filters, broad path with high max, include integrations, content search | Server-side prefilter first, then client-side filter on bounded result set; lazy `describe` | Require visible warning and suggested narrowing |
| Blocked | Unbounded `//...` plus description/content text with no max/date/range/user/status, or query estimated above hard limit | No command until narrowed or user explicitly overrides | Disable Run and show exact missing bound |

### Fast Search Rules

- Exact changelist IDs should use `p4 changes -m 1 <path>@=<id>` for metadata and then filter the returned record by ID. In the live functional environment, `p4 changes -e <id>` returned changes up to the supplied changelist, not an exact lookup. Use `p4 describe -s <id>` only when file lists are requested.
- Bounded changelist searches should include a filespec whenever possible.
- Result limits are mandatory. Default to a moderate value such as 500 and clamp to configured min/max.
- Use short output for row discovery. Avoid `-l` unless full descriptions are part of the active query or visible result detail.
- Use `-L` for medium description previews if the parser and Perforce output support it reliably.
- Defer Swarm review state, file lists, file diffs, and integration records until the row is selected, expanded, or visible in a detail pane.

### Slow Search Rules

- Description text is not a reliable server-indexed filter for `p4 changes`; treat it as client-side filtering over a bounded candidate set.
- File action/type filters require changelist file details; first find candidate changelists cheaply, then call detail APIs in batches or lazily.
- Content search should be a separate mode backed by a bounded `p4 grep` strategy, not mixed into ordinary changelist search.
- Depot-wide `//...` should require at least one strong bound: exact CL IDs, date range, changelist range, user, client, status, or low max.

---

## User Experience

### Tool Layout

Use a three-part layout:

1. **Query Builder** at the top: compact controls for mode, scope, filters, and run/cancel.
2. **Results Grid** in the center: virtualized TreeDataGrid with sortable columns and grouping.
3. **Details Panel** on the right or bottom: selected changelist summary, files, actions, related review, command plan, and cross-tool actions.

Do not make a landing page. The first visible surface should be the usable search tool.

### Search Modes

| Mode | Purpose | Default scope | Primary commands |
|------|---------|---------------|------------------|
| Changes | Find submitted, pending, or shelved changelists | Current selected depot directory, then workspace view, then explicit user scope | `p4 changes` |
| Files | Find depot files by path/name/type/head action | Current selected depot directory | `p4 files`, `p4 fstat` only when needed |
| Content | Find text inside depot files | Explicit bounded path only | `p4 grep` |
| People Activity | Find recent user/client activity | Current user and current workspace | `p4 changes -u`, `p4 changes -c` |

Initial implementation can ship only **Changes** mode, but the query model should not prevent later modes.

### Query Builder Controls

Use explicit controls instead of one large advanced form:

| Control | Behavior |
|---------|----------|
| Mode segmented control | Changes, Files, Content |
| Scope picker | Current selection, Current directory, Current stream, Workspace view, Explicit depot path, Entire depot |
| Query box | Accepts CL IDs, text, or path fragments; parser turns this into structured tokens |
| Status chips | Submitted, Pending, Shelved, Any |
| User picker | Defaults to current user when using People Activity; supports user suggestions from History |
| Client picker | Defaults to current client when relevant |
| Range picker | CL range or date range; mutually clear when switching range type |
| Max results stepper | Required; default from Search settings |
| Include details toggles | Full descriptions, File list, Integrations, Swarm review status |
| Cost indicator | Fast, Bounded, Expensive, Blocked with reason text and suggested fix |
| Run / Cancel buttons | Run uses current plan; Cancel cancels the active operation |

### Query Box Parsing

The query box should be helpful but not magical. It should parse common user input into structured filters:

| Input | Parsed intent |
|-------|---------------|
| `12345` | Exact changelist lookup |
| `12345,12350,12399` | Explicit CL list |
| `12345-12400` | CL range |
| `//depot/game/...` | Explicit depot path |
| `foo.cpp` | Path/name fragment under selected scope |
| `user:alice` | User filter |
| `client:build_ws` | Client filter |
| `status:pending` | Status filter |
| `desc:crash fix` | Description contains filter; expensive unless bounded |

The parser should return warnings for ambiguous input rather than guessing destructively. For example, `123-abc` should remain text, not a malformed CL range.

### Results Grid

For changelist results, columns should include:

- Change
- Status
- Date
- User
- Client
- Description
- Matching reason
- Files count, loaded lazily
- Review, loaded lazily when Swarm is configured
- Scope/path match

Rows should expose actions:

- Open in Submitted Change
- Show in History
- Open files in Diff
- Copy CL number
- Copy P4 command
- Open related Swarm review
- Start Merge/Copy from selected result when integration data is loaded

### Details Panel

The details panel should load progressively:

1. Show fields already present in `ChangeRecord`.
2. Load `p4 describe -s` only when the Files tab is selected or file-count/file-action filters require it.
3. Load Swarm review state only after changelist metadata is visible and the Swarm service is configured.
4. Load integration records only when the Integrations tab is selected.

This keeps the initial search fast while still making each result useful.

---

## Search Query Model

Add domain models under a focused namespace such as `B4U.Core.Models.Search` or `B4U/Models/Search` depending on existing project conventions.

```csharp
public enum SearchMode
{
    Changes,
    Files,
    Content
}

public enum SearchCost
{
    Fast,
    Bounded,
    Expensive,
    Blocked
}

public enum SearchDescriptionMode
{
    Short,
    Preview,
    Full
}

public sealed record SearchQuery
{
    public SearchMode Mode { get; init; }
    public SearchScope Scope { get; init; } = SearchScope.CurrentSelection;
    public string? ExplicitPath { get; init; }
    public IReadOnlyList<string> ChangeIds { get; init; } = [];
    public string? StartChange { get; init; }
    public string? EndChange { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string? User { get; init; }
    public string? Client { get; init; }
    public ChangeSearchStatus Status { get; init; } = ChangeSearchStatus.Submitted;
    public string? DescriptionContains { get; init; }
    public string? PathFragment { get; init; }
    public bool IncludeIntegratedChanges { get; init; }
    public bool IncludeFileDetails { get; init; }
    public bool IncludeReviewState { get; init; }
    public SearchDescriptionMode DescriptionMode { get; init; }
    public int MaxResults { get; init; }
}
```

`SearchQuery` should be immutable after planning. ViewModels can hold editable fields, but services should receive normalized immutable values.

### SearchQueryPlan

```csharp
public sealed record SearchQueryPlan
{
    public SearchQuery Query { get; init; } = new();
    public SearchCost Cost { get; init; }
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<string> Reasons { get; init; } = [];
    public IReadOnlyList<string> Suggestions { get; init; } = [];
    public IReadOnlyList<PlannedPerforceCommand> Commands { get; init; } = [];
    public bool RequiresUserConfirmation => Cost is SearchCost.Expensive or SearchCost.Blocked;
}
```

`PlannedPerforceCommand` should store the command verb and argument array, not a shell string. Display text can be created from it for the UI and Command Log.

---

## Service Architecture

### New Services

| Interface | Implementation | Responsibility |
|-----------|----------------|----------------|
| `ISearchQueryParser` | `SearchQueryParser` | Convert query text and UI fields into structured `SearchQuery` drafts |
| `ISearchQueryPlanner` | `SearchQueryPlanner` | Normalize scope, classify cost, choose command strategy |
| `ISearchService` | `SearchService` | Execute plans, stream or return results, coordinate lazy enrichment |
| `ISearchResultCache` | `SearchResultCache` | Cache lightweight results by connection and normalized query |
| `ISearchSettingsService` | Existing `UserSettings` integration or new wrapper | Persist defaults, saved searches, and guardrail thresholds |

Keep Perforce-specific command generation in `SearchService` or a lower-level command builder. The ViewModel should only ask for plans and execute approved plans.

### ViewModels

| ViewModel | Responsibility |
|-----------|----------------|
| `SearchToolViewModel` | Tool shell, editable query state, active plan, execution state, selected result |
| `SearchQueryBuilderViewModel` | Mode/scope/filter controls, parsed token feedback |
| `SearchResultsViewModel` | Result collection, sorting, grouping, selection |
| `SearchResultDetailsViewModel` | Lazy detail loading and cross-tool actions |
| `SavedSearchesViewModel` | Saved search CRUD and recent query history |

If the first milestone stays smaller, these can begin as private helper classes behind `SearchToolViewModel`, but the boundaries should be preserved.

### Perforce Extension Methods

Add a new file such as `B4U.Perforce/Extensions/PerforceServiceExtensions.Search.cs`. Keep existing `Changes.cs` methods stable and add richer search-specific methods next to them.

| Method | Command | Notes |
|--------|---------|-------|
| `SearchChangesAsync(ChangeSearchRequest request, CancellationToken ct)` | `p4 changes` | Central method for status/user/client/range/path/max/description mode |
| `SearchExactChangesAsync(IReadOnlyList<string> ids, string? file, CancellationToken ct)` | `p4 changes -m 1 <path>@=<id>` | Exact CL metadata; run per ID or chunk only when a proven exact multi-ID strategy exists |
| `DescribeChangesAsync(IReadOnlyList<string> ids, DescribeDetailLevel level, CancellationToken ct)` | `p4 describe -s` | Lazy file detail enrichment |
| `SearchDepotFilesAsync(FileSearchRequest request, CancellationToken ct)` | `p4 files` | Later milestone |
| `SearchFileContentAsync(ContentSearchRequest request, CancellationToken ct)` | `p4 grep` | Later milestone; path bound required |

`ChangeSearchRequest` should be a low-level Perforce request, not the same as UI-level `SearchQuery`.

### Command Generation Rules

For `p4 changes`:

- Add `-m <limit>` for every non-exact search.
- Add `-s <status>` when status is not Any.
- Add `-u <user>` when set.
- Add `-c <client>` when set.
- Add `-i` only when integrated changes are explicitly requested.
- Add `-t` when the UI needs full timestamp display consistent with History behavior.
- Add `-L` or `-l` only when the selected description mode needs it.
- Add exactly one normalized filespec when path or scope is available.
- Encode CL/date ranges in the filespec revision range, not as ad hoc string filters.
- Prefer exact `@=<id>` filespec lookups for explicit IDs.

Never build a command by concatenating raw user input into a shell string. Use the existing `RunAsync(command, string[] args)` pattern.

---

## Query Strategies

### Strategy A: Exact Changelist Lookup

Use when `ChangeIds.Count > 0` and no other broad filters are needed.

1. Normalize, de-duplicate, and validate CL IDs.
2. Chunk IDs if the list is large.
3. Run `p4 changes -m 1 <path>@=<id>` for metadata.
4. Preserve requested order in the UI if the user supplied an explicit list.
5. Load `describe -s` lazily for selected rows.

Cost: Fast.

### Strategy B: Bounded Path History

Use when the query has a depot path/current selection/current stream scope and optional CL/date range.

1. Normalize scope to a depot filespec.
2. Append changelist or date revision range.
3. Run `p4 changes -m <limit> -s <status> [-u user] [-c client] [-t] <filespec>`.
4. Apply description text only if the candidate set is bounded.
5. Send rows to Search results and optionally to History through an explicit action.

Cost: Fast or Bounded depending on scope and filters.

### Strategy C: User/Client Activity

Use when user or client is the strongest bound.

1. Require `-m`.
2. Prefer current user/client defaults.
3. Add status when selected.
4. Add path only when selected scope is not Entire depot.
5. Treat description contains as a second-stage client filter.

Cost: Bounded when max is moderate; Expensive when max is high and scope is broad.

### Strategy D: Description Search

Use when `DescriptionContains` is set.

1. Require at least one strong bound: path, CL range, date range, user, client, status, or low max.
2. Fetch description preview/full text only for the bounded candidate set.
3. Filter descriptions client-side using ordinal-ignore-case contains by default.
4. Highlight matching terms in result rows.
5. If the candidate set hits the max exactly, show "results may be incomplete" and suggest narrowing.

Cost: Expensive unless the candidate set is exact or very small.

### Strategy E: File Detail Search

Use for filters like action, file extension, file count, depot path within changelist files, or "contains this file".

1. Run a cheap candidate changelist search first.
2. Load `describe -s` for candidate rows in small batches.
3. Stop when enough matching rows are found or the plan's work budget is reached.
4. Surface progress as "Scanning files for 23 / 500 candidate changes".
5. Cache described file summaries by changelist ID and connection.

Cost: Expensive.

### Strategy F: Content Search

Use only in Content mode.

1. Require explicit path scope that is narrower than Entire depot.
2. Require a non-empty literal or regex pattern.
3. Require max result/file limits.
4. Run `p4 grep` through a dedicated Perforce extension.
5. Return file/line matches, not changelist rows.
6. Offer actions to open file, show file history, blame, or diff against head.

Cost: Expensive or Blocked depending on scope.

---

## Result Types

Use a common base interface for Search results, with mode-specific records.

```csharp
public interface ISearchResult
{
    string StableKey { get; }
    SearchMode Mode { get; }
    string DisplayTitle { get; }
    string MatchSummary { get; }
}
```

Suggested records:

- `ChangeSearchResult`
- `FileSearchResult`
- `ContentSearchResult`

`ChangeSearchResult` should wrap the existing `ChangeRecord` rather than duplicating every field. Enrichment data can be optional:

- `DescribeRecord? Describe`
- `IReadOnlyList<ChangeFileRecord>? Files`
- `SwarmReviewSummary? Review`
- `IReadOnlyList<IntegratedRecord>? Integrations`

---

## Cross-Tool Integration

| Target | Behavior |
|--------|----------|
| History | "Show in History" pushes the current result set to `HistoryToolViewModel.ShowChangelistResultsAsync(...)` with the plan's refresh loader |
| Submitted Change | Double-click or Enter opens selected submitted CL through `IToolNavigationService` |
| Diff | File rows in details can open selected file diffs |
| Blame | File rows can open blame for head or selected revision |
| Code Review | If Swarm review state is loaded, open the review tool/details |
| Command Log | Every executed Perforce command appears as usual; Search also shows planned commands before execution |
| Nav | Scope picker can initialize from current Nav selection and can navigate to result file paths |
| Merge & Copy | Integration-related results can seed merge/copy investigation in a later milestone |

Search should not automatically steal focus to History after every run. Instead, keep Search active and provide explicit "Show in History" or split results into History when the user chooses that workflow.

---

## Settings

Add `SearchToolSettings` under `B4U/Configuration`.

| Setting | Default | Purpose |
|---------|---------|---------|
| `DefaultMaxResults` | 500 | Standard non-exact query limit |
| `HardMaxResults` | 5000 | Maximum allowed from UI |
| `DefaultScope` | CurrentSelection | Avoid accidental depot-wide searches |
| `DefaultStatus` | Submitted | Match common history use |
| `AllowDepotWideSearch` | false | Require explicit opt-in for `//...` |
| `RequireConfirmationForExpensiveSearch` | true | Prevent accidental broad scans |
| `SavedSearches` | empty | User-named query presets |
| `RecentSearches` | empty | Recent normalized queries |
| `DescriptionMode` | Preview | Avoid `-l` unless needed |

Persist connection-sensitive saved searches with enough metadata to detect invalid scope on another server/client.

---

## Caching And Cancellation

- Cache lightweight changelist search results by `(server, user, client, normalized query, max, description mode)`.
- Cache described changelist file summaries by `(server, changeId)`.
- Clear or segment caches on connection change.
- Use cancellation tokens for every plan execution and lazy enrichment request.
- Use a monotonically increasing search version in `SearchToolViewModel` so stale results cannot overwrite newer searches.
- Debounce plan preview updates, but execute only on explicit Run.
- Do not run multiple broad enrichment batches concurrently by default. Use a small concurrency limit such as 2.

---

## Error Handling

- Empty required fields should create validation messages, not exceptions.
- Perforce warnings should be displayed as structured warnings when available.
- A canceled search should leave existing results visible and show canceled state in the status line.
- If description or file-detail enrichment fails for one row, keep the row and mark enrichment as failed.
- If a query hits the max result limit, show a clear "limited to N" state and suggest narrowing.
- If scope cannot be resolved from current selection, fall back to explicit path entry rather than `//...`.

---

## Implementation Milestones

### Milestone 0: Baseline And Documentation

**Goal**: Preserve current behavior while preparing for the redesign.

Tasks:

- Add this planning document to the Astro navigation.
- Link the existing Search tool doc to this plan.
- Add characterization tests for `BuildSearchFileSpec` behavior or move path normalization into a testable helper first.
- Record current command shape in tests: CL range plus optional path returns a `p4 changes` filespec.

Acceptance:

- Existing Search behavior still works.
- Documentation names the planned architecture and performance rules.

### Milestone 1: Query Models, Parser, And Planner

**Goal**: Introduce structured search without changing the UI yet.

Tasks:

- Add `SearchQuery`, `SearchQueryPlan`, cost enums, scope enums, and status enums.
- Implement `SearchQueryParser` for CL IDs, CL ranges, depot paths, and field tokens.
- Implement `SearchQueryPlanner` with cost classification and suggestions.
- Unit test fast, bounded, expensive, and blocked classifications.
- Unit test ambiguous query input.

Acceptance:

- Exact CL IDs are classified Fast.
- Current path plus range/max is Fast or Bounded.
- Description contains plus `//...` and no strong bound is Blocked.
- Planner returns command summaries without executing P4.

### Milestone 2: Perforce Search API

**Goal**: Centralize command generation and support cheaper command shapes.

Tasks:

- Add `ChangeSearchRequest`.
- Add `PerforceServiceExtensions.Search.cs`.
- Implement `SearchChangesAsync`.
- Implement `SearchExactChangesAsync`.
- Add parser tests for `ChangeRecord` outputs used by the new methods.
- Add command-builder tests that verify args arrays, especially `-m`, `-s`, `-u`, `-c`, `@=<id>`, `-L`, `-l`, and final filespec placement.

Acceptance:

- Non-exact searches always include `-m`.
- Exact searches use `@=<id>` with `-m 1`.
- Long descriptions are not requested unless configured by the request.
- Commands are built as argument arrays.

### Milestone 3: Search Service And Result Cache

**Goal**: Execute plans and return search results independent of the UI.

Tasks:

- Add `ISearchService` and `SearchService`.
- Execute Strategy A, B, C, and D for Changes mode.
- Add lightweight result caching.
- Add cancellation and stale-result protection hooks.
- Add lazy `describe -s` enrichment for selected changelists.
- Add unit tests with fake Perforce/search executor.

Acceptance:

- Search service can execute exact CL lookup, bounded path history, user/client activity, and bounded description search.
- Description search refuses blocked plans unless explicitly approved by service API.
- Lazy enrichment does not run during lightweight result search.

### Milestone 4: Search Tool UI

**Goal**: Replace the placeholder toolbar with a useful search surface.

Tasks:

- Rebuild `SearchToolView.axaml` with query builder, results grid, and details panel.
- Keep views passive; route all behavior through bindings and commands.
- Add `SearchResultsViewModel` and details ViewModel as needed.
- Show cost indicator and planner suggestions.
- Add Run and Cancel commands.
- Keep History handoff as an explicit action.

Acceptance:

- A user can run exact CL, bounded path/range, user, client, and bounded description searches from the UI.
- Expensive searches show an inline warning before running.
- Blocked searches cannot run until narrowed or explicitly overridden.
- Results remain in Search after execution.

### Milestone 5: Cross-Tool Actions

**Goal**: Make search results operational.

Tasks:

- Add "Show in History" action with refresh loader.
- Add "Open Submitted Change" action through existing navigation service.
- Add file detail actions after lazy describe load.
- Add copy CL and copy planned command actions.
- Optionally load Swarm review state for selected rows.

Acceptance:

- Existing History workflow is preserved but no longer automatic.
- Double-click/Enter on a submitted changelist opens the submitted-change workflow.
- Detail actions do not trigger broad enrichment for every result.

### Milestone 6: Saved Searches And Settings

**Goal**: Make repeated investigation workflows fast to reuse.

Tasks:

- Add `SearchToolSettings`.
- Add Search settings UI if needed.
- Add saved search CRUD in the tool.
- Add recent searches.
- Add guardrails for saved searches whose scope is invalid on the active connection.

Acceptance:

- Saved searches restore structured query state.
- Depot-wide saved searches remain explicit and guarded.
- Settings persist across sessions through existing user settings patterns.

### Milestone 7: Files And Content Modes

**Goal**: Expand Search beyond changelists after the Changes mode is stable.

Tasks:

- Add Files mode using bounded `p4 files` and optional `fstat` enrichment.
- Add Content mode using bounded `p4 grep`.
- Add result types and details for file/content rows.
- Add actions to open History, Blame, Diff, and Nav for file/content results.

Acceptance:

- Content mode requires explicit bounded scope.
- File/content results do not share changelist-only columns.
- Performance classification still applies.

---

## Test Plan

### Unit Tests

- Query parser tokenizes CL IDs, CL ranges, depot paths, field tokens, and ambiguous text.
- Scope resolver chooses current selection before workspace/current stream defaults.
- Planner classifies representative Fast, Bounded, Expensive, and Blocked plans.
- Planner suggestions name the missing bound, such as "Add a path or date range".
- Command builder emits correct args arrays and always includes `-m` for non-exact changes.
- Description search requires a bounded candidate set.
- Lazy enrichment is not called during initial lightweight search.
- Search cache keys include connection identity and normalized query.

### ViewModel Tests

- Editing query fields updates plan preview after debounce.
- Run is disabled for blocked plans.
- Cancel prevents stale results from replacing current results.
- Search completion updates status, elapsed time, and result totals.
- "Show in History" calls `ShowChangelistResultsAsync` with current results and refresh loader.
- Connection reset clears selected row and connection-scoped caches.

### Integration/Characterization Tests

- Existing CL range search still produces equivalent History results.
- Exact CL lookup handles missing or inaccessible CLs gracefully.
- Bounded description search reports incomplete results when max is reached.
- Lazy details load only for selected/expanded rows.

### Manual Performance Checks

Run these against a real depot and record elapsed time in the PR or implementation notes:

- Exact single CL.
- Ten explicit CL IDs.
- Current directory, last 500 submitted changes.
- Current directory, date range, description contains.
- Current user, last 500 submitted changes.
- Explicit depot-wide search with user and date bound.
- Blocked depot-wide description search with no bound.

---

## Developer Checklist

- Keep the first implementation focused on Changes mode.
- Build immutable query models before changing the UI.
- Keep command generation testable and isolated from ViewModels.
- Always classify cost before execution.
- Always include result limits unless doing exact CL lookup.
- Do not use `//...` as an invisible default.
- Do not call `describe` for every row unless the user requested file-detail filtering and accepted the expensive plan.
- Preserve the existing History handoff, but make it an explicit action.
- Update `docs/src/content/docs/tools/search.md` when each milestone ships.
