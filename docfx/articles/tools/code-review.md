# Code Review Tool

The **Code Review Tool** provides a native, integrated Swarm code review experience
directly inside B4U. It replaces the need to context-switch between the desktop
application and the Swarm web UI for day-to-day review workflows.

> For the full component-level design with diagrams, see
> [Code Review Design](../design/code-review-tool-design.md).

## Opening the Tool

The Code Review tool appears in the **tool sidebar** (right panel) alongside Diff,
Blame, and Change Details. Click its icon or use the tool switcher to activate it.

Reviews can also be opened from:
- **Pending tool** — right-click a shelved changelist → "Open Code Review"
- **Change Details** — "Open Swarm Review" button
- **Create Review dialog** — auto-opens the review after creation

All entry points route through `IToolNavigationService.OpenReviewAsync(reviewId)`.

## Discovery / Listing View

When no review is open, the tool shows a **listing view** with three filter tabs:

- **My Reviews** — reviews you authored
- **Needs My Review** — reviews where you are a reviewer and action is needed
- **Recent** — most recently updated reviews across all users

A **Go to review #** text box lets you jump directly to any review by its Swarm ID.

Click any review row to open it as a **live preview** document. The preview reuses a
single document tab that updates as you click different reviews — like VS Code's
italic-tab preview behavior.

## Review Document

Each opened review shows:

### Header Strip
- State pill (NeedsReview, Approved, etc.) with color-coded icon
- Review ID and author (clickable link to Users tool)
- Last updated timestamp
- Refresh and Open in Swarm buttons
- Action error inline banner (shown on failed state transitions)

### Tabs

The review document uses Avalonia's `TabbedPage` control (Semi.Avalonia Line theme) with
`SelectedIndex` bound to `ActiveTabIndex` on the ViewModel. Tab content is declared as
`ContentPage` children — no manual `IsVisible` toggling. Tab order: Overview (0),
Activity (1), Files Changed (2).

#### Overview
- Full description card
- Summary cards: changelists, comments, threads, versions, test status
- Review-level discussion threads with reply support
- Comment composer for new review-level comments

#### Files Changed
- **Version selector** — From/To dropdowns (Base → any version, version → version)
- **File list** — clickable rows that dispatch a `DiffRequest` to the Diff tool
- **File metadata header** — shows action, relative path, binary badge
- **File-level comment threads** — threads anchored to the selected file
- **File comment composer** — add comments on the selected file
- **Limited warning** — banner when server truncates file list

#### Activity
- Timeline of review events (state changes, comments, votes)
- Lazy-loaded on first tab switch

### Sidebar
- **Participants** — user list with `UserLinkControl` (Gravatar avatar + clickable username link), role badges, and vote indicators (thumbs up/down only shown when participant actually voted)
- **Versions** — version numbers with changelist IDs and shelved badges
- **Actions** — Approve, Needs Revision, Reject, Archive (gated by server transitions)
- **Voting** — Vote Up / Vote Down buttons (always available, triggers PATCH /reviews/{id})
- **Participation** — Join/Leave review buttons
- **Projects** — associated Swarm projects

## Diff Bridge (Comment Overlay)

When a file is selected in the Files Changed tab, the tool dispatches a `DiffRequest`
to the general-purpose Diff tool via `IDiffCoordinatorService`. After the diff loads,
the Code Review tool **attaches a review context** to the preview diff document:

1. `CodeReviewDocumentViewModel` calls `AttachReviewContextToPreviewDiff()`
2. This creates a `DiffReviewContext` containing the review ID, depot file, version,
   file threads for that file, and callback delegates for posting comments and refreshing
3. The `DiffDocumentViewModel.SetReviewContext()` passes it to `DiffCommentOverlayViewModel`
4. `CommentGutterMargin` (an AvaloniaEdit `AbstractMargin`) renders:
   - **Blue circles** on lines that have existing comments
   - **"+" hover indicator** on any diff line for new comments
5. Clicking a commented line toggles the comment thread expansion
6. Clicking an uncommented line opens the inline composer
7. After posting, the overlay calls the refresh callback which re-fetches threads from
   the server and re-attaches the updated context

### Key Files
- `DiffReviewContext` — immutable model with review metadata + async callbacks
- `DiffCommentOverlayViewModel` — manages overlay state, line grouping, composer
- `CommentGutterMargin` — custom AvaloniaEdit margin for gutter indicators
- `DiffDocumentView.axaml.cs` — installs margin, wires click events

## Comment System

Comments flow through three layers:

1. **UI** — Composers in `CodeReviewThreadsViewModel` (review/file level) and
   `DiffCommentOverlayViewModel` (line level)
