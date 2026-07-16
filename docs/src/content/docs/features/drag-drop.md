# Drag and Drop

B4U supports drag-and-drop organization in Pending.

## Supported Operations

| Source | Target | Result |
| --- | --- | --- |
| Opened files | Pending changelist | Moves the files to that changelist |
| Opened files | Change group | Moves the files to a changelist in that group |
| Shelved files | Pending changelist | Unshelves the files to that changelist |
| Pending changelist | Change group | Assigns the changelist to the group |

Valid targets display a drop indicator and highlight when the pointer is over them. Multi-row drags show the selected item count.

## Known Limitations

- A changelist moved into a group may remain in its previous position briefly while Pending refreshes.
- Dragging Nav items into Pending is not supported.
- Dragging files from the operating-system file explorer is not supported.
