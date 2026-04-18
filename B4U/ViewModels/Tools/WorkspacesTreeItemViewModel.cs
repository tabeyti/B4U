using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DynamicData;
using B4U.Perforce;
using B4U.Perforce.Records;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

/// <summary>
/// ViewModel for a single item in the workspace (local filesystem) tree.
/// </summary>
public partial class WorkspacesTreeItemViewModel : TreeItemBase
{
    private ObservableCollection<WorkspacesTreeItemViewModel>? _children;
    public ObservableCollection<WorkspacesTreeItemViewModel> Children => _children ??= LoadChildren();

    [Reactive] private bool _isDirectory;
    [Reactive] private DateTime _modTime;
    [Reactive] private long _size;
    [Reactive] private bool _isCheckedOut;
    [Reactive] private bool _isOutOfDate;
    [Reactive] private bool _isNeedsResolve;

    /// <summary>
    /// The depot path corresponding to this local file (if mapped).
    /// </summary>
    public string? DepotPath { get; set; }

    /// <summary>
    /// The local filesystem path.
    /// </summary>
    public string LocalPath { get; }

    /// <summary>
    /// File extension (without dot) for files, empty for directories.
    /// </summary>
    public string Extension { get; }

    private readonly PerforceService _perforceService;
    private readonly string _workspaceRoot;

    /// <summary>
    /// Creates a workspace tree item from a DirectoryInfo.
    /// </summary>
    public WorkspacesTreeItemViewModel(DirectoryInfo dirInfo, PerforceService perforceService, string workspaceRoot)
    {
        _perforceService = perforceService ?? throw new ArgumentNullException(nameof(perforceService));
        _workspaceRoot = workspaceRoot;

        LocalPath = dirInfo.FullName;
        Extension = string.Empty;
        UpdateFrom(dirInfo);
    }

    /// <summary>
    /// Creates a workspace tree item from a FileInfo.
    /// </summary>
    public WorkspacesTreeItemViewModel(FileInfo fileInfo, PerforceService perforceService, string workspaceRoot)
    {
        _perforceService = perforceService ?? throw new ArgumentNullException(nameof(perforceService));
        _workspaceRoot = workspaceRoot;

        LocalPath = fileInfo.FullName;
        Extension = fileInfo.Extension.TrimStart('.');
        UpdateFrom(fileInfo);
    }

    /// <summary>
    /// Creates a root workspace tree item from the workspace root path.
    /// Shows the full local path as the name (like P4V).
    /// </summary>
    public WorkspacesTreeItemViewModel(string workspaceRoot, PerforceService perforceService)
    {
        _perforceService = perforceService ?? throw new ArgumentNullException(nameof(perforceService));
        _workspaceRoot = workspaceRoot;

        LocalPath = workspaceRoot;
        Extension = string.Empty;
        UpdateFrom(new DirectoryInfo(workspaceRoot), isRoot: true);
    }

    private ObservableCollection<WorkspacesTreeItemViewModel> LoadChildren()
    {
        var items = new ObservableCollection<WorkspacesTreeItemViewModel>();

        if (!IsDirectory || !Directory.Exists(LocalPath))
        {
            HasLoadedChildren = true;
            return items;
        }

        try
        {
            var dirInfo = new DirectoryInfo(LocalPath);

            // Add directories first
            foreach (var subDir in dirInfo.EnumerateDirectories()
                         .Where(d => !d.Attributes.HasFlag(FileAttributes.Hidden) && !d.Attributes.HasFlag(FileAttributes.System))
                         .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
            {
                items.Add(new WorkspacesTreeItemViewModel(subDir, _perforceService, _workspaceRoot));
            }

            // Add files
            foreach (var file in dirInfo.EnumerateFiles()
                         .Where(f => !f.Attributes.HasFlag(FileAttributes.Hidden) && !f.Attributes.HasFlag(FileAttributes.System))
                         .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                items.Add(new WorkspacesTreeItemViewModel(file, _perforceService, _workspaceRoot));
            }

            PopulatePerforceMetadata(items);
        }
        catch (UnauthorizedAccessException)
        {
            // Ignore directories we can't access
        }
        catch (IOException)
        {
            // Ignore IO errors
        }

        HasLoadedChildren = true;
        return items;
    }

    public void UpdateFrom(DirectoryInfo dirInfo, bool isRoot = false)
    {
        Name = isRoot
            ? dirInfo.FullName.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar)
            : dirInfo.Name;
        Path = LocalPath;
        IsDirectory = true;
        HasChildren = true;
        IsRoot = isRoot;
        Size = 0;

        try
        {
            ModTime = dirInfo.LastWriteTime;
        }
        catch
        {
            ModTime = DateTime.MinValue;
        }
    }

