# Merge & Copy Tool

**ViewModel:** `MergeCopyToolViewModel`  
**View:** `MergeCopyToolView.axaml`  
**Icon:** `mdi-source-merge`  
**Singleton:** Yes

Unified tool for branch specification management and integration operations (merge, copy, integrate).

---

## Overview

The Merge & Copy tool replaces P4V's disconnected branch-mapping tab, integrate menu items, and modal dialogs with a single cohesive workflow surface. It supports both classic depot (branch-spec-based `p4 integrate`) and stream depot (`p4 merge`/`p4 copy`) workflows.

---

## Status

**Milestones 1–4 implemented.** P4 API layer, service layer, models, ViewModels, Views, docking registration, and 33 passing tests. Full planning document at [Merge & Copy Tool — Planning & Implementation](../planning/merge-copy-tool.md).

### Implemented Files

| Layer | Files |
|-------|-------|
| **P4 Records** | `BranchRecord`, `BranchSpecRecord`, `BranchViewMapping`, `InterchangeRecord`, `IntegratedRecord`, `IntegratePreviewRecord`, `IstatRecord` |
| **P4 API** | `PerforceServiceExtensions.Branch.cs` — 11 extension methods |
| **Services** | `IBranchService` / `BranchService`, `IMergeOperationService` / `MergeOperationService` |
| **Models** | `MergeOperationType`, `MergeOperationRequest`, `MergeOperationResult` |
| **ViewModels** | `MergeCopyToolViewModel`, `BranchListItemViewModel`, `BranchSpecDetailViewModel`, `BranchViewMappingViewModel` |
| **Views** | `MergeCopyToolView.axaml`, `BranchSpecDetailView.axaml` |
| **Tests** | `BranchApiTests` (16), `MergeCopyToolTests` (15), `ToolCatalogServiceTests` (2) |

---

## Key Concepts

### Branch Spec Management
- Browse, search, create, edit, and delete branch mapping specifications
- Live integration state: pending changelist counts per direction on every branch spec
- Inline editing with depot path autocomplete and mapping validation

### Integration Operations
- Guided operation builder: preview → configure → execute
- Mandatory `p4 interchanges` preview before execution
- Supports Integrate (classic), Merge (stream), and Copy operations
- Routes results to the existing Resolve tool for conflict resolution

### Stream Integration
- Adapts UI for stream depots: "Merge Down" / "Copy Up" quick actions
- Stream integration status from `p4 istat`
- Branch specs still accessible for cross-stream integrations

---

## Planned Features

### Display
- Left panel: TreeDataGrid of branch specs with live pending-changelist counts
- Right panel: Tabbed detail (Spec Details, Pending →, ← Pending, History)
- Operation Builder: inline panel for configuring and executing integrations

### Actions
- Create / Edit / Delete branch specs
- Preview pending integrations (interchanges)
- Execute merge / copy / integrate operations
- View integration history per branch spec

### Integration with Other Tools
- Context menu entries in file browser and Pending tool
- Cross-tool navigation via `IToolNavigationService`
- Results route to Resolve tool when conflicts exist
- Operations logged to Command Log

---

## Architecture

| Layer | Components |
|-------|-----------|
| **Services** | `IBranchService`, `IMergeOperationService` |
| **ViewModels** | `MergeCopyToolViewModel`, `BranchListItemViewModel`, `BranchSpecDetailViewModel`, `BranchViewMappingViewModel` (implemented); `OperationBuilderViewModel`, `InterchangesPreviewViewModel`, `IntegrationHistoryViewModel` (planned) |
| **Views** | `MergeCopyToolView`, `BranchSpecDetailView` (implemented); `OperationBuilderView`, `InterchangesPreviewView`, `IntegrationHistoryView` (planned) |
| **P4 API** | `PerforceServiceExtensions.Branch.cs` — `p4 branches`, `p4 branch`, `p4 interchanges`, `p4 integrate`, `p4 copy`, `p4 istat` |

---

## Planning & Implementation

See [Merge & Copy Tool — Planning & Implementation](../planning/merge-copy-tool.md) for the full milestone-by-milestone implementation plan, P4 API surface, record definitions, test strategy, and design rationale.