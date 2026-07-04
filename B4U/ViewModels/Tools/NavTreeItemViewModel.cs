using B4U.Perforce.Records;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using ReactiveUI.SourceGenerators;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using B4U.Perforce;
using DynamicData;


namespace B4U.ViewModels.Tools;

public partial class NavTreeItemViewModel : TreeItemBase
{
    private const int MaxConcurrentExpandedChildRefreshes = 4;

    private ObservableCollection<NavTreeItemViewModel>? _children;
    private Task? _childrenLoadTask;
    public ObservableCollection<NavTreeItemViewModel> Children
    {
        get
        {
            EnsureChildrenLoading();
            return _children!;
        }
    }

    [Reactive] private bool _isDirectory = false;
    [Reactive] private DateTime _modTime;
    [Reactive] private bool _isCheckedOut = false;
    [Reactive] private bool _isOutOfDate = false;
    [Reactive] private bool _isStreamDepot = false;
    [Reactive] private bool _isLoadingPlaceholder = false;

    public FStatRecord? FstatRecord { get; private set; }
    public DepotRecord? DepotRecord { get; private set; }
    private readonly PerforceService _perforceService;
    internal Func<string, Task<IReadOnlyList<FStatRecord>>>? RefreshChildrenFstatOverride { get; set; }
    internal Func<NavTreeItemViewModel, NavTreeItemViewModel, bool>? ChildFilter { get; set; }

    public string Type => IsLoadingPlaceholder ? string.Empty : FstatRecord?.HeadType ?? DepotRecord?.Type ?? "unknown";
    public long Size => FstatRecord?.FileSize ?? 0;

    public NavTreeItemViewModel(FStatRecord record, PerforceService perforceService)
    {
        _perforceService = perforceService ?? throw new ArgumentNullException(nameof(perforceService));
        UpdateFrom(record ?? throw new ArgumentNullException(nameof(record)));
    }

    public NavTreeItemViewModel(DepotRecord record, PerforceService perforceService)
    {
        _perforceService = perforceService ?? throw new ArgumentNullException(nameof(perforceService));
        UpdateFrom(record ?? throw new ArgumentNullException(nameof(record)));
    }

    private NavTreeItemViewModel(string name, string path, PerforceService perforceService)
    {
        _perforceService = perforceService ?? throw new ArgumentNullException(nameof(perforceService));
        IsLoadingPlaceholder = true;
        Name = name;
        Path = path;
        HasChildren = false;
        HasLoadedChildren = true;
        IsDirectory = false;
        ModTime = DateTime.MinValue;
    }

    public Task EnsureChildrenLoadedAsync()
    {
        EnsureChildrenLoading();
        return _childrenLoadTask ?? Task.CompletedTask;
    }

    private void EnsureChildrenLoading()
    {
        if (_children != null)
        {
            return;
        }

        _children = [];
        if (!IsDirectory)
        {
            HasLoadedChildren = true;
            return;
        }

        _children.Add(CreateLoadingPlaceholder());
        _childrenLoadTask = LoadChildrenAsync();
    }

    private NavTreeItemViewModel CreateLoadingPlaceholder() => new("Loading...", $"{Path}/.b4u-loading", _perforceService);