2. **Service** — `ICodeReviewService.PostFileCommentAsync(reviewId, body, depotFile, rightLine, version)`
   builds a `SwarmPostCommentRequest` with file context metadata
3. **API** — `ISwarmService.PostReviewCommentAsync()` serializes the request with
   `context[file]`, `context[leftLine]`, `context[version]`, `context[startLine]`,
   `context[endLine]`, `context[content]` fields

### Comment Features
- **Threading** — flat Swarm comments are grouped into parent/reply threads by `CodeReviewService`
- **Task states** — comments can be Comment, Open, Addressed, or Verified
- **Likes** — like count and liked-by-users displayed per comment
- **Edit/Delete** — own comments can be edited or deleted
- **Live refresh** — after any mutation, threads auto-refresh from the server

## Architecture

| Layer | Components |
|---|---|
| **Models** | `B4U/Models/CodeReview/` — domain models (`CodeReviewDetail`, `CodeReviewThread`, `CodeReviewComment`, `DiffReviewContext`, etc.) |
| **DTOs** | `B4U/Models/Swarm/` — Swarm API response types (`SwarmReview`, `SwarmApiComment`, `SwarmPostCommentRequest`, etc.) |
| **Service** | `ICodeReviewService` / `CodeReviewService` — aggregation, mapping, threading, diff request building |
| **Raw API** | `ISwarmService` / `SwarmService` — HTTP endpoints for review CRUD, comments, transitions, files |
| **ToolVM** | `CodeReviewToolViewModel` — singleton dock host with nested DocumentDock |
| **DocumentVM** | `CodeReviewDocumentViewModel` — per-review document, owns sub-VMs |
| **Sub-VMs** | `CodeReviewFilesViewModel` (file list + version selector), `CodeReviewThreadsViewModel` (threads + composers) |
| **ListingVM** | `CodeReviewListingViewModel` — discovery/filter view |
| **Diff Bridge** | `DiffCommentOverlayViewModel` + `CommentGutterMargin` — composable overlay on existing Diff tool |
| **Navigation** | `IToolNavigationService` — cross-tool entry points |
| **Controls** | `UserLinkControl` — reusable Gravatar avatar + clickable username link |

The tool follows the same **host/document dock** pattern used by the Diff and
Change Details tools, with live preview and closable snapshot documents.

## Swarm Integration

All API calls flow through `ISwarmService` → `SwarmService`, which handles
authentication, JSON deserialization, and error handling. `CodeReviewService`
transforms raw Swarm DTOs into desktop-friendly domain models, including:

- **Comment threading** — groups flat comments into parent/reply threads
- **Transition mapping** — converts allowed state transitions into boolean flags
- **Version mapping** — maps Swarm versions to Perforce changelists
- **File path normalization** — computes relative paths from common depot prefix
- **Diff request building** — constructs `DiffRequest` from version pairs and file metadata
- **Vote API** — upvote/downvote via `PATCH /reviews/{id}` with `vote[value]` parameter

`SwarmService` accepts Swarm server-version differences in review detail JSON, including
`projects` as either an object or an array and `avatar` as either a URL string or an object.
When Perforce discovers `http://localhost` as the Swarm URL, API requests use
`http://127.0.0.1` internally to avoid loopback DNS/IPv6 delays while leaving browser URLs unchanged.

## Status

- **Milestone 1** ✅ Service layer foundation (models, DTOs, API, mapping)
- **Milestone 2** ✅ Tool shell, views, DI wiring, dock integration
- **Milestone 3** ✅ Overview tab polish, sidebar, activity
- **Milestone 4** ✅ File list, version selector, diff integration
- **Milestone 5** ✅ Comment threading, composers, mutations
- **Milestone 6** ✅ Review state actions, entry points, participation
- **Milestone 7** ✅ Bug fixes, endpoint corrections, live refresh
- **Milestone 8** ✅ Diff comment bridge (gutter indicators, line composer, overlay)
- **Milestone 9** ✅ Upvote/downvote, user avatars, line comment metadata, reusable user link control
- **Milestone 10** 🔄 Bug fixes (deep threading, diff thread display), comment likes, badge avatars, comment-to-diff navigation

## Current Notes

- Swarm line comments are side-aware. Comments with `leftLine` anchor to removed/old diff lines; comments with `rightLine` anchor to added/right-side diff lines. `CodeReviewLineAnchor` carries that side information through navigation, gutter bubbles, and minimap markers.
- Swarm reactions are rendered with Apple emoji PNGs using Swarm-compatible image codes. The picker is populated from `emoji-datasource-apple` metadata with a fallback list, and `EmojiImage` caches downloaded image bytes on disk and in memory.
- Reaction badge clicks remove the current user's existing reaction when present; otherwise they add the selected reaction.
