# CodeReviewTool Plan

## Purpose

This plan is for building a new native `CodeReviewTool` in B4U that feels closer to GitHub pull request review than Swarm's web UI, while still respecting what the Swarm v11 API actually exposes.

This is intentionally a milestone plan that another model/session can execute without inventing architecture in the middle of the rollout.

This document itself should be updated with the actual design as development continues or at the finalization stage.

## Design Goals

- use familiar GitHub-style review information hierarchy
- keep the most important review data visible without turning the tool into a wall of chrome
- make reviewing code faster than bouncing to the browser
- reuse existing B4U strengths:
  - dockable singleton tools
  - nested document dock pattern
  - Diff/Blame editor work
  - Swarm integration
  - avatar service
- validate against a real Swarm server early and often

## Non-Goals For Phase 1

- replacing every Swarm browser feature on day one
- building a generic GitHub/GitLab/Swarm abstraction layer before one backend is proven
- supporting offline review drafts before basic live commenting works
- perfect parity with GitHub's exact web layout

## What Already Exists In B4U

Relevant existing code:

- `B4U/Services/Base/ISwarmService.cs`
- `B4U/Services/Base/ISwarmConnectionState.cs`
- `B4U/Services/Base/ISwarmReviewQueryService.cs`
- `B4U/Services/Base/ISwarmReviewMutationService.cs`
- `B4U/Services/Base/ISwarmReviewCommentService.cs`
- `B4U/Services/Base/ISwarmReviewFileService.cs`
- `B4U/Services/Base/ISwarmDirectoryService.cs`
- `B4U/Services/Tools/SwarmService.cs`
- `B4U/Services/Tools/SwarmReviewQueryService.cs`
- `B4U/Services/Tools/SwarmReviewMutationService.cs`
- `B4U/Services/Tools/SwarmReviewCommentService.cs`
- `B4U/Services/Tools/SwarmReviewFileService.cs`
- `B4U/Services/Tools/SwarmUserDirectoryService.cs`
- `B4U/ViewModels/Dialogs/CreateReviewDialogViewModel.cs`
- `B4U/Services/Base/IUserAvatarService.cs`
- `B4U/Services/UserAvatarService.cs`
- `B4U/ViewModels/Tools/DiffToolViewModel.cs`
- `B4U/ViewModels/Tools/BlameToolViewModel.cs`
- `B4U/ViewModels/Tools/ChangeDetailsToolViewModel.cs`
- `B4U/Controls/FlatFileGridControl.axaml(.cs)`

That matters because the first version of `CodeReviewTool` should extend existing Swarm infrastructure, not fork it.

## Recommended Placement

### Tool files

- `B4U/ViewModels/Tools/CodeReview/CodeReviewToolViewModel.cs`
- `B4U/ViewModels/Tools/CodeReview/CodeReviewDocumentViewModel.cs`
- `B4U/ViewModels/Tools/CodeReview/CodeReviewHeaderViewModel.cs`
- `B4U/ViewModels/Tools/CodeReview/CodeReviewFilesViewModel.cs`
- `B4U/ViewModels/Tools/CodeReview/CodeReviewThreadsViewModel.cs`
- `B4U/ViewModels/Tools/CodeReview/CodeReviewSidebarViewModel.cs`
- `B4U/ViewModels/Tools/CodeReview/CodeReviewActivityViewModel.cs`
- `B4U/ViewModels/Tools/CodeReview/CodeReviewListingViewModel.cs` (discovery view)
- `B4U/Views/Tools/CodeReview/CodeReviewToolView.axaml`
- `B4U/Views/Tools/CodeReview/CodeReviewDocumentView.axaml`
- `B4U/Views/Tools/CodeReview/CodeReviewListingView.axaml`

### Service files

- `B4U/Services/Base/ICodeReviewService.cs`
- `B4U/Services/CodeReviewService.cs`

### Models

- `B4U/Models/CodeReview/`

Suggested model types:

- `CodeReviewSummary` — lightweight row data for listing views
- `CodeReviewDetail` — full review payload for a loaded document
- `CodeReviewVersion` — a single version entry (version number, changelist, pending flag)
- `CodeReviewFileChange` — a file in the review (depot path, action, type, revision, comment count)
- `CodeReviewThread` — a comment thread with parent + replies, anchored to file/line or review-level
- `CodeReviewComment` — a single comment (body, author, timestamp, taskState, edited flag)
- `CodeReviewParticipant` — user with role, vote state, required flag
- `CodeReviewTransitions` — allowed state transitions for the current user
- `CodeReviewBlockedItem` — why approval is blocked (type + description)
- `CodeReviewActivity` — a single activity feed entry (type, user, timestamp, description)
- `CodeReviewVersionPair` — selected from/to version for diff rendering

Swarm API DTOs (raw deserialization targets, separate from domain models):

- keep shared code-review DTOs under `B4U/Models/Swarm/`; keep service-private envelopes and legacy review-list DTOs in `B4U/Services/Tools/SwarmDtos.cs`
- add `SwarmApiComment`, `SwarmApiActivity`, `SwarmApiVersion`, `SwarmApiFileEntry`, `SwarmApiTransition`
- map from DTOs to domain models in `CodeReviewService`, not in VMs

### Swarm expansion

Use focused Swarm service contracts as the Swarm-specific API boundary. `ISwarmService` remains only as a compatibility facade for older call sites. New code should depend on the smallest useful interface: connection state, browser navigation, review status, review query, review mutation, review comments, review files, or directory lookup. The concrete behavior lives in focused collaborators under `B4U/Services/Tools/`, sharing one `SwarmRequestContext` for auth, configuration, request logging, and status cache state.

