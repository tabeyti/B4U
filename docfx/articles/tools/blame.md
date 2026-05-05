# Blame Tool

The Blame tool is a singleton dockable tool for inspecting `p4 annotate` output inside B4U. It shows one source file or revision spec at a time, with the file text in AvaloniaEdit and a left annotation gutter grouped by consecutive changelist.

## Opening Blame

Blame is available from single-file context menus in Navigator, Opened Files, Shelved Files, and Submitted Change file lists. Multi-select is intentionally disabled for the initial tool because each blame document owns one annotated file.

Submitted Change file rows open blame at the submitted file revision using:

```text
//depot/path/file#rev
```

Shelved file rows open blame for the depot file head revision. Perforce annotate does not consistently support shelved `@=change` specs across server versions, so shelved blame intentionally uses the depot file instead of the shelved content.

Clicking an annotation opens or focuses Change Details for that changelist. It does not navigate away from the Blame document. Right-clicking an annotation opens a changelist context menu; currently it includes **Open Changelist**.

## Perforce Command

The default command is:

```text
p4 annotate -q -c -u <filespec>
```

Options map directly to `p4 annotate` flags:

| UI option | Perforce flag | Behavior |
| --- | --- | --- |
| Direct trace | none | Blame only direct file history. |
| Branches | `-i` | Follow branch history. |
| Integrations | `-I` | Follow integration history. |
| Deleted lines | `-a` | Include deleted lines. |
| Ignore line endings | `-dl` | Ignore line-ending differences. |
| Ignore whitespace changes | `-db` | Ignore whitespace-change-only differences. |
| Ignore all whitespace | `-dw` | Ignore all whitespace. |

B4U runs annotate through the structured Perforce service path and parses tagged JSON records instead of column text.

## Interface

The Blame tool reuses the Diff tool's document-dock pattern:

- A live preview document is kept for selection-driven requests.
- Snapshot tabs are closable.
- Matching blame requests reuse an existing snapshot tab.
- Connection/workspace reset clears snapshot tabs and preview state.

Each document includes:

- Syntax-highlighted read-only source text.
- Editor line numbers.
- Annotation gutter with grouped changelist/user labels.
- Annotation gutter context menu for the changelist represented by the target line.
- Hover tooltip with changelist, user, submitted date, relative age, and description when describe metadata is available.
- Previous/next group navigation.
- Word wrap, font size, refresh, copy text, and open snapshot controls.
- Minimap showing attribution clusters.

Metadata hydration is best-effort. If `p4 changes` fails for a changelist, the document still renders annotate lines and falls back to the user/date data returned by annotate.

## Implementation Notes

### Metadata Hydration

Blame tooltips display changelist metadata (user, date, description). The tool uses `p4 changes -e <id>` to fetch this metadata rather than `p4 describe`, because `p4 describe` also returns file lists which are unnecessary for tooltip display. This optimization reduces server load and response size when annotating files with many unique changelists.