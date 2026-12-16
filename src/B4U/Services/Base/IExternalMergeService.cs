using System.Threading.Tasks;
using B4U.Perforce;

namespace B4U.Services.Base;

/// <summary>
/// Service for launching external merge applications during resolve operations.
/// </summary>
public interface IExternalMergeService
{
    /// <summary>
    /// Whether an external merge application is configured.
    /// </summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Whether P4Merge is being used as the merge tool.
    /// </summary>
    bool IsUsingP4Merge { get; }

    /// <summary>
    /// Launches the external merge tool for a file that needs resolve.
    /// Fetches base and theirs files from depot to temp locations, uses local file as yours/result.
    /// After user accepts the merge, runs <c>p4 resolve -ae</c> to mark the file as resolved.
    /// </summary>
    /// <param name="depotFile">The depot file path (without revision) for the resolve command.</param>
    /// <param name="baseSpec">The depot file spec for the base (common ancestor) file, e.g. //depot/file#3.</param>
    /// <param name="theirsSpec">The depot file spec for theirs (source) file, e.g. //depot/file#5.</param>
    /// <param name="localPath">The local workspace path for yours/result file.</param>
    /// <param name="changeId">Optional changelist ID to scope the resolve.</param>
    /// <returns>True if the merge was completed and resolved successfully.</returns>
    Task<bool> LaunchMergeToolFromSpecsAsync(
        string depotFile,
        string baseSpec,
        string theirsSpec,
        string localPath,
        string? changeId = null);

    /// <summary>
    /// Launches the external merge tool with explicit file paths.
    /// </summary>
    /// <param name="baseFile">Path to the base (common ancestor) file.</param>
    /// <param name="theirsFile">Path to "theirs" file (source of integration).</param>
    /// <param name="yoursFile">Path to "yours" file (target of integration).</param>
    /// <param name="resultFile">Path where the merged result should be written.</param>
    /// <param name="fileExtension">Optional file extension for per-extension tool selection.</param>
    /// <returns>True if the merge tool was launched successfully.</returns>
    Task<bool> LaunchMergeToolAsync(
        string baseFile,
        string theirsFile,
        string yoursFile,
        string resultFile,
        string? fileExtension = null);

    /// <summary>
    /// Creates an interactive resolve session for a single file.
    /// The session manages a live p4 resolve process that can receive commands.
    /// </summary>
    /// <param name="depotFile">The depot file path to resolve.</param>
    /// <returns>The interactive session, or null if creation failed.</returns>
    InteractiveResolveSession? CreateInteractiveSession(string depotFile);

    /// <summary>
    /// Reverts a file to undo any changes made during an interactive resolve session.
    /// </summary>
    /// <param name="depotFile">The depot file path to revert.</param>
    Task RevertFileAsync(string depotFile);
}
