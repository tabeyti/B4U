# Swarm Integration Feature

**Status**: Implemented

## Overview

B4Uintegrates with Helix Swarm for code review functionality. Users can view review status, open reviews in browser, and create new reviews from pending changelists.

---

## Features

### Review Status Display

Pending changelists show Swarm review status:
- Review ID badge
- Status icon (pending, approved, rejected, etc.)
- Quick access to open review in browser

### Show Code Review

Opens the associated Swarm review in the default browser.

### Create Review

Two-step wizard for creating new Swarm reviews:

**Step 1: Review Contents**
- Changelist/source information
- Files included
- Conflicts or existing shelf replacements
- Shelf visibility summary
- Uses the shared flat file-grid shell (`FlatFileGridControl`) with `TreeDataGrid`, filtering, action/type filters, and pagination

**Step 2: Review Metadata**
- Title
- Description
- Reviewers (autocomplete from users)
- Optional advanced settings

---

## Architecture

### Components

| Component | Purpose |
|-----------|---------|
| `ISwarmService` | Service interface |
| `SwarmService` | Facade that keeps callers on one stable Swarm boundary |
| `SwarmReviewQueryService` | Review list, detail, status, activity, and transition queries |
| `SwarmReviewMutationService` | Review creation, state, vote, participant, and changelist mutations |
| `SwarmReviewCommentService` | Comment, reply, edit, delete, and reaction operations |
| `SwarmReviewFileService` | Review files and per-file read state |
| `SwarmUserDirectoryService` | Projects, groups, and user profile lookups |
| `CreateReviewDialogViewModel` | Review creation dialog |
| `SwarmReviewStatus` | Review status model |

The review-contents file list is implemented with:
- `B4U/Controls/FlatFileGridControl.axaml`
- `B4U/ViewModels/IFlatFileGridViewModel.cs`

Unlike the pending/change-details tool grids, the review dialog implements the shared grid contract directly in `CreateReviewDialogViewModel` so it can keep dialog-specific bulk-selection behavior without inheriting tool view-model infrastructure.

### Configuration

Swarm URL discovery:
1. Perforce properties: `P4.Swarm.URL.<serverId>` or `P4.Swarm.URL`
2. Fallback to `appsettings.json`

When discovery returns `http://localhost`, the Swarm request context keeps that value for UI/browser
links but sends API requests to `http://127.0.0.1` to avoid loopback resolution delays.
Swarm JSON DTOs tolerate server-version differences for review projects and avatar payloads.

---

## SwarmService API

```csharp
public interface ISwarmService
{
    bool IsConfigured { get; }
    
    Task RefreshConfigurationAsync();
    Task<Dictionary<string, SwarmReviewStatus>> GetReviewStatusesAsync(IReadOnlyList<string> changeIds);
    Task<Dictionary<string, SwarmReviewStatus>> GetReviewStatusesForAuthorAsync(IReadOnlyList<string> changeIds, string author);
    Task<SwarmReviewResult> CreateReviewAsync(CreateReviewRequest request);
    void OpenReviewInBrowser(int reviewId);
}
```

---

## Context Menu Integration

### Pending Changelist

| Action | Condition | Description |
|--------|-----------|-------------|
| Create Review | No existing review | Opens create review wizard |
| Show Code Review | Has review | Opens review in browser |

---

## TODO / Planning

### Incomplete Features
1. **Create Review icon**: Use different icon for files with shelved versions that will be replaced (currently uses out-of-date icon which is confusing). Use `mdi-exclamation` instead.

### Future Enhancements
- Review update/edit support
- Review comments display
- Inline review status in diff view
- Review approval workflow
