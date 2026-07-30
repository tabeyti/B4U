# Merge & Copy Tool

Use Merge & Copy for classic branch-spec and integrate/copy workflows.

## What You See

- Branch spec list and detail surface.
- Branch spec create/edit flows.
- Branch diff/preflight context with text filtering and pagination for large mapped file sets.
- Integration/copy operation controls.
- Operation output through Command Log and follow-up resolve routing.

## Common Tasks

- Find a branch spec.
- Create or edit a branch spec.
- Preview differences before integration work.
- Preview and run integrate or copy operations using a branch mapping.
- Continue to Resolve when conflicts or pending resolve records are produced.

## Integrate or Copy with a Branch Mapping

Select a branch mapping, then choose **Integrate...** or **Copy...** from the mapping details or row context menu.

The operation workspace shows each source-to-target mapping before any files are opened:

1. Confirm whether the operation is **Integrate** or **Copy**.
2. Use the direction button to reverse the branch mapping when needed.
3. Keep the default changelist or choose/create a numbered pending changelist.
4. Select **Preview** to load the exact affected-file list.
5. Review the target file, source file, and planned action.
6. Select **Run Integrate** or **Run Copy**.

Changing the operation type, direction, or target changelist invalidates the preview. Preview again before execution so the displayed files always match the command B4U will run.

After a successful operation, use **Open Pending** to review the opened files. Integrate operations also provide **Resolve Now**; the Resolve tool reports when the selected changelist does not contain unresolved files.

The current operation workspace supports classic branch mappings. Explicit path-to-path operations, revision ranges, automatic resolve/submit policies, and advanced force or virtual-integration flags are not yet exposed.

## B4U vs P4V

P4V has mature stream and classic branch/integrate/copy workflows. B4U keeps classic branch-spec browsing/editing, branch diff/preflight with filtering and pagination, preview-first operation execution, Pending navigation, and Resolve handoff inside one docked tool. Use P4V when branch administration or unusual integrate/copy behavior exceeds this surface.

## Related Help

- [Resolve Tool](resolve.md)
- [Command Log](command-log.md)
