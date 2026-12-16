using System.Diagnostics;
using System.Runtime.InteropServices;

namespace B4U.Core.Common
{
    /// <summary>
    /// Cross-platform static utilities.
    /// </summary>
    public static class Util
    {
        public static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        public static bool IsLinux => RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
        public static bool IsOSX => RuntimeInformation.IsOSPlatform(OSPlatform.FreeBSD);

        /// <summary>
        /// Get the free space in build download drive
        /// </summary>
        /// <param name="driveName">Eg: C:\\</param>
        /// <returns>Decimal value representing free space in GB, otherwise -1</returns>
        public static decimal GetTotalFreeSpace(string driveName)
        {
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (drive.IsReady && drive.Name == driveName)
                {
                    //Return the freespace in GB
                    return Convert.ToDecimal(drive.TotalFreeSpace) / 1000000000;
                }
            }
            return -1;
        }

        /// <summary>
        /// Opens a folder on the user's machine
        /// </summary>
        /// <param name="path">The folder or file path.</param>
        public static void OpenFolder(string path, string? file = null)
        {
            // Update path to use OS's separators
            path = Path.GetFullPath(path);

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // If a file path, use explorer to open folder with file selected
                if (File.Exists(path))
                {
                    Process.Start(@"explorer.exe", $"/select,\"{path}\"");
                }
                else
                {
                    Process.Start(@"explorer.exe", path);
                }
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.FreeBSD))
            {
                Process.Start("open", path);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                Process.Start("mimeopen", path);
            }
        }

        /// <summary>
        /// Opens a file in the default editor on the user's machine.
        /// </summary>
        /// <param name="path">The file path.</param>
        public static void OpenFile(string path)
        {
            // Update path to use OS's separators
            path = Path.GetFullPath(path);

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                new Process
                {
                    StartInfo = new ProcessStartInfo(path) { UseShellExecute = true }
                }.Start();
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.FreeBSD))
            {
                Process.Start("open", path);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                Process.Start("mimeopen", path);
            }
        }

        /// <summary>
        /// Opens the provided URI is the user's default browser.
        /// </summary>
        /// <param name="uri"></param>
        public static void OpenLink(string link)
        {
            var uri = new Uri(link);
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                new Process
                {
                    StartInfo = new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }
                }.Start();
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", uri.AbsoluteUri);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                Process.Start("xdg-open", uri.AbsoluteUri);
            }
        }
    }
}
