using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Service for file operations (shelve, unshelve, revert, checkout, delete shelved, reopen).
/// </summary>
public interface IFileOperationService
{
    /// <summary>
    /// Shelve the specified depot files into the given change.
    /// </summary>
    Task<CommandResult> ShelveFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null);

    /// <summary>
    /// Unshelve files from sourceChangeId to targetChangeId.
    /// </summary>
    Task<CommandResult> UnshelveFilesAsync(IReadOnlyList<string> depotFiles, string? sourceChangeId = null, string? targetChangeId = null);

    /// <summary>
    /// Revert one or more opened files.
    /// </summary>
    Task<CommandResult> RevertFilesAsync(IReadOnlyList<string> depotFiles);

    /// <summary>
    /// Revert only unchanged files from the provided set.
    /// </summary>
    Task<CommandResult> RevertUnchangedFilesAsync(IReadOnlyList<string> depotFiles);

    /// <summary>
    /// Checkout one or more depot files/directories (p4 edit).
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
    /// Delete shelved files from a specific changelist.
    /// </summary>
    Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null);

    /// <summary>
    /// Move opened files to a specific pending changelist via reopen.
    /// </summary>
    Task<CommandResult> ReopenFilesToChangeAsync(
        IReadOnlyList<string> depotFiles,
        string targetChangeId,
        string? sourceChangeId = null);

    /// <summary>
    /// Shelve all opened files in the specified changelist.
    /// </summary>
    Task<CommandResult> ShelveAllFilesInChangeAsync(string changeId);

    /// <summary>
    /// Revert all opened files in the specified changelist.
    /// </summary>
    Task<CommandResult> RevertAllFilesInChangeAsync(string changeId);

    /// <summary>
    /// Revert all unchanged files in the specified changelist.
    /// </summary>
    Task<CommandResult> RevertAllUnchangedFilesInChangeAsync(string changeId);

    /// <summary>
    /// Delete all shelved files from a specific changelist.
    /// </summary>
    Task<CommandResult> DeleteAllShelvedFilesInChangeAsync(string changeId);

    /// <summary>
    /// Delete one or more pending changelists.
    /// </summary>
    Task<CommandResult> DeleteChangelistsAsync(IReadOnlyList<string> changeIds);

    /// <summary>
    /// Returns the currently selected pending changelist id, if any.
    /// </summary>
    string? GetSelectedPendingChangeId();

    /// <summary>
    /// Resolves a single submit-eligible numbered pending changelist for the given depot paths.
    /// Returns null when the selection maps to zero or multiple changelists.
    /// </summary>
    Task<string?> TryGetSinglePendingNumberedChangelistForDepotPathsAsync(IReadOnlyList<string> depotPaths);
}
