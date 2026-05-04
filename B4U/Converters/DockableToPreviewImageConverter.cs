using System;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Dock.Model.Core;

namespace B4U.Converters
{
    public class DockableToPreviewImageConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is IDockable dockable && dockable.Factory is { } factory)
            {
                if (TryGetControl(factory, dockable) is Control control)
                {
                    var width = Math.Max(1, (int)Math.Ceiling(control.Bounds.Width));
                    var height = Math.Max(1, (int)Math.Ceiling(control.Bounds.Height));
                    if (width > 0 && height > 0)
                    {
                        var rtb = new RenderTargetBitmap(new Avalonia.PixelSize(width, height));
                        rtb.Render(control);
                        return rtb;
                    }
                }
            }
            return null;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => throw new NotSupportedException();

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