    public void UpdateFrom(FileInfo fileInfo)
    {
        Name = fileInfo.Name;
        Path = LocalPath;
        IsDirectory = false;
        HasChildren = false;
        IsRoot = false;

        try
        {
            ModTime = fileInfo.LastWriteTime;
            Size = fileInfo.Length;
        }
        catch
        {
            ModTime = DateTime.MinValue;
            Size = 0;
        }
    }

    public Task RefreshLoadedChildrenAsync()
    {
        if (!IsDirectory || _children == null)
        {
            return Task.CompletedTask;
        }

        ReconcileChildren();
        foreach (WorkspacesTreeItemViewModel child in _children.Where(child => child.IsDirectory && child.HasLoadedChildren && child.IsExpanded).ToList())
        {
            child.RefreshLoadedChildrenAsync().GetAwaiter().GetResult();
        }

        return Task.CompletedTask;
    }

    private void ReconcileChildren()
    {
        List<WorkspacesTreeItemViewModel> latestChildren = [];
        if (Directory.Exists(LocalPath))
        {
            var dirInfo = new DirectoryInfo(LocalPath);
            foreach (var subDir in dirInfo.EnumerateDirectories()
                         .Where(d => !d.Attributes.HasFlag(FileAttributes.Hidden) && !d.Attributes.HasFlag(FileAttributes.System))
                         .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
            {
                latestChildren.Add(new WorkspacesTreeItemViewModel(subDir, _perforceService, _workspaceRoot));
            }

            foreach (var file in dirInfo.EnumerateFiles()
                         .Where(f => !f.Attributes.HasFlag(FileAttributes.Hidden) && !f.Attributes.HasFlag(FileAttributes.System))
                         .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                latestChildren.Add(new WorkspacesTreeItemViewModel(file, _perforceService, _workspaceRoot));
            }
        }

        PopulatePerforceMetadata(latestChildren);

        Dictionary<string, WorkspacesTreeItemViewModel> existingByPath = Children
            .Where(child => !string.IsNullOrWhiteSpace(child.LocalPath))
            .ToDictionary(child => child.LocalPath, StringComparer.OrdinalIgnoreCase);
        HashSet<string> incomingPaths = new(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < latestChildren.Count; index++)
        {
            WorkspacesTreeItemViewModel incoming = latestChildren[index];
            incomingPaths.Add(incoming.LocalPath);
            if (existingByPath.TryGetValue(incoming.LocalPath, out WorkspacesTreeItemViewModel? existing))
            {
                if (incoming.IsDirectory)
                {
                    existing.UpdateFrom(new DirectoryInfo(incoming.LocalPath), existing.IsRoot);
                }
                else
                {
                    existing.UpdateFrom(new FileInfo(incoming.LocalPath));
                }

                int currentIndex = Children.IndexOf(existing);
                if (currentIndex >= 0 && currentIndex != index)
                {
                    Children.Move(currentIndex, index);
                }
            }
            else
            {
                Children.Insert(index, incoming);
            }
        }

        for (int index = Children.Count - 1; index >= 0; index--)
        {
            if (!incomingPaths.Contains(Children[index].LocalPath))
            {
                Children.RemoveAt(index);
            }
        }
    }

    private void PopulatePerforceMetadata(IReadOnlyList<WorkspacesTreeItemViewModel> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        try
        {
            Dictionary<string, WorkspacesTreeItemViewModel> itemsByQueryPath = new(StringComparer.OrdinalIgnoreCase);
            List<string> whereQueryPaths = [];
            foreach (WorkspacesTreeItemViewModel item in items)
            {
                string queryPath = item.IsDirectory
                    ? System.IO.Path.Combine(item.LocalPath, "...")
                    : item.LocalPath;

                itemsByQueryPath[queryPath] = item;
                whereQueryPaths.Add(queryPath);
            }

            IReadOnlyList<WhereRecord> whereRecords = _perforceService.WhereAsync(whereQueryPaths).GetAwaiter().GetResult();
            List<string> depotFiles = [];
            Dictionary<string, WorkspacesTreeItemViewModel> fileItemsByDepotPath = new(StringComparer.OrdinalIgnoreCase);

            foreach (WhereRecord whereRecord in whereRecords)
            {
                if (whereRecord.Unmap || string.IsNullOrWhiteSpace(whereRecord.DepotFile))
                {
                    continue;
                }

                if (!itemsByQueryPath.TryGetValue(whereRecord.Path, out WorkspacesTreeItemViewModel? item))
                {
                    continue;
                }

                item.DepotPath = NormalizeDepotPath(whereRecord.DepotFile, item.IsDirectory);
                if (item.IsDirectory || string.IsNullOrWhiteSpace(item.DepotPath))
                {
                    continue;
                }

                depotFiles.Add(item.DepotPath);
                fileItemsByDepotPath[item.DepotPath] = item;
            }

            if (depotFiles.Count == 0)
            {
                return;
            }

            IReadOnlyList<FStatRecord> fstatRecords = _perforceService.FstatAsync(depotFiles).GetAwaiter().GetResult();
            IReadOnlyList<FStatRecord> unresolvedRecords = _perforceService.GetUnresolvedFilesAsync(depotFiles).GetAwaiter().GetResult();
            HashSet<string> unresolvedDepotFiles = unresolvedRecords
                .Where(record => !string.IsNullOrWhiteSpace(record.DepotFile))
                .Select(record => record.DepotFile)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (FStatRecord fstatRecord in fstatRecords)
            {
                if (!fileItemsByDepotPath.TryGetValue(fstatRecord.DepotFile, out WorkspacesTreeItemViewModel? item))
                {
                    continue;
                }

                item.IsCheckedOut = !string.IsNullOrWhiteSpace(fstatRecord.Action);
                item.IsOutOfDate = fstatRecord.HaveRev > 0 && fstatRecord.HaveRev < fstatRecord.HeadRev;
                item.IsNeedsResolve = unresolvedDepotFiles.Contains(fstatRecord.DepotFile) || !string.IsNullOrWhiteSpace(fstatRecord.Unresolved);
            }
        }
        catch
        {
            // Keep workspace browsing functional even if Perforce metadata lookup fails.
        }
    }

    private static string NormalizeDepotPath(string depotPath, bool isDirectory)
    {
        if (!isDirectory)
        {
            return depotPath;
        }

        if (depotPath.EndsWith("/...", StringComparison.Ordinal))
        {
            return depotPath[..^4];
        }

        return depotPath.TrimEnd('/');
    }

    public static Comparison<WorkspacesTreeItemViewModel?> SortAscending<T>(Func<WorkspacesTreeItemViewModel, T> selector)
    {
        return (x, y) =>
        {
            if (x is null && y is null) return 0;
            if (x is null) return -1;
            if (y is null) return 1;
            if (x.IsDirectory == y.IsDirectory) return Comparer<T>.Default.Compare(selector(x), selector(y));
            if (x.IsDirectory) return -1;
            return 1;
        };
    }

    public static Comparison<WorkspacesTreeItemViewModel?> SortDescending<T>(Func<WorkspacesTreeItemViewModel, T> selector)
    {
        return (x, y) =>
        {
            if (x is null && y is null) return 0;
            if (x is null) return 1;
            if (y is null) return -1;
            if (x.IsDirectory == y.IsDirectory) return Comparer<T>.Default.Compare(selector(y), selector(x));
            if (x.IsDirectory) return -1;
            return 1;
        };
    }
}
