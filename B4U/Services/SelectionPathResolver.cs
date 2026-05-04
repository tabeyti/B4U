using B4U.Services.Base;
using B4U.ViewModels.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.Services;

/// <summary>
/// Converts UI selections into actionable depot and local path sets for context-menu flows.
/// </summary>
public sealed class SelectionPathResolver : ISelectionPathResolver
{
    private readonly IPathResolutionService _pathResolutionService;

    public SelectionPathResolver(IPathResolutionService pathResolutionService)
    {
        _pathResolutionService = pathResolutionService;
    }

    public IReadOnlyList<string> CollectDepotNavigatorPaths(
        IReadOnlyList<NavTreeItemViewModel> selectedItems,
        bool recursiveDirectories,
        bool includeDirectories = true,
        Func<NavTreeItemViewModel, bool>? includeItem = null)
    {
        HashSet<string> uniquePaths = new(StringComparer.OrdinalIgnoreCase);
        foreach (NavTreeItemViewModel item in selectedItems)
        {
            if (!ShouldIncludeNavigatorItem(item, includeDirectories, includeItem)
                || string.IsNullOrWhiteSpace(item.Path))
            {
                continue;
            }

            uniquePaths.Add(NormalizeDepotPath(item.Path, item.IsDirectory, recursiveDirectories));
        }

        return uniquePaths.ToList();
    }

    public async Task<IReadOnlyList<string>> ResolveWorkspaceDepotPathsAsync(
        IReadOnlyList<WorkspacesTreeItemViewModel> selectedItems,
        bool recursiveDirectories,
        bool includeDirectories = true,
        Func<WorkspacesTreeItemViewModel, bool>? includeItem = null)
    {
        WorkspacePathSelection selection = BuildWorkspacePathSelection(
            selectedItems,
            recursiveDirectories,
            includeDirectories,
            includeItem);

        HashSet<string> depotPaths = new(selection.DirectDepotPaths, StringComparer.OrdinalIgnoreCase);
        if (selection.UnresolvedLocalPaths.Count > 0)
        {
            IReadOnlyList<string> mappedDepotPaths = await _pathResolutionService.GetDepotPathsAsync(selection.UnresolvedLocalPaths);
            foreach (string mappedDepotPath in mappedDepotPaths)
            {
                depotPaths.Add(mappedDepotPath);
            }
        }

        return depotPaths.ToList();
    }

    public IReadOnlyList<string> CollectWorkspaceLocalPaths(
        IReadOnlyList<WorkspacesTreeItemViewModel> selectedItems,
        bool recursiveDirectories = false,
        bool includeDirectories = true,
        Func<WorkspacesTreeItemViewModel, bool>? includeItem = null)
    {
        HashSet<string> uniquePaths = new(StringComparer.OrdinalIgnoreCase);
        foreach (WorkspacesTreeItemViewModel item in selectedItems)
        {
            if (!ShouldIncludeWorkspaceItem(item, includeDirectories, includeItem)
                || string.IsNullOrWhiteSpace(item.LocalPath))
            {
                continue;
            }

            uniquePaths.Add(item.IsDirectory
                ? NormalizeWorkspaceLocalPath(item.LocalPath, recursiveDirectories)
                : item.LocalPath);
        }

        return uniquePaths.ToList();
    }

    private static bool ShouldIncludeNavigatorItem(
        NavTreeItemViewModel item,
        bool includeDirectories,
        Func<NavTreeItemViewModel, bool>? includeItem)
    {
        if (!includeDirectories && item.IsDirectory)
        {
            return false;
        }

        return includeItem?.Invoke(item) ?? true;
    }

    private static bool ShouldIncludeWorkspaceItem(
        WorkspacesTreeItemViewModel item,
        bool includeDirectories,
        Func<WorkspacesTreeItemViewModel, bool>? includeItem)
    {
        if (!includeDirectories && item.IsDirectory)
        {
            return false;
        }

        return includeItem?.Invoke(item) ?? true;
    }

    private static string NormalizeDepotPath(string path, bool isDirectory, bool recursiveDirectories)
    {
        if (!isDirectory || !recursiveDirectories)
        {
            return path;
        }

        return $"{path.TrimEnd('/')}/...";
    }

    private static string NormalizeWorkspaceLocalPath(string localPath, bool recursiveDirectories)
    {
        if (!recursiveDirectories)
        {
            return localPath;
        }

        return Path.Combine(localPath, "...");
    }

    private static WorkspacePathSelection BuildWorkspacePathSelection(
        IReadOnlyList<WorkspacesTreeItemViewModel> selectedItems,
        bool recursiveDirectories,
        bool includeDirectories,
        Func<WorkspacesTreeItemViewModel, bool>? includeItem)
    {
        HashSet<string> depotPaths = new(StringComparer.OrdinalIgnoreCase);
        List<string> unresolvedLocalPaths = [];

        foreach (WorkspacesTreeItemViewModel selectedItem in selectedItems)
        {
            if (!ShouldIncludeWorkspaceItem(selectedItem, includeDirectories, includeItem))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(selectedItem.DepotPath))
            {
                depotPaths.Add(NormalizeDepotPath(selectedItem.DepotPath, selectedItem.IsDirectory, recursiveDirectories));
                continue;
            }

            string localPath = selectedItem.LocalPath;
            if (string.IsNullOrWhiteSpace(localPath))
            {
                continue;
            }

            unresolvedLocalPaths.Add(selectedItem.IsDirectory
                ? NormalizeWorkspaceLocalPath(localPath, recursiveDirectories)
                : localPath);
        }

        return new WorkspacePathSelection(depotPaths.ToList(), unresolvedLocalPaths);
    }

    private sealed record WorkspacePathSelection(
        IReadOnlyList<string> DirectDepotPaths,
        IReadOnlyList<string> UnresolvedLocalPaths);
}
