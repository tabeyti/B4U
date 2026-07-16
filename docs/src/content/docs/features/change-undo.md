# Undo Submitted Changes

B4U can open reverse changes from a submitted changelist or file revision into a pending changelist. Undo never submits automatically.

## Undo a Submitted Changelist

1. Open a History changelist grid.
2. Right-click one submitted changelist and select **Undo Changes...**.
3. Select or create the target pending changelist.
4. Review the preview. Large changes load the dialog first and preview on demand.
5. Select **Save Undo**.

## Undo File Revisions

From a file's History, right-click one revision and select **Undo Changes...**. Choose one scope:

- selected revision only;
- an inclusive revision range; or
- the selected revision through head.

Preview the result before saving it to the selected pending changelist. After a successful undo, B4U refreshes Pending and affected file state and invalidates stale diffs.
