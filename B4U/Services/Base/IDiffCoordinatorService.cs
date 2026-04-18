using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Perforce.Models;

namespace B4U.Services.Base;

/// <summary>
/// Service for coordinating diff operations between files.
/// </summary>
public interface IDiffCoordinatorService
{
    /// <summary>
    /// Display the requested diff using either the live preview document, a snapshot tab, or the external diff tool.
    /// </summary>
    Task ShowDiffRequestAsync(B4U.Models.DiffRequest request, bool usePreviewTab = false);

    /// <summary>
    /// Diff an opened workspace file against its shelved revision in the currently selected pending changelist.
    /// </summary>
    Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false);

    /// <summary>
    /// Diff a shelved file against the current workspace file content.
    /// </summary>
    Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false);

    /// <summary>
    /// Diff a shelved file against the have/base revision it was created from.
    /// </summary>
    Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false);

    /// <summary>
    /// Diff a shelved file against the latest head revision.
    /// </summary>
    Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false);

    /// <summary>
    /// Display a diff in the diff tool.
    /// </summary>
    Task ShowDiffAsync(FileDiff diff, bool openInNewWindow = false);

    /// <summary>
    /// Display an explicit depot-spec diff in the diff tool.
    /// </summary>
    Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false);

    /// <summary>
    /// Display the workspace file diff against the provided depot/base spec.
    /// </summary>
    Task ShowWorkspaceDiffAgainstSpecAsync(string depotSpec, bool openInNewWindow = false);

    /// <summary>
    /// Diff a file against the latest (head) revision on the server.
    /// This compares the workspace file (or have revision) against #head.
    /// </summary>
    Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false);

    /// <summary>
    /// Invalidate any cached diffs for the specified files.
    /// Called after sync operations to ensure stale diffs are refreshed.
    /// </summary>
    void InvalidateDiffsForFiles(IReadOnlyList<string> depotFiles);
}
