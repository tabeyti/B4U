using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Service for launching external diff applications.
/// </summary>
public interface IExternalDiffService
{
    /// <summary>
    /// Whether an external diff application is configured and enabled.
    /// </summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Launches the external diff application with the specified files.
    /// </summary>
    /// <param name="leftFile">Path to the left (base/older) file.</param>
    /// <param name="rightFile">Path to the right (newer) file.</param>
    /// <param name="leftLabel">Optional label for the left file.</param>
    /// <param name="rightLabel">Optional label for the right file.</param>
    /// <returns>True if the application was launched successfully.</returns>
    Task<bool> LaunchDiffAsync(string leftFile, string rightFile, string? leftLabel = null, string? rightLabel = null);

    /// <summary>
    /// Launches the external diff application comparing a depot file revision against the workspace file.
    /// This will fetch the depot revision to a temp file first.
    /// </summary>
    /// <param name="depotSpec">Depot file spec with revision (e.g., //depot/file.txt#5).</param>
    /// <param name="localFile">Path to the local workspace file.</param>
    /// <returns>True if the application was launched successfully.</returns>
    Task<bool> LaunchWorkspaceDiffAsync(string depotSpec, string localFile);

    /// <summary>
    /// Launches the external diff application comparing two depot file revisions.
    /// This will fetch both revisions to temp files first.
    /// </summary>
    /// <param name="leftSpec">Left depot file spec with revision.</param>
    /// <param name="rightSpec">Right depot file spec with revision.</param>
    /// <returns>True if the application was launched successfully.</returns>
    Task<bool> LaunchDepotDiffAsync(string leftSpec, string rightSpec);
}
