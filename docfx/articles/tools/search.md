# Search Tool

**ViewModel:** `SearchToolViewModel`
**View:** `SearchToolView.axaml`
**Icon:** `mdi-magnify`
**Singleton:** Yes
**Planning:** [Search Tool - Planning & Implementation](../planning/search-tool.md)

Search for changelists with a planned, cost-classified Perforce query.

---

## Overview

The Search tool is a changelist investigation surface. It normalizes query fields into a structured search plan, classifies the plan as Fast, Bounded, Expensive, or Blocked, shows the planned `p4 changes` command, and runs the cheapest supported command shape.

Results stay in the Search tool by default. Users can explicitly send the current result set to History, open a selected submitted changelist, or copy the selected changelist/planned command.

---

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `QueryText` | `string` | Free-form CL IDs, CL ranges, depot paths, or tokens such as `user:alice` and `desc:crash` |
| `StartCL` | `string` | Optional start of CL range |
| `EndCL` | `string` | Optional end of CL range |
| `FilePathQuery` | `string` | Explicit depot path or path fragment |
| `UserFilter` | `string` | Optional Perforce user filter |
| `ClientFilter` | `string` | Optional Perforce client/workspace filter |
| `DescriptionFilter` | `string` | Client-side description contains filter over a bounded candidate set |
| `MaxResults` | `int` | Required result limit |
| `Scope` | `SearchScope` | Current selection, explicit depot path, or entire depot |
| `Status` | `ChangeSearchStatus` | Submitted, pending, shelved, or any |
| `PlanCost` | `SearchCost` | Fast, Bounded, Expensive, or Blocked |
| `SelectedResult` | `SearchResultRowViewModel?` | Selected search result |

---

## Features

### Query Planning

- Parses exact CL IDs, CL lists, CL ranges, depot paths, `user:`, `client:`, `status:`, and `desc:` tokens.
- Builds a normalized `SearchQueryPlan` before execution.
- Shows the planned Perforce command.
- Blocks unsafe depot-wide description searches without a strong bound.
- Requires explicit override for expensive searches when configured.

### Results

- Displays changelist results in a Search-owned `TreeDataGrid`.
- Preserves result context, plan summary, status, and result totals.
- Supports explicit History handoff through `HistoryToolViewModel.ShowChangelistResultsAsync(...)`.
- Supports opening a selected submitted changelist through `IToolNavigationService`.

---

## Interactions

| Direction | Target | Description |
|-----------|--------|-------------|
| -> | `ISearchQueryParser` | Parses free-form query text |
| -> | `ISearchQueryPlanner` | Classifies query cost and builds planned commands |
| -> | `ISearchService` | Executes approved search plans |
| -> | `PerforceService` | Runs `p4 changes` through search-specific extension methods |
| -> | History | Explicitly supplies current changelist results to the History tool |
| -> | Tool Navigation | Opens selected submitted changelist |

---

## Data Flow

```
User edits query fields
    -> SearchQueryParser.Parse(...)
    -> SearchQueryPlanner.Plan(...)
    -> UI shows cost, reasons, suggestions, and planned command
    -> SearchCommand executed
    -> SearchService.SearchChangesAsync(...)
    -> PerforceService.SearchChangesAsync(...)
    -> Search result grid updates
    -> Optional History handoff or submitted-change navigation
```

---

## Performance Rules

- Exact CL lookups use `p4 changes -m 1 //...@=<change>` and filter the returned record by ID.
- Non-exact searches always include `-m`.
- Search defaults to current selection when available instead of silently using `//...`.
- Description text filtering is treated as expensive because it filters a bounded candidate set client-side.
- Long descriptions are requested only when the query needs them.

---

## Future Enhancements

- Saved searches and recent searches
- Lazy `p4 describe -s` file detail enrichment
- File mode backed by `p4 files`
- Content mode backed by bounded `p4 grep`
- Swarm review-state enrichment
