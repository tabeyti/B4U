using Avalonia;
using Avalonia.Logging;
using B4U.Perforce.Native;
using Dock.Settings;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.FontAwesome;
using Optris.Icons.Avalonia.MaterialDesign;
using ReactiveUI.Avalonia;
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace B4U;

class Program
{
    private const string PerforceNativeImportName = "Native/perforce_native";
    private static IntPtr s_perforceNativeHandle;

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        NativeLibrary.SetDllImportResolver(typeof(PerforceConnection).Assembly, ResolveNativeLibrary);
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

    private static IntPtr ResolveNativeLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!string.Equals(libraryName, PerforceNativeImportName, StringComparison.Ordinal))
        {
            return IntPtr.Zero;
        }

        if (s_perforceNativeHandle != IntPtr.Zero)
        {
            return s_perforceNativeHandle;
        }

        var nativePath = Path.Combine(AppContext.BaseDirectory, "Native", GetPerforceNativeLibraryFileName());
        if (!File.Exists(nativePath))
        {
            throw new FileNotFoundException(
                $"The native Perforce bridge was not found at '{nativePath}'. Build the native bridge before launching B4U.",
                nativePath);
        }

        s_perforceNativeHandle = NativeLibrary.Load(nativePath, assembly, searchPath);
        return s_perforceNativeHandle;
    }

    private static string GetPerforceNativeLibraryFileName()
    {
        if (OperatingSystem.IsWindows())
        {
            return "perforce_native.dll";
        }

        if (OperatingSystem.IsMacOS())
        {
            return "libperforce_native.dylib";
        }

        if (OperatingSystem.IsLinux())
        {
            return "libperforce_native.so";
        }

        throw new PlatformNotSupportedException("B4U does not know the native bridge filename for this platform.");
    }
}