    private async Task LoadChildrenAsync()
    {
        if (!IsDirectory)
        {
            HasLoadedChildren = true;
            return;
        }

        IReadOnlyList<FStatRecord> records = RefreshChildrenFstatOverride != null
            ? await RefreshChildrenFstatOverride($"{Path}/*").ConfigureAwait(false)
            : await _perforceService.FstatAsync($"{Path}/*").ConfigureAwait(false);

        NavTreeItemViewModel[] items = records
            .Select(r => new NavTreeItemViewModel(r, _perforceService)
            {
                IsStreamDepot = IsStreamDepot,
                ChildFilter = ChildFilter,
                RefreshChildrenFstatOverride = RefreshChildrenFstatOverride
            })
            .Where(child => ChildFilter?.Invoke(this, child) != false)
            .ToArray();

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            _children!.Clear();
            _children.AddRange(items);
            HasLoadedChildren = true;
        });
    }

    public void UpdateFrom(FStatRecord record)
    {
        IsLoadingPlaceholder = false;
        FstatRecord = record;
        DepotRecord = null;
        HasChildren = record.IsDirectory;
        IsDirectory = record.IsDirectory;
        Name = IsDirectory ? record.Dir.Split('/').Last() : record.DepotFile.Split('/').Last();
        Path = IsDirectory ? record.Dir : record.DepotFile;
        IsRoot = !Path.Substring(2).TrimEnd('/').Contains("/");
        ModTime = DateTimeOffset.FromUnixTimeSeconds(record.HeadTime).ToLocalTime().DateTime;
        IsCheckedOut = !string.IsNullOrEmpty(record.Action);
        IsOutOfDate = !record.IsDirectory && record.HaveRev > 0 && record.HaveRev < record.HeadRev;
    }

    public void UpdateFrom(DepotRecord record)
    {
        IsLoadingPlaceholder = false;
        DepotRecord = record;
        FstatRecord = null;
        HasChildren = true;
        IsDirectory = true;
        Name = record.Name;
        Path = $"//{record.Name}";
        IsRoot = true;
        ModTime = DateTime.MinValue;
        IsCheckedOut = false;
        IsOutOfDate = false;
        IsStreamDepot = string.Equals(record.Type, "stream", StringComparison.OrdinalIgnoreCase);
    }

    public async Task RefreshLoadedChildrenAsync()
    {
        if (!IsDirectory || _children == null)
        {
            return;
        }

        IReadOnlyList<FStatRecord> latestChildren = RefreshChildrenFstatOverride != null
            ? await RefreshChildrenFstatOverride($"{Path}/*")
            : await _perforceService.FstatAsync($"{Path}/*");
        ReconcileChildren(latestChildren);

        List<NavTreeItemViewModel> expandedChildren = _children
            .Where(child => child.IsDirectory && child.HasLoadedChildren && child.IsExpanded)
            .ToList();

        foreach (NavTreeItemViewModel[] batch in expandedChildren.Chunk(MaxConcurrentExpandedChildRefreshes))
        {
            await Task.WhenAll(batch.Select(child => child.RefreshLoadedChildrenAsync()));
        }
    }

    internal void SetLoadedChildrenForTesting(IReadOnlyList<NavTreeItemViewModel> children)
    {
        _children = new ObservableCollection<NavTreeItemViewModel>(children);
        _childrenLoadTask = Task.CompletedTask;
        HasLoadedChildren = true;
    }

    private void ReconcileChildren(IReadOnlyList<FStatRecord> records)
    {
        Dictionary<string, NavTreeItemViewModel> existingByPath = Children
            .Where(child => !string.IsNullOrWhiteSpace(child.Path))
            .ToDictionary(child => child.Path, StringComparer.OrdinalIgnoreCase);
        HashSet<string> incomingPaths = new(StringComparer.OrdinalIgnoreCase);

        int targetIndex = 0;
        for (int index = 0; index < records.Count; index++)
        {
            FStatRecord incoming = records[index];
            var incomingItem = new NavTreeItemViewModel(incoming, _perforceService)
            {
                IsStreamDepot = IsStreamDepot,
                ChildFilter = ChildFilter,
                RefreshChildrenFstatOverride = RefreshChildrenFstatOverride
            };
            if (ChildFilter?.Invoke(this, incomingItem) == false)
            {
                continue;
            }

            string path = incoming.IsDirectory ? incoming.Dir : incoming.DepotFile;
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            incomingPaths.Add(path);
            if (existingByPath.TryGetValue(path, out NavTreeItemViewModel? existing))
            {
                existing.UpdateFrom(incoming);
                int currentIndex = Children.IndexOf(existing);
                if (currentIndex >= 0 && currentIndex != targetIndex)
                {
                    Children.Move(currentIndex, targetIndex);
                }
            }
            else
            {
                Children.Insert(targetIndex, incomingItem);
            }

            targetIndex++;
        }

        for (int index = Children.Count - 1; index >= 0; index--)
        {
            if (!incomingPaths.Contains(Children[index].Path))
            {
                Children.RemoveAt(index);
            }
        }
    }

    public static Comparison<NavTreeItemViewModel?> SortAscending<T>(Func<NavTreeItemViewModel, T> selector)
    {
        return (x, y) =>
        {
            if (x is null && y is null) return 0;
            else if (x is null) return -1;
            else if (y is null) return 1;
            if (x.IsDirectory == y.IsDirectory) return Comparer<T>.Default.Compare(selector(x), selector(y));
            else if (x.IsDirectory) return -1;
            else return 1;
        };
    }

    public static Comparison<NavTreeItemViewModel?> SortDescending<T>(Func<NavTreeItemViewModel, T> selector)
    {
        return (x, y) =>
        {
            if (x is null && y is null) return 0;
            else if (x is null) return 1;
            else if (y is null) return -1;
            if (x.IsDirectory == y.IsDirectory) return Comparer<T>.Default.Compare(selector(y), selector(x));
            else if (x.IsDirectory) return -1;
            else return 1;
        };
    }
}

/// <summary>
/// Represents the navigation view mode for the depot/workspace tree.
/// </summary>
public enum NavViewMode
{
    /// <summary>
    /// Show the Perforce depot tree (server-side files).
    /// </summary>
    Depot,

    /// <summary>
    /// Show the local workspace tree (client-side files).
    /// </summary>
    Workspace
}

