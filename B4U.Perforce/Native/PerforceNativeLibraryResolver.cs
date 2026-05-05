using System.Reflection;
using System.Runtime.InteropServices;

namespace B4U.Perforce.Native;

/// <summary>
/// Registers the native bridge resolver used by hosts that call into <see cref="PerforceConnection"/>.
/// </summary>
public static class PerforceNativeLibraryResolver
{
    private const string PerforceNativeImportName = "Native/perforce_native";
    private static readonly object Gate = new();
    private static bool s_registered;
    private static IntPtr s_perforceNativeHandle;

    /// <summary>
    /// Registers a resolver that loads the native bridge from the host output directory.
    /// </summary>
    public static void Register()
    {
        lock (Gate)
        {
            if (s_registered)
            {
                return;
            }

            NativeLibrary.SetDllImportResolver(typeof(PerforceConnection).Assembly, ResolveNativeLibrary);
            s_registered = true;
        }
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

        string nativePath = Path.Combine(AppContext.BaseDirectory, "Native", GetPerforceNativeLibraryFileName());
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
