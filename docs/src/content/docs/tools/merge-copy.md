# Merge & Copy Tool

Use Merge & Copy to preview and run path-based or branch-mapped integrate/copy workflows.

## What You See

- A primary operation setup page for source and target depot paths.
- A secondary Branch Mappings page for saved mapping administration.
- Branch spec create/edit flows.
- Branch diff/preflight context with text filtering and pagination for large mapped file sets.
- Integration/copy operation controls.
- Operation output through Command Log and follow-up resolve routing.

## Common Tasks

- Find a branch spec.
- Create or edit a branch spec.
- Preview differences before integration work.
- Preview and run integrate or copy operations using direct paths or a branch mapping.
- Continue to Resolve when conflicts or pending resolve records are produced.

## Integrate or Copy Files

The tool opens on **Merge / Copy**. Choose **Integrate** or **Copy**, then search for the source and target depot paths with the autocomplete fields. Type to filter immediate depot children, use the dropdown button to browse the current location, or press **Ctrl+Space**. The prominent **Swap** button exchanges the complete source and target field contents. Choose the default changelist or a numbered pending changelist, then select **Preview** before running the operation.

Other tools can open this page with the operation, source path, target path, and changelist already filled in. This keeps context-menu workflows on the same preview-first surface.

## Use a Branch Mapping

Open **Branch Mappings**, select a mapping, then choose **Integrate...** or **Copy...** from the mapping details or row context menu.

The right-hand mapping editor supports both creation and updates:

1. Select the **+** button at the right side of the mapping-list header to create a mapping.
2. Enter the mapping name, owner, description, and lock option.
3. Add one or more source/target path pairs. Both path fields provide depot autocomplete and browsing.
4. Mark a path pair as **Exclude** when it removes a path matched by an earlier row.
5. Select **Save Mapping**. The left-side mapping list refreshes and selects the saved mapping.

For an existing mapping, use the edit icon in the detail header or right-click the mapping and select **Edit Mapping**. You can then change metadata, add or remove path pairs, or update exclusions. **Cancel** restores the server-loaded values.

The operation workspace shows each source-to-target mapping before any files are opened:

1. Confirm whether the operation is **Integrate** or **Copy**.
2. Use the swap button to reverse the branch mapping when needed.
3. Use **Select Changelist** to keep the default changelist or choose/create a numbered pending changelist.
4. Select **Preview** to load the exact affected-file list.
5. Review the target file, source file, and planned action.
6. Select **Run Integrate** or **Run Copy**.

Changing the operation type, direction, or target changelist invalidates the preview. Preview again before execution so the displayed files always match the command B4U will run.

After a successful operation, use **Open Pending** to review the opened files. B4U checks the target changelist after integrate/merge operations and shows a **Resolve Required** warning when files remain unresolved. Integrate operations also provide **Resolve Now**; the Resolve tool reports when the selected changelist does not contain unresolved files.

Revision ranges, automatic resolve/submit policies, and advanced force or virtual-integration flags are not yet exposed.

## B4U vs P4V

P4V has mature stream and classic branch/integrate/copy workflows. B4U keeps classic branch-spec browsing/editing, branch diff/preflight with filtering and pagination, preview-first operation execution, Pending navigation, and Resolve handoff inside one docked tool. Use P4V when branch administration or unusual integrate/copy behavior exceeds this surface.

## Related Help

- [Resolve Tool](resolve.md)
- [Command Log](command-log.md)
