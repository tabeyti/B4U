namespace B4U.Diagnostics.Core.Services;

/// <summary>
/// Resolves known B4U log folder locations for the current user.
/// </summary>
public static class KnownLogFolders
{
    /// <summary>
    /// Gets the default development log folder.
    /// </summary>
    public static string DevelopmentLogs =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".b4u", "dev", "logs");

    /// <summary>
    /// Gets the default user log folder.
    /// </summary>
    public static string UserLogs =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".b4u", "logs");

    /// <summary>
    /// Finds the newest log file in the specified folder.
    /// </summary>
    public static string? FindLatestLogFile(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return null;
        }

        return Directory.EnumerateFiles(folder, "*.txt")
            .Concat(Directory.EnumerateFiles(folder, "*.log"))
            .Select(path => new FileInfo(path))
            .Where(file => file.Exists)
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ThenByDescending(file => file.Name, StringComparer.OrdinalIgnoreCase)
            .Select(file => file.FullName)
            .FirstOrDefault();
    }
}
