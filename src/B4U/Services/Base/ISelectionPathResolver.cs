using B4U.ViewModels.Tools;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Resolves actionable depot and local path selections for context-menu flows.
/// </summary>
public interface ISelectionPathResolver
{
    /// <summary>
    /// Collects depot navigator paths from the selected navigator items.
    /// </summary>
    IReadOnlyList<string> CollectDepotNavigatorPaths(
        IReadOnlyList<NavTreeItemViewModel> selectedItems,
        bool recursiveDirectories,
        bool includeDirectories = true,
        Func<NavTreeItemViewModel, bool>? includeItem = null);

    /// <summary>
    /// Resolves workspace items to depot paths, using mapped depot paths when available and
    /// falling back to relay-based local-to-depot translation when required.
    /// </summary>
    Task<IReadOnlyList<string>> ResolveWorkspaceDepotPathsAsync(
        IReadOnlyList<WorkspacesTreeItemViewModel> selectedItems,
        bool recursiveDirectories,
        bool includeDirectories = true,
        Func<WorkspacesTreeItemViewModel, bool>? includeItem = null);

    /// <summary>
    /// Collects local workspace paths from the selected workspace items.
    /// </summary>
    IReadOnlyList<string> CollectWorkspaceLocalPaths(
        IReadOnlyList<WorkspacesTreeItemViewModel> selectedItems,
        bool recursiveDirectories = false,
        bool includeDirectories = true,
        Func<WorkspacesTreeItemViewModel, bool>? includeItem = null);
}
