# Time-lapse Tool Plan

## Intent

Build a B4U Time-lapse tool for line-level file history investigation. P4V is the baseline interaction model: a revision rail, annotated file content, selected revision metadata, submitted changelist description, and user/change context. B4U should make the same workflow faster to scan, less wasteful on screen space, and more directly connected to Diff, Blame, Change Details, and future review/integration context.

## Initial Scope

The first implementation is a dockable single-file tool that loads from the active file record.

Implemented data sources mirror the P4V startup pattern where useful:

- `p4 fstat -Olhp <file>` for current file metadata.
- `p4 filelog -l -t -mN <file>` for revision rail metadata.
- `p4 annotate -a -q -t -c -dl <file>` for line origin data across the loaded file.
- Annotate fallback metadata for per-line users/timestamps when filelog output does not cover a line's change.

The tool should avoid shelling out from ViewModels. All Perforce calls go through `PerforceService` extension methods and a dedicated `ITimeLapseService`.

## Status Update (2026-06-16)

Milestone 1 is partially implemented in the current branch.

Implemented now:

- `TimeLapseToolViewModel` is registered as a dockable primary tool and appears in the tool catalog/sidebar/default layout.
- `ITimeLapseService` and `TimeLapseService` load file history and annotated line data up front.
- Perforce startup calls are bounded to file-level load: `filelog` and `annotate` are run once for the active file load.
- Revision selection no longer performs Perforce calls. Slider/node changes update selected revision details, selected-change highlighting, and reconstructed historical content from in-memory snapshots only.
- The custom revision rail no longer animates selection. Pointer movement previews locally; pointer release commits the selected revision.
- The annotated text surface now uses the shared AvaloniaEdit-backed `CodeEditorSurface` with TextMate syntax highlighting, native text selection/copy, zoom behavior, line numbers, word wrap, and time-lapse-specific margin/background decorations for change/user/age metadata.
- The details pane hides empty metadata fields instead of showing labels with blank values.
- Aging colors are exposed as compact start/end color pickers with a live gradient preview, and changes repaint the editor background renderer without reloading Perforce data.
- Selected revision details include avatar-backed user display and markdown-rendered changelist description.
- Toolbar actions exist for refresh, open changelist, diff previous, blame selected revision, and copy revision spec.
- Tool docs exist at `docs/src/content/docs/tools/time-lapse.md`, and Astro navigation/index entries are wired.

Known current limits:

- The historical line surface is reconstructed from annotate `lower`/`upper` lifetime metadata, so unusual integration or move edge cases may still need validation against live workspaces.
- Content range filtering currently narrows the revision rail/selection bounds; selected revision changes drive line lifetime visibility.
- `Show aging` and `Show user information` are display-only toggles and do not trigger additional Perforce queries.
- Aging gradient colors are adjustable in the tool surface but are not yet persisted to user settings.
- File size/client details are limited because the per-revision `fstat -OL -L` path was removed to avoid selection-time server calls.

Recommended next work:

1. Validate annotate `lower`/`upper` lifetime behavior against integration-heavy and renamed-file live workspace samples.
2. Add broader tests around `TimeLapseService` data projection using captured tagged output samples.
3. Decide whether `filelog -1 -l` should replace or supplement the current bounded `filelog -l -t -mN` call for this tool after validating the tagged output shape against a live workspace.

## User Experience

Primary layout:

- Top toolbar: file path, mode, content revision range, scale, user info toggle, aging toggle, refresh, diff previous, open changelist, blame selected revision.
- Revision rail: compact custom control with low visual cost, selectable revisions, and density markers.
- Main content: shared AvaloniaEdit code editor with syntax highlighting, native selection/copy, change/user margin metadata, selected-change emphasis, and line backgrounds colored by origin age.
- Details pane: compact metadata for the selected revision, avatar-backed user control, markdown-rendered description, file type, file size, action, and changelist link.

The details pane must not dominate vertical space. The source content and revision rail are the primary investigation surfaces.

## Custom Control Direction

Use custom controls rather than a TreeDataGrid or one control per source line:

- `TimeLapseRevisionRailControl`: renders the timeline/revision rail and handles pointer selection without triggering server work during pointer movement.
- `TimeLapseAnnotationMargin` and `TimeLapseLineBackgroundRenderer`: extend `CodeEditorSurface` with line metadata lanes, selected-change emphasis, and aging backgrounds.

Both controls should accept immutable or snapshot-style item lists from the ViewModel so selection changes avoid repeated `ObservableCollection` churn.

## ViewModel Responsibilities

`TimeLapseToolViewModel` should:

- Track active file, selected revision, revision range, scale, and display toggles.
- Load revision history and annotate data once per file/range refresh.
- Keep selected revision changes in memory so moving the rail does not rebuild the whole tool state or query Perforce.
- Use load-version guards so stale async work does not overwrite newer selections.
- Route actions through existing workflow services:
  - `IToolNavigationService.OpenSubmittedChangeByIdAsync`
  - `IDiffCoordinatorService.ShowExplicitDiffAsync`
  - `IToolNavigationService.ShowBlameAsync`
  - `IClipboardService.SetTextAsync`

## Performance Rules

- Build lists off-thread/service-side, then swap snapshots into ViewModel properties.
- Avoid per-line Avalonia controls for source content.
- Avoid incremental additions for large collections; assign completed `IReadOnlyList<T>` snapshots.
- Hydrate changelist metadata in batches through `p4 changes -e`.
- Keep selected revision changes scoped to in-memory detail/highlight updates, not tool-wide reloads.

## Milestones

### Milestone 1: Usable Time-lapse Surface

- Register Time-lapse as a dockable primary tool.
- Load active file revision history.
- Select revisions from a non-animated rail.
- Render annotated content from the up-front annotate snapshot with age coloring.
- Show selected revision details with avatar user control and markdown description.
- Provide open changelist, diff previous, blame revision, and copy revision spec actions.

### Milestone 2: Range And Scale Polish

- Make content range filtering affect both rail and selected revision bounds.
- Support revision and changelist scale modes in the rail.
- Add clearer summary marks for dense history ranges.
- Persist default max revisions and display toggles in user settings.

### Milestone 3: Diff Integration

- Show inline or side-by-side diffs for selected revision vs previous.
- Add two-revision selection mode.
- Add a compact changed-line overview lane.
- Route heavyweight diff rendering through the existing Diff tool when full context is needed.

### Milestone 4: Lifetime And Aging Controls

- Add lifetime rectangles in the margin for line survival across revisions.
- Persist user-configurable gradient colors through user settings.
- Add optional author grouping and user filters.

## Documentation Updates

When Milestone 1 is implemented:

- Add `docs/src/content/docs/tools/time-lapse.md`.
- Add Time-lapse to `docs/src/content/docs/tools/README.md`.
- Add Time-lapse to `docs/src/data/docsNavigation.ts`.

## Open Questions

- Should the tool replace Blame as the mental-model equivalent of P4V Time-lapse, or should Blame stay as the simpler attribution surface? Recommendation: keep both. Blame is optimized for line ownership; Time-lapse is optimized for revision navigation.
- Should content load automatically on every active-file change? Recommendation: only when the tool is selected or activated, matching expensive-tool behavior elsewhere in B4U.
- Should selected line/change be shared through `AppState`? Recommendation: not initially. Use explicit workflow actions until another tool needs this as shared navigation state.
