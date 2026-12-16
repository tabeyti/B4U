# Selected-Line Revert Safety

## Decision

Selected-line revert is available only for live text diffs backed by an opened workspace file. It maps selected unified-diff rows to old and current file lines, plans independent edits, and applies edits from bottom to top so earlier indices remain stable.

The operation preserves the file's detected BOM-based encoding and existing line-ending style. `diff2` snapshots and binary content remain read-only.

## Safety Rules

- Planning uses the exact header-stripped diff text shown in the editor.
- A fresh `p4 diff` must match the displayed planning diff before the file is written; stale diffs are rejected.
- Base content is fetched with quiet `p4 print` only when selected removed lines require it.
- Removed lines are restored by mapped old-line number, never by text matching.
- Context rows split independent changed runs and are not themselves edited.
- Empty selections target the caret line; explicit selections target only their document-line range.

## Why

Partial-hunk editing is vulnerable to off-by-one errors, duplicate-line ambiguity, stale UI state, and accidental changes to unrelated work. These constraints make the operation deterministic and fail closed when the displayed diff no longer represents the workspace file.

## Primary Code and Tests

- `src/B4U/Common/Diff/DiffSelectionReverter.cs`
- `src/B4U/ViewModels/Tools/DiffDocumentViewModel.cs`
- `src/B4U.Tests/DiffSelectionReverterTests.cs`
