# CustomizeableToolBar development

`B4U.UI.Controls.CustomizeableToolBar` is a reusable toolbar surface with an explicit edit mode. It is intentionally independent of the B4U shell, settings classes, and launcher ViewModels.

## Current behavior

- Horizontal and vertical orientation.
- Optional Edge-style detail overlay for compact vertical toolbars. Hovering for 850 ms opens
  a full item template without resizing the shell rail.
- One shared compact-item hover border with a rotating conic shine. The target snaps to the hovered
  item and only its opacity and brush angle animate.
- Built-in edit/done toggle.
- Drag-handle reordering for mutable `IList` item sources such as `ObservableCollection<T>`.
- The real item container follows the pointer while translated siblings get out of its way.
- A reorder is committed to the source exactly once, when the pointer is released.
- Edge auto-scroll while dragging through longer toolbars.
- Hide/show controls in edit mode. Hidden entries occupy no space outside edit mode.
- `Ctrl+Arrow` keyboard reordering for a focused item.
- `Escape` cancellation that restores the order and visibility captured when editing began.
- Commands and events for reorder, visibility change, commit, and cancellation notifications.

Items implement `ICustomizeableToolBarItem` to expose a stable persistence key and their visibility/reorder capabilities. The control mutates only collection order and item visibility. Consumers remain responsible for serializing stable keys.

## Playground

Use the lightweight host instead of launching B4U:

```powershell
.\B4U.UI.Playground\run.ps1
```

The playground gallery's CustomizeableToolBar page exercises horizontal and vertical toolbars, fixed
entries, discovered items, cancellation, and a representative stable-key configuration payload.
It also retains an isolated SkSL hover-border experiment for comparing a runtime shader with the
lighter production-shaped conic-brush implementation.

## Integration boundary

Future shell integration should adapt shell launcher entries to `ICustomizeableToolBarItem`, bind an `ObservableCollection`, and persist:

```json
{
  "Order": ["layout:default", "tool:pending"],
  "Hidden": ["tool:history"]
}
```

Unknown saved keys should be retained by the application persistence layer, while newly discovered entries should append in their default order. Separators and other derived presentation entries should not be persisted.
