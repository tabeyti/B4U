# CustomizeableToolBar development

`B4U.UI.Controls.CustomizeableToolBar` is a reusable toolbar surface with an explicit edit mode. It is intentionally independent of the B4U shell, settings classes, and launcher ViewModels.

## Current behavior

- Horizontal and vertical orientation.
- Optional Edge-style detail overlay for compact vertical toolbars. Hovering for 850 ms opens
  a full item template without resizing the shell rail.
- Native `:pointerover` styles on each realized item container provide hover feedback without managed
  pointer handlers, overlay geometry, coordinate translation, layout callbacks, or animation work.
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
.\scripts\run-playground.ps1
```

The playground gallery's CustomizeableToolBar page exercises horizontal and vertical toolbars, fixed
entries, discovered items, cancellation, and a representative stable-key configuration payload.
It also retains an isolated SkSL hover-border experiment, while the production toolbar uses ordinary
container styling. The previous shared-overlay implementation was removed because its animated brush,
opacity changes, coordinate translation, overlay resizing, and layout reconciliation caused
application-wide hitches and allowed hover feedback to trail rapid pointer movement.

## Shell integration

`ShellBarView` now uses the control for its header and side-rail launchers. Shell templates preserve
the existing 32-pixel normal launchers and 24-pixel compact launchers instead of inheriting the
playground's larger demonstration geometry. Left and right rails reveal inward with mirrored detail
templates.

Shell launcher ViewModels implement `ICustomizeableToolBarItem`. Each surface persists stable order
and hidden keys in `UserSettings.ShellBarCustomizations`:

```json
{
  "Order": ["layout:default", "tool:pending"],
  "Hidden": ["tool:history"]
}
```

Unknown saved keys are retained, while newly discovered entries append in their default order.
The legacy shell-bar More flyouts were removed after integration; the customizable toolbar now owns
the shell-bar interaction surface. Category visibility settings still determine which launcher groups
participate in that surface.
