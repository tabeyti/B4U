using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Coordinates pending-file actions that need UI intent resolution before delegating to file operations.
/// </summary>
public interface IPendingFileWorkflowService
{
    /// <summary>
    /// Shelves the specified depot files into the resolved changelist.
    /// </summary>
    Task<CommandResult> ShelveFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null);

    /// <summary>
    /// Unshelves the specified depot files into the resolved target changelist.
    /// </summary>
    Task<CommandResult> UnshelveFilesAsync(IReadOnlyList<string> depotFiles, string? sourceChangeId = null, string? targetChangeId = null);

    /// <summary>
    /// Reverts one or more opened files.
    /// </summary>
    Task<CommandResult> RevertFilesAsync(IReadOnlyList<string> depotFiles);

    /// <summary>
    /// Checks out one or more depot files/directories.
    /// </summary>
    Task<CommandResult> CheckoutFilesAsync(IReadOnlyList<string> depotPaths, string? changeId = null);

    /// <summary>
    /// Marks local files as open for add by reconciling add candidates only.
    /// </summary>
    Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null);

    /// <summary>
    /// Marks depot files as open for delete.
    /// </summary>
    Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null);

    /// <summary>
    /// Deletes shelved files from a changelist.
    /// </summary>
    Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null);

    /// <summary>
    /// Returns the currently selected pending changelist id, if any.
    /// </summary>
    string? GetSelectedPendingChangeId();
}
