using Avalonia;
using Avalonia.Controls;
using Dock.Avalonia.Contract;
using Dock.Avalonia.Controls;
using Dock.Model.Core;

namespace B4U.Drag
{
    public class PreviewOffsetCalculator : IDragOffsetCalculator
    {
        public PixelPoint CalculateOffset(Control dragControl, DockControl dockControl, Point pointerPosition)
        {
            var pointerScreen = dockControl.PointToScreen(pointerPosition);

            if (dragControl.DataContext is IDockable dockable && dockControl.Layout?.Factory is { } factory)
            {
                var control = TryGetControl(factory, dockable);
                if (control is not null)
                {
                    var topLeft = control.PointToScreen(new Point());
                    return topLeft - pointerScreen;
                }
            }

            var fallbackTopLeft = dragControl.PointToScreen(new Point());
            return fallbackTopLeft - pointerScreen;
        }

        private static Control? TryGetControl(IFactory factory, IDockable dockable)
        {
            if (factory.VisibleDockableControls.TryGetValue(dockable, out var visible) && visible is Control v)
                return v;
            if (factory.PinnedDockableControls.TryGetValue(dockable, out var pinned) && pinned is Control p)
                return p;
            if (factory.TabDockableControls.TryGetValue(dockable, out var tab) && tab is Control t)
                return t;
            return null;
        }
    }
}