Use `ICodeReviewService` for:

- caching
- view-friendly aggregation
- mapping Swarm responses into desktop-friendly models
- combining Swarm review metadata with Perforce diff content and avatar lookups
- Swarm version → Perforce changelist → `DiffRequest` translation

That separation keeps the tool VM thinner and makes test fixtures easier.

### Wiring checklist

Every new tool in B4U requires touching these files. List them here so the mini does not forget one.

1. **DI registration** in `App.axaml.cs` — register `CodeReviewToolViewModel` as lazy singleton, register `ICodeReviewService` / `CodeReviewService` as lazy singleton
2. **ViewLocator.cs** — add `CodeReviewToolViewModel → CodeReviewToolView`, `CodeReviewDocumentViewModel → CodeReviewDocumentView`, `CodeReviewListingViewModel → CodeReviewListingView`
3. **ToolRegistrations.cs** — register `CodeReviewToolViewModel` as a lazy singleton and add a lazy `DockableToolDefinition` entry (sidebar: true, default layout: `SecondaryToolDockId` alongside Diff/Blame/ChangeDetails)
4. **DockFactory.cs** — ensure document-tool shell restoration knows how to replace deserialized Code Review shells with the DI-created instance when needed
5. **docs/src/content/docs/tools/** — create `code-review.md` tool documentation page

## Entry Points Into The Tool

A review tool nobody can find is a review tool nobody uses. These entry points must exist before the tool is useful.

### From ChangeDetails

`ChangeDetailsViewModel` already shows `SwarmReviewStatus`. When a review exists for a changelist, add a clickable review-id link or button that opens the review in the `CodeReviewTool` instead of the browser. This is the single highest-value entry point because users already look at change details.

### From the Pending tool

`CreateReviewDialogViewModel` currently calls `_swarmService.OpenReviewInBrowser(review.Id)` after creation. After the CodeReview tool exists, offer opening the newly created review in the tool as the default action instead of the browser.

### From the History tool

If a changelist row has an associated review, the context menu or double-click should offer "Open Review" as an action, routing through the same `CodeReviewToolViewModel.QueueReviewRequest(...)` path.

### From the tool sidebar

The tool should appear in the sidebar via `ToolCatalogService` like every other tool. Clicking the sidebar icon opens the tool and shows the discovery/listing view (see below).

### Direct open by review ID

A command-palette or go-to-review input somewhere in the tool header that accepts a review number.

## Review Discovery View (Empty-State UX)

When the tool is opened with no active review document, it must not show an empty dock with "No reviews open". That is a dead end.

Instead, the tool host should show a lightweight review listing as its empty/default state. Phase 1 tabs:

- **My Reviews** — reviews authored by the current user (`keywords={user}&keywordsFields[]=author`)
- **Needs My Review** — reviews where current user is a participant with pending review (`hasReviewer={user}&state[]=needsReview`)
- **Recent** — most recently updated reviews visible to the user

Each row shows: review ID, title/first-line, author, state pill, updated timestamp, comment count.

Clicking a row opens that review as a document in the nested `DocumentDock`.

This listing does not need to be fancy in phase 1. A simple `TreeDataGrid` with the fields above is enough. The important thing is that users can find reviews without memorizing IDs or leaving B4U.

Defer to phase 2:

- full-text search across reviews
- saved filters
- review dashboard widgets

## Recommended Tool Shape

Use the same host/document pattern as Diff, Blame, and Change Details.

### Host

`CodeReviewToolViewModel` should:

- be a singleton dockable tool
- own a nested `DocumentDock`
- support one reusable preview document
- support explicit snapshot/open review tabs
- queue navigation-driven preview requests when the tool is not active
- show the review discovery listing when no documents are active or the tool is first opened

This keeps it consistent with the rest of the app and lets users compare multiple reviews if needed.

### Document

`CodeReviewDocumentViewModel` should own one review's working state, but delegate to focused sub-viewmodels to keep the class manageable for a 5.4-mini.

Top-level owned state:

- review ID
- loaded `CodeReviewDetail`
- selected version pair
- active tab
- loading/error state

Delegated to sub-viewmodels:

- `CodeReviewHeaderViewModel` — title, state pill, author, timestamps, primary action buttons, version selector
- `CodeReviewFilesViewModel` — file list, selected file, diff surface coordination, file metadata
- `CodeReviewThreadsViewModel` — thread list for selected file/line, comment composer, reply state
- `CodeReviewSidebarViewModel` — participants, projects, groups, blockers, test status, quick actions
- `CodeReviewActivityViewModel` — activity feed items

Why sub-viewmodels matter: without them, the document VM will be 1500+ lines and impossible for a mini to maintain. Each sub-VM is independently testable and maps to a clear visual region.

The document VM orchestrates loading and passes the loaded `CodeReviewDetail` down to the sub-VMs. Sub-VMs do not call `ICodeReviewService` directly except for mutations they own (e.g., `CodeReviewThreadsViewModel` calls post-comment).

## Recommended UI/UX

Do not copy GitHub pixel-for-pixel. Copy its prioritization.

### Top-level layout

For each review document:

1. header strip
2. tab row
3. main content area
4. right sidebar

### Header strip

Always visible:

- review state pill
- title
- review id
- author avatar/name
- updated timestamp
- version selector
- primary actions:
  - approve
  - request revisions
  - reject/archive if allowed
  - refresh

### Tab row

Phase 1 tabs:

- `Overview`
- `Files Changed`
- `Activity`

Phase 2 tabs:

- `Checks`
- `Conversation` if overview becomes too dense

### Right sidebar

Collapsible, visible by default when the tool has enough horizontal space (>900px). Auto-collapse below that threshold. Users can toggle manually.

Swarm's sidebar is an afterthought. GitHub's is dense but scannable. Aim for GitHub's density with better grouping.

Sections:

- reviewers and required reviewers (with vote indicators: up/down/pending)
- participants
- projects / branches / groups
- test status (pass/fail/running pill, not a wall of text)
- blocked approval items (show why approval is blocked, not just that it is)
- version history (list of versions with timestamps, clickable to set version pair)
- quick actions:
  - join/leave review
  - open in browser
  - toggle notifications

Each section should be independently collapsible with a header. Do not render empty sections — if there are no test results, hide the test section entirely.

### Files Changed tab

This is where GitHub inspiration matters most.

Use a desktop-adapted split layout:

- left: file list tree
- center: active diff/code surface
- right: thread list for selected file or selected line context

#### File list shape

Use a flat list grouped by top-level directory, not a fully expanded tree. Each row shows:

- file action icon (add/edit/delete/move)
- filename (not full depot path — show the path relative to the common prefix)
- comment count badge if threads exist on this file
- read/unread indicator (display-only in phase 1)

Sort: directories alphabetical, files within directory alphabetical. Edits first, then adds, then deletes — this matches the order reviewers care about.

#### Version pair selector

Swarm versions are numbered integers. Display as two dropdowns:

- "From" (default: base/none)
- "To" (default: latest version)

Label format: `v1`, `v2`, etc. with the associated changelist number in parentheses when available. Show a "Changes between v{from} → v{to}" summary label.

GitHub's "Changes since last review" shortcut is worth copying — if the current user has a recorded last-viewed version, offer a one-click "Since my last review" preset.

#### Binary and non-diffable files

Reviews often contain images, assets, or other binary files. The diff surface cannot render those. Show:

- "Binary file changed" placeholder with file size delta
- For image types (png/jpg/gif/svg/bmp): thumbnail preview if the file can be fetched via `p4 print`
- Comment threads on binary files should still be visible in the right panel as file-level comments

Do not crash or show an empty editor for binary files.

Why not a single giant scrolling page in phase 1:

- desktop review is faster with direct file selection
- Swarm API line comment creation requires explicit line/version context
- B4U already has stronger editor-based code surfaces than browser-style static pages

### Overview tab

Include:

- markdown description
- summary cards:
  - files changed
  - comments
  - unresolved tasks
  - tests
  - last updated
- recent activity list
- important open threads

### Activity tab

Backed by Swarm activity feed, not inferred local history.

Include:

- state changes
- reviewer changes
- comment activity
- test activity
- appended/replaced changelist activity

## Swarm v11 Capabilities Confirmed

The following are verified against Perforce's Swarm API documentation linked from the user prompt.

### Review discovery and summary

Verified:

- `GET /api/v11/reviews`
- state filtering
- keyword filtering by:
  - `changes`
  - `author`
  - `participants`
  - `hasReviewer`
  - `description`
  - `updated`
  - `projects`
  - `state`
  - `testStatus`
  - `pending`
  - `groups`
  - `id`
- selective `fields[]`

This is enough to build:

- My reviews
- Needs review
- Needs revision
- Approved pending commit
- Reviews for a changelist

### Review detail payload

Verified review responses include data such as:

- `changes`
- `author`
- `participants`
- `participantsData`
- `description`
- `projects`
- `state`
- `testStatus`
- `commitStatus`
- `groups`
- `complexity`
- `transitions`
- `versions`

That is enough for a strong review header and sidebar.

### Files changed

Verified:

- `GET /api/v11/reviews/{id}/files?from={x}&to={y}`

This returns file lists between review versions, including:

- depot path
- action
- type
- revision
- digest
- whether the response is limited by server file caps

### File read state

Verified:

- `GET /api/v11/reviews/{id}/files/readby`
- `POST /api/v11/reviews/{id}/files/read`
- `POST /api/v11/reviews/{id}/files/unread`

The read/unread write payload uses the review file version, depot path, and digest:

```json
{
  "version": 1,
  "depotFile": "//depot/main/file.cs",
  "digest": "4EFA0A07D6AA3EB68C047D7AB6CB4901"
}
```

B4U represents this in the Files Changed grid with a row action button, read-row styling, and an unread-only filter.

### Comments and threads

Verified:

- `GET /api/v11/comments/reviews/{id}`
- `GET /api/v11/reviews/{id}/comments`
- `POST /api/v11/reviews/{id}/comments`
- `POST /api/v11/reviews/{id}/comments/{commentId}`

Verified comment contexts support:

- review-level comments
- description comments
- file-level comments
- line comments with:
  - `file`
  - `leftLine`
  - `rightLine`
  - `content`
  - `version`
- replies via `context.comment`

That is the critical capability for GitHub-style inline review.

### Activity and approval constraints

Verified:

- `GET /api/v11/reviews/{id}/activity`
- `GET /api/v11/reviews/{id}/transitions`

This is enough to show:

- what state changes are allowed
- why approval is blocked
- test blockers
- minimum-vote blockers
- moderator blockers

### Review mutation

Verified:

- `POST /api/v11/reviews/`
- `PUT /api/v11/reviews/{id}/description`
- `PUT /api/v11/reviews/{id}/participants`
- `DELETE /api/v11/reviews/{id}/participants`
- `POST /api/v11/reviews/{id}/appendchange`
- `POST /api/v11/reviews/{id}/replacewithchange`
- `POST /api/v11/reviews/{id}/join`
- `DEL /api/v11/reviews/{id}/leave`
- participant notification toggle endpoints

### Comment mutation (beyond create)

Verified or expected from Swarm v11:

- `PATCH /api/v11/comments/{id}` — edit comment body
- `DELETE /api/v11/comments/{id}` — delete comment

Phase 1 should support edit and delete for the current user's own comments. This is critical UX — not being able to fix a typo in your own comment is a Swarm-web-tier frustration.

### Tasks on comments

Swarm comments can be flagged as tasks (`taskState` field). States include: `comment` (not a task), `open`, `addressed`, `verified`.

This is one of Swarm's most useful features and a key differentiator from plain commenting. The overview summary cards reference "unresolved tasks" — that requires:

- reading `taskState` from comment responses
- displaying task state in thread views
- toggling task state via `PATCH /api/v11/comments/{id}` with `taskState` field

Phase 1 should display task state. Phase 1 should also support toggling task state (open → addressed, addressed → verified) since it is a single PATCH call. Defer task creation (flagging a new comment as a task) to phase 2 if needed, but it is a single field on the POST body so it may be trivial to include.

### Refresh strategy

Reviews are collaborative. While you review, someone else may be commenting.

Phase 1: manual refresh only. The refresh button in the header reloads the review detail, comments, activity, and file list. Show a subtle "last refreshed: {time}" indicator.

Phase 2 (optional): auto-refresh on a configurable timer (default 60s, minimum 15s). Only refresh metadata and comments — do not re-fetch file diffs unless the version list changed.

Do not use Swarm webhooks or SSE in phase 1. They add deployment complexity and are not universally available.

### Error and unavailable states

The tool must handle these gracefully:

- **Swarm unreachable**: show a clear "Cannot connect to Swarm" banner with retry button. Do not show a broken half-loaded review.
- **Review not found / deleted**: show "Review #{id} was not found" with an option to close the tab.
- **Permission denied**: show "You do not have permission to view this review" — do not show an empty review shell.
- **Partial data**: if some files are restricted but the review itself is visible, show the review with a banner "Some files are not visible due to permissions".
- **Network timeout during mutation**: show the error inline near the action button, not as a global toast that disappears.

## Swarm Constraints That Matter To The Design

### Constraint 1: Comment placement is context-sensitive

For line comments, Swarm wants:

- file path
- left/right line
- review version
- context content

That means the B4U diff surface must own accurate line mapping. The comment system cannot be bolted on after the diff viewer exists.

### Constraint 2: File list is available, not a rich patch payload

From the docs reviewed, I verified file-list endpoints and comment-context endpoints, but not a dedicated Swarm API endpoint that gives a GitHub-style ready-to-render patch payload for the whole review.

Practical consequence:

- B4U should use Swarm for review metadata, threads, transitions, and activity
- B4U should use Perforce data plus the selected review version/change information to render diffs

### Constraint 2a: Swarm version to Perforce revision mapping is non-trivial

Swarm "versions" are sequential integers (v1, v2, v3...). Each version corresponds to a shelved changelist or a committed changelist in Perforce. The review detail payload includes a `versions` array where each entry contains:

- `change` (the Perforce changelist number)
- `archiveChange` (the archive changelist if applicable)
- `stream` (if stream depot)
- `addChangeMode` (append or replace)
- `pending` (whether the change is still pending)

To render a diff between version pairs:

1. Look up the Perforce changelist numbers from the Swarm version entries
2. For "base vs. v{n}": diff between the depot head (or the base revision before the first shelved change) and the shelved content at that version's changelist
3. For "v{m} vs. v{n}": diff between shelved content at version m's changelist and shelved content at version n's changelist
4. Use `p4 print` to fetch file content at specific revisions/shelved CLs, then diff locally
5. Or use `p4 diff2` with the appropriate file specs if both sides are addressable

This mapping logic belongs in `ICodeReviewService`, not in the VM. It should be unit-tested with fixture data before any UI consumes it.

The existing `DiffToolViewModel` / `DiffDocumentViewModel` path uses `DiffRequest` with left/right file specs. The code review diff surface should produce the same `DiffRequest` shape so it can reuse the shared `CodeEditorSurface` without inventing a parallel diff pipeline.

### Constraint 3: Server-side limits exist

The review files endpoint can be `limited=true`.

Practical consequence:

- large reviews need explicit degraded UX:
  - warning banner
  - paging/filtering
  - avoid assuming the returned file list is complete

### Constraint 4: Permissions are real

The docs repeatedly note:

- private project restrictions
- restricted file visibility

Practical consequence:

- the tool must gracefully show partial reviews instead of failing hard

## Implemented Architecture

The following diagrams reflect the actual implemented component relationships as of Milestone 8.

### Component Overview

```mermaid
graph TB
    subgraph "UI Layer (Views)"
        CRToolView["CodeReviewToolView"]
        CRDocView["CodeReviewDocumentView"]
        CRListView["CodeReviewListingView"]
        DiffDocView["DiffDocumentView"]
        CGM["CommentGutterMargin"]
    end

    subgraph "Presentation Layer (ViewModels)"
        CRToolVM["CodeReviewToolViewModel<br/>(singleton dock host)"]
        CRDocVM["CodeReviewDocumentViewModel<br/>(per-review document)"]
        CRListVM["CodeReviewListingViewModel"]
        FilesVM["CodeReviewFilesViewModel<br/>(version selector + file list)"]
        ThreadsVM["CodeReviewThreadsViewModel<br/>(threads + composers)"]
        DiffDocVM["DiffDocumentViewModel"]
        OverlayVM["DiffCommentOverlayViewModel<br/>(line comments + gutter)"]
    end

    subgraph "Domain Layer (Services)"
        CRSvc["ICodeReviewService<br/>CodeReviewService"]
        SwarmSvc["ISwarmService<br/>SwarmService"]
        DiffCoord["IDiffCoordinatorService"]
        DiffProv["IDiffToolProvider"]
        ToolNav["IToolNavigationService"]
        AvatarSvc["IUserAvatarService"]
    end

    subgraph "Models"
        CRDetail["CodeReviewDetail"]
        CRThread["CodeReviewThread"]
        CRComment["CodeReviewComment"]
        DiffCtx["DiffReviewContext"]
        DiffReq["DiffRequest"]
        SwarmDTOs["Swarm DTOs<br/>(SwarmReview, SwarmApiComment, etc.)"]
    end

    CRToolView --> CRToolVM
    CRDocView --> CRDocVM
    CRListView --> CRListVM
    DiffDocView --> DiffDocVM
    DiffDocView --> CGM

    CRToolVM --> CRDocVM
    CRToolVM --> CRListVM
    CRDocVM --> FilesVM
    CRDocVM --> ThreadsVM
    CRDocVM --> DiffCoord
    CRDocVM --> DiffProv
    DiffDocVM --> OverlayVM

    FilesVM --> CRSvc
    ThreadsVM --> CRSvc
    CRDocVM --> CRSvc
    CRListVM --> CRSvc
    CRSvc --> SwarmSvc
    CRSvc --> SwarmDTOs
    CRSvc --> CRDetail
    CRSvc --> CRThread

    OverlayVM --> DiffCtx
    CGM --> OverlayVM
```

### Diff Bridge Flow

This diagram shows how a file selection in the Code Review tool propagates through
to the Diff tool and attaches review context for inline commenting.

```mermaid
sequenceDiagram
    participant User
    participant FilesVM as CodeReviewFilesViewModel
    participant DocVM as CodeReviewDocumentViewModel
    participant DiffCoord as IDiffCoordinatorService
    participant DiffDocVM as DiffDocumentViewModel
    participant OverlayVM as DiffCommentOverlayViewModel
    participant Gutter as CommentGutterMargin

    User->>FilesVM: Select file in list
    FilesVM->>FilesVM: BuildDiffRequest(versionPair, file)
    FilesVM-->>DocVM: ActiveDiffRequest changed (WhenAnyValue)
    DocVM->>DiffCoord: ShowDiffRequestAsync(request, preview=true)
    DiffCoord->>DiffDocVM: ProcessDiffRequestAsync(request)
    DocVM->>DocVM: AttachReviewContextToPreviewDiff()
    DocVM->>DiffDocVM: SetReviewContext(DiffReviewContext)
    DiffDocVM->>OverlayVM: SetReviewContext(context)
    OverlayVM->>OverlayVM: RebuildLineComments()
    OverlayVM-->>Gutter: HasReviewContext = true
    Gutter->>Gutter: UpdateCommentedLines()
    Gutter->>Gutter: Render blue circles + hover "+"
```

### Comment Posting Flow

```mermaid
sequenceDiagram
    participant User
    participant Gutter as CommentGutterMargin
    participant OverlayVM as DiffCommentOverlayViewModel
    participant CRSvc as ICodeReviewService
    participant SwarmSvc as ISwarmService
    participant Swarm as Swarm API

    User->>Gutter: Click line (no existing comment)
    Gutter->>OverlayVM: OpenComposerAtLine(rightLine)
    User->>OverlayVM: Type comment + submit
    OverlayVM->>OverlayVM: PostCommentAsync callback
    Note over OverlayVM: callback is DiffReviewContext.PostCommentAsync
    OverlayVM->>CRSvc: PostFileCommentAsync(reviewId, body, depotFile, rightLine, version)
    CRSvc->>SwarmSvc: PostReviewCommentAsync(reviewId, SwarmPostCommentRequest)
    SwarmSvc->>Swarm: POST /comments/reviews/{id}<br/>body + context[file] + context[rightLine] + context[version]
    Swarm-->>SwarmSvc: SwarmApiComment
    SwarmSvc-->>CRSvc: SwarmApiComment
    CRSvc-->>OverlayVM: CodeReviewComment
    OverlayVM->>OverlayVM: RefreshAsync callback
    Note over OverlayVM: Re-fetches threads, re-attaches context
```

### ViewModel Ownership

```mermaid
graph LR
    CRToolVM["CodeReviewToolViewModel<br/>(singleton)"] --> |"owns DocumentDock"| CRDocVM["CodeReviewDocumentViewModel<br/>(per review)"]
    CRToolVM --> |"owns listing"| CRListVM["CodeReviewListingViewModel"]
    CRDocVM --> |"owns"| FilesVM["CodeReviewFilesViewModel"]
    CRDocVM --> |"owns"| ThreadsVM["CodeReviewThreadsViewModel"]
    DiffDocVM["DiffDocumentViewModel"] --> |"owns"| OverlayVM["DiffCommentOverlayViewModel"]
    CRDocVM -.-> |"attaches context to"| DiffDocVM
```

## Milestone Plan

## Milestone 1: Swarm review foundation

### Goal

Add the raw data plumbing and testable model mapping before building any UI.

### Deliverables

- `ICodeReviewService` and `CodeReviewService`
- all domain models under `B4U/Models/CodeReview/`
- shared Swarm API DTOs under `B4U/Models/Swarm/`, with service-private envelopes in `B4U/Services/Tools/SwarmDtos.cs`
- `ISwarmService` expanded with raw methods for:
  - list reviews (with filters: author, participant, state, keyword)
  - get review detail by id (full payload including versions, participantsData)
  - get review files for version pair
  - get review file read state
  - get review activity
  - get review comments
  - post review comment (review-level, file-level, line-level)
  - reply to comment
  - edit comment (`PATCH`)
  - delete comment (`DELETE`)
  - get transitions
  - update description
  - update participants (add/remove, required flag)
  - append/replace changelist
  - join/leave review
- `CodeReviewService` aggregation:
  - map Swarm DTOs to domain models
  - group flat comments into threaded `CodeReviewThread` list
  - compute transition/action enablement from `CodeReviewTransitions`
  - Swarm version → Perforce changelist mapping (produces `CodeReviewVersionPair` → `DiffRequest`)

### Tests

- JSON fixture mapping tests for all new Swarm DTOs
- unit tests for `CodeReviewService` DTO → domain model mapping
- unit tests for comment → thread grouping logic
- unit tests for transition/action enablement logic
- unit tests for version-pair → `DiffRequest` translation

### Functional validation

Against a live server:

- load review by id
- list reviews for current user
- list files for latest version
- list comments and verify thread grouping
- list transitions
- verify version list maps to correct Perforce changelists

### Exit criteria

- no UI yet, but a single service call can produce a complete `CodeReviewDetail`
- thread grouping is correct for a review with mixed review-level, file-level, and line-level comments

## Milestone 2: Tool shell, discovery listing, and navigation

### Goal

Create the dockable tool, review listing, and open reviews as documents.

### Deliverables

- `CodeReviewToolViewModel` (host with nested `DocumentDock`)
- `CodeReviewDocumentViewModel` (stub — loads review detail, shows title, no tabs yet)
- `CodeReviewListingViewModel` (discovery view with My Reviews / Needs My Review / Recent)
- `CodeReviewToolView`
- `CodeReviewDocumentView` (stub layout)
- `CodeReviewListingView`
- DI registration in `App.axaml.cs`
- view mapping in `ViewLocator.cs`
- tool registration in `ToolRegistrations` (lazy singleton + lazy `DockableToolDefinition`)
- dock placement in `DockFactory` default layout (`SecondaryToolDockId`)
- tool docs update in `docs/src/content/docs/tools/code-review.md`

### UX

- open tool from sidebar → see review listing
- click a listing row → open review as preview document
- open review by id (go-to input in header)
- open second review → open as snapshot document
- reactivate existing review instead of duplicating
- close active snapshot with `Ctrl+W`

### Tests

- tool host tests matching Diff/Blame/ChangeDetails behavior
- document reuse tests by review id
- pending-preview queue tests
- listing VM tests: filter switching, row selection

### Functional validation

- open tool and see review listing populated from Swarm
- click a review → document opens with correct review ID
- open a second review → second tab appears
- close a tab → fallback to previous or listing

### Exit criteria

- the tool exists in the shell, shows a usable review listing, and can hold multiple review documents

## Milestone 3: Overview tab and sidebar

### Goal

Make the review readable before making it commentable.

### Deliverables

- review header
- sidebar sections
- overview tab with markdown description and summary cards
- avatar loading for author/reviewers via `IUserAvatarService`

### Tests

- viewmodel tests for summary-card values
- headless tests for sidebar visibility and empty-state rendering
- avatar-loading tests with fallback behavior

### Functional validation

- open reviews in different states
- verify transitions/test blockers show correctly
- verify private/restricted data degrades cleanly

### Exit criteria

- users can inspect a review without opening the browser

## Milestone 4a: File list and version selector

### Goal

Show the file list for a review and let users switch version pairs. No diff rendering yet.

### Deliverables

- `CodeReviewFilesViewModel` with file list backed by review files endpoint
- version-pair selector (from/to dropdowns)
- file list panel showing: action icon, relative path, comment count badge
- binary file detection (flag files that cannot be diffed)
- large-review warning banner when `limited=true`

### Tests

- viewmodel tests for version switching and file list refresh
- viewmodel tests for file selection state
- unit tests for common-prefix path stripping
- unit tests for binary file detection from file type

### Functional validation

- review with multiple versions → version selector populates correctly
- switching version pair → file list updates
- large review → warning banner appears

### Exit criteria

- users can see the file list and switch version pairs, but cannot yet view diffs

## Milestone 4b: File diff surface

### Goal

Render the selected file's diff using the shared `CodeEditorSurface`.

### Deliverables

- diff rendering for the selected file using `CodeEditorSurface` from the shared editor abstraction work
- Swarm version-pair → `DiffRequest` translation (consuming the service-layer mapping from milestone 1)
- change hunk navigation (next/previous hunk)
- file metadata header (filename, action, revision info)
- binary file placeholder ("Binary file changed" with size delta)

### Important implementation choice

Use a selected-file diff viewer first. Do not start with a giant stacked multi-file scroller.

Reason:

- it is much easier to validate line mapping for inline comments
- it matches a desktop workflow better
- it keeps memory/performance under control for large reviews

### Tests

- unit tests for `DiffRequest` construction from `CodeReviewVersionPair` + file entry
- headless tests for file-selection → diff-surface update
- headless tests for hunk navigation

### Functional validation

- review with edits → diff renders correctly
- review with adds → full file shown as additions
- review with deletes → full file shown as deletions
- review with binary files → placeholder shown, no crash
- review with multiple versions → switching version pair updates diff

### Exit criteria

- users can inspect review diffs inside B4U

## Milestone 5a: Display existing threads and comments (read-only)

### Goal

Show existing review conversations before enabling new comment creation.

### Deliverables

- `CodeReviewThreadsViewModel` displaying threads for the selected file
- thread panel (right side of Files Changed tab) showing:
  - thread context (file/line anchor)
  - comment body, author, timestamp
  - task state indicator (open/addressed/verified)
  - reply chain
- inline thread markers on the diff surface (gutter icons or line highlights indicating where threads exist)
- review-level and description-level comments visible on the Overview tab

### Important technical requirement

Before this milestone, create a tested diff line-mapping helper that can produce:

- left/right line numbers for a given editor line
- the reverse mapping: Swarm comment context (file, leftLine, rightLine, version) → editor line

This is needed to anchor thread markers on the diff surface. Without it, threads will appear in the wrong place.

### Tests

- unit tests for Swarm comment context → editor line mapping
- unit tests for thread grouping and sorting (by file, then by line)
- headless tests for thread panel population when file selection changes
- headless tests for inline thread markers appearing at correct lines

### Functional validation

- review with file-level comments → threads appear in panel
- review with line comments → thread markers appear on correct diff lines
- review with reply chains → replies render in order
- review with task-flagged comments → task state indicator shows correctly

### Exit criteria

- users can read all existing review conversations inside B4U

## Milestone 5b: Comment creation, replies, and editing

### Goal

Support the core GitHub-style review loop: post comments, reply, edit, delete.

### Deliverables

- add review-level comment
- add file-level comment
- add line comment (click a diff line → comment composer opens)
- reply to existing thread
- edit own comment
- delete own comment
- toggle task state (open → addressed → verified)
- refresh thread state after mutation

### Line comment creation flow

The diff line-mapping helper from 5a must produce the Swarm comment context payload:

- `file` (depot path)
- `leftLine` / `rightLine`
- `version` (Swarm version number)
- `content` (the line content for context anchoring)

The comment composer should appear inline below the selected line, similar to GitHub's inline comment box.

### Tests

- unit tests for line mapping from displayed diff to Swarm comment context payload
- service tests for comment/reply/edit/delete payload construction
- headless tests for opening comment composer on line click
- headless tests for reply flow within a thread

### Functional validation

- post review-level comment → appears on refresh
- post file-level comment → appears in thread panel
- post line comment on a changed line → appears inline on diff
- reply to existing comment → reply appears in thread
- edit own comment → edited text persists
- delete own comment → comment removed
- toggle task state → state updates

### Exit criteria

- one reviewer can complete a real review conversation without leaving B4U

## Milestone 6: Review actions and entry points

### Goal

Let users act on a review, not just read it. Wire up entry points from existing tools.

### Deliverables

- approve
- request revisions
- reject
- archive if allowed
- join / leave
- notifications toggle
- update description
- edit participants/reviewers
- append or replace changelist
- entry point from `ChangeDetailsViewModel` (review status → open in CodeReview tool)
- entry point from `CreateReviewDialogViewModel` (after creation → open in CodeReview tool)
- entry point from History tool context menu (if review exists for changelist)

### Tests

- action enablement tests based on transitions
- service tests for description/participant/change mutation payloads
- permission-denied tests

### Functional validation

- approval allowed
- approval blocked by transitions
- request revisions with comment
- add/remove reviewer
- append change to pre-commit review
- replace review change

### Exit criteria

- the tool covers the most important state-changing review actions

## Milestone 7: Quality of life and hardening

### Goal

Make it pleasant enough that users prefer it over Swarm web for daily review.

### Deliverables

- unread/open-thread badges on file list
- keyboard shortcuts:
  - next/previous file (`]` / `[` or configurable)
  - next unresolved thread
  - focus comment composer (`c`)
  - toggle sidebar
- loading states: skeleton placeholders, not blank panels
- error states: per-section error banners (not global toasts) for Swarm failures
- browser fallback for unsupported cases ("Open in Swarm" always available)
- telemetry/logging around failed comment placement or diff mapping
- sidebar auto-collapse below 900px width threshold

### Optional additions only after phase 1 is stable

- check/test dedicated tab
- comment/task read state if server support is confirmed
- archived comment workflows
- attachments/reactions
- mark file read/unread if documented for the target server
- auto-refresh timer

### Tests

- headless keyboard navigation tests
- regression tests for failure handling

### Functional validation

- long review session on a real server
- reopen same review after changes land
- restricted/private review visibility

### Exit criteria

- reviewers can stay inside B4U for most normal review work

## Live Functional Test Matrix

This is more valuable than synthetic-only validation.

Run these against a real Swarm-backed workspace:

1. Open the CodeReview tool and verify review listing populates (My Reviews, Needs My Review, Recent).
2. Click a review in the listing and verify it opens as a document.
3. Open an existing review with at least two versions.
4. Verify file list, author, reviewers, test status, and activity load.
5. Switch version pair and verify file list updates.
6. Open an edited file diff.
7. Open an added file diff.
8. Open a deleted file diff.
9. Open a binary file and verify placeholder (no crash).
10. Verify existing threads display at correct file/line positions.
11. Add a review-level comment.
12. Add a file-level comment.
13. Add a line comment on a changed line.
14. Reply to an existing thread.
15. Edit own comment and verify persistence.
16. Delete own comment and verify removal.
17. Toggle a task-flagged comment (open → addressed) and verify state change.
18. Approve a review that is allowed.
19. Attempt approval on a blocked review and verify blocker messaging.
20. Request revisions with a comment.
21. Add a reviewer and required reviewer.
22. Append a pending changelist to a pre-commit review.
23. Load a review with enough files to trigger large-review behavior.
24. Load a review where some files are permission-restricted.
25. Open a review from ChangeDetails tool via the review-id link.
26. Create a review from Pending tool and verify it opens in CodeReview tool.

## Testing Breakdown By Type

### Unit tests

Good for:

- DTO mapping
- action-state logic
- version-pair mapping
- line-mapping helpers
- comment payload creation

### Avalonia Headless tests

Good for:

- document/tab lifecycle
- file selection behavior
- sidebar/header rendering states
- comment composer opening and binding
- keyboard navigation

### Live server tests

Mandatory for:

- real comment placement
- transitions accuracy
- permissions behavior
- appended/replaced changelist behavior
- large review behavior
- version/diff correctness

## Source Projects Worth Referencing

## GitHub

I did not find an official public source release for the GitHub.com pull-request web UI itself. GitHub does publicly document and open-source GitHub Desktop, but that is a separate product, not the github.com PR interface.

Use GitHub PRs as the UX reference, not as an implementation source dependency.

Relevant references:

- GitHub code review product page: https://github.com/features/code-review
- GitHub Desktop docs: https://docs.github.com/desktop/overview/about-github-desktop
- GitHub Desktop source: https://github.com/desktop/desktop

The "GitHub.com PR UI source is not public" statement above is an inference from the public repos/docs I reviewed, not from a GitHub statement saying that exact sentence.

## Gitea

Useful because it is open source and has familiar PR review flows.

- docs: https://docs.gitea.com/usage/pull-request
- source: https://github.com/go-gitea/gitea

Use it for:

- overall PR information architecture
- open-source implementation reference for file lists, review actions, and PR state presentation

## Forgejo

Useful because its docs explicitly show familiar review flows and inline commenting.

- docs: https://forgejo.org/docs/latest/user/pull-requests-and-git-flow/

Use it for:

- review-button flow
- inline comment affordances
- reviewer sidebar patterns

## Gerrit

Useful because it is an open-source code-review product first, not a repo host with review attached as a side feature.

- review UI overview: https://gerrit-review.googlesource.com/Documentation/user-review-ui.html
- product overview: https://gerrit-review.googlesource.com/Documentation/intro-quick.html
- source mirror: https://github.com/gerritcodereview/gerrit

Use it for:

- change/review screen decomposition
- side-by-side diff behaviors
- keyboard-first review interactions

## GitLab

Useful for threaded discussions and merge-request information layout.

- merge request docs: https://docs.gitlab.com/user/project/merge_requests/
- discussions API docs: https://docs.gitlab.com/api/discussions/

Use it for:

- conversation/thread organization
- open-thread management concepts
- checks/sidebar density balance

## Perforce / Swarm References Used

Reviewed on April 23, 2026:

- Swarm API endpoint index: https://help.perforce.com/helix-core/helix-swarm/swarm/2024.1/Content/Swarm/swarm-apidoc_endpoints-v-current.html
- Swarm reviews API: https://help.perforce.com/helix-core/helix-swarm/swarm/2024.1/Content/Swarm/swarm-api-endpoint-reviews.html
- Swarm comments API: https://help.perforce.com/helix-core/helix-swarm/swarm/2024.1/Content/Swarm/swarm-api-endpoint-comments.html
- Swarm activity API: https://help.perforce.com/helix-core/helix-swarm/swarm/2024.1/Content/Swarm/swarm-api-endpoint-activity.html

Additional note:

- newer Perforce docs show comment read/unread/archive endpoints under the same `/api/v11/comments/...` path family. Do not rely on those unless the target server version is confirmed to support them.

## Execution Rules For The Agent Implementing This

1. Finish the shared editor extraction milestones first through the point where a review diff surface can reuse them (shared editor extraction milestones 1-5, all marked completed).
2. Build the Swarm review foundation service layer before any major UI (milestone 1).
3. Land the tool shell with review listing and navigation (milestone 2).
4. Land overview tab and sidebar (milestone 3).
5. Land the file list and version selector (milestone 4a).
6. Land the diff surface (milestone 4b).
7. Land read-only thread display (milestone 5a).
8. Land comment creation and editing (milestone 5b).
9. Land state-changing actions and entry points from other tools (milestone 6).
10. Land quality-of-life and hardening (milestone 7).
11. After **every** milestone:
    - add tests
    - update `docs/src/content/docs/tools/code-review.md`
    - update this design document with completed status and any deviations
    - build and verify the app compiles

### Why this ordering

- Milestones 1–3 give a useful read-only review inspector before touching diffs.
- Milestone 4a validates file list / version data before milestone 4b tries to render diffs.
- Milestone 5a validates thread anchoring before 5b tries to create new comments.
- Milestone 6 is deferred because state-changing actions are dangerous if the read-only view is wrong.
- Entry points are bundled with milestone 6 because they depend on the tool being functional enough to be worth opening.

### Rules for each milestone

- Do not combine milestones. Ship each one, verify it works, then move on.
- Do not skip tests. The next milestone depends on the previous one being correct.
- Do not invent new architecture patterns. Follow the existing Diff/Blame/ChangeDetails patterns.
- Do not add sub-VMs that are not listed in this document without updating this document first.
- If you encounter an API behavior that differs from this document, update this document before proceeding.
