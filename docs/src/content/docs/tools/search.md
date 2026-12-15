# Search Tool

Search has two focused modes for common Perforce investigation work: locating depot files from incomplete names and finding submitted changelists by number, description, or changed file.

Hover over a shortened search hint or scope summary to read it in full.

## Files

Enter a complete file name, part of a name, or a partial path. Search is case-insensitive by default and excludes deleted, purged, and archived files.

File results show the depot path, head changelist, revision, action, and Perforce type. A selected file can be sent directly to Navigator, History, or Revision Graph, or its depot path can be copied.

Use **Filters and scope** to:

- search the entire depot, the current B4U path, or a chosen depot path;
- match names by contains, exact name, starts with, or ends with;
- constrain revisions by date or changelist range;
- include deleted files;
- change case-sensitive matching behavior; and
- limit the number of returned files.

Date bounds take precedence when both date and changelist ranges are present. Entire-depot searches require at least two characters and all searches use a server-side result limit.

## Changelists

Enter a changelist number for an exact lookup. Any other text is treated as a complete description phrase; there is no query-language syntax to learn.

Use **Filters and scope** to narrow submitted changelists by:

- affected depot path;
- date or changelist range;
- Perforce user;
- workspace/client;
- a file-name or depot-path substring among the files changed by each candidate CL;
- integrated changes; and
- maximum candidate count.

Description text is not indexed by the normal `p4 changes` command. B4U requests full descriptions for a bounded set of server matches and filters that candidate set locally. The completion message states how many candidate descriptions were checked so the result is not presented as an exhaustive server-wide text index.

### Diagnose a regression between two changelists

When a build was good at one changelist and broken at another:

1. Enter the good CL in **From CL** and the broken CL in **Through CL**. B4U accepts either order and normalizes the range.
2. Enter the known file name or partial path in **Changed file path contains**. Matching is case-insensitive and checks the complete depot path.
3. Optionally enter description text in the main search box, or narrow the depot scope, user, or workspace.
4. Run Search. Results are changelists in the candidate range that changed at least one matching file; the **Matching files** column shows why each CL matched.

The initial `p4 changes` command establishes the bounded candidate set. When the changed-file filter is populated, B4U follows it with one batched `p4 files` query using an exact `@=change` filespec for every candidate. Path matching therefore happens on the server, and only matching file metadata is returned. This avoids the descriptions, duplicate changelist metadata, and other fields returned by `p4 describe -s`.

Changelist results can open in Change Details or be handed off as a set to History. Select a user's avatar or name to open that user in the Users tool.

## Query Details

Expand **Query details** to inspect or copy the generated P4 command. This is optional diagnostic information; it is not required to use Search. All executed commands also remain visible in Command Log.

## B4U vs P4V

P4V Find File supports comparable file-name and revision-range filters. P4V can also use the separately deployed P4 Search service for indexed metadata, description, and file-content queries. B4U currently uses normal P4 commands, adds bounded-search guardrails, and emphasizes direct handoff into its docked Navigator, History, Revision Graph, and Change Details workflows.

## Related Help

- [Nav Tool](nav.md)
- [History Tool](history.md)
- [Change Details Tool](change-details.md)
- [Revision Graph](revision-graph.md)
- [Command Log](command-log.md)
