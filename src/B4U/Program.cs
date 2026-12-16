using Avalonia;
using Avalonia.Logging;
using B4U.Perforce.Native;
using Dock.Settings;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;
using Optris.Icons.Avalonia.MaterialDesign;
using ReactiveUI.Avalonia;
using System;

namespace B4U;

class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        PerforceNativeLibraryResolver.Register();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        // Register icon provider for our application
        IconProvider.Current
            .Register<MaterialDesignIconProvider>()
            .Register<FontAwesomeIconProvider>();

        // Build our app
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace(LogEventLevel.Warning)
            .UseReactiveUI(_ => { })
            .ShowDockablePreviewOnDrag()
            .SetDragPreviewOpacity(0.6);
    }
}
