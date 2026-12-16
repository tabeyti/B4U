using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Reactive.Threading.Tasks;
using System.Threading;
using System.Threading.Tasks;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.State;
using B4U.ViewModels.Tools;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using Avalonia;
using B4U.Configuration;
using B4U.Services.Base;

namespace B4U.ViewModels;

/// <summary>
/// ViewModel for the dual-purpose path bar that accepts both depot and local paths.
/// Automatically detects path type and routes to the appropriate navigation mode.
/// </summary>
public partial class PathBarViewModel : ViewModelBase
{
    private const int MaxPathSuggestions = 50;
    private static readonly char[] LocalPathSeparators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly AppState _appState;
    private readonly NavToolViewModel _navToolViewModel;
    private readonly Func<DockFactory> _dockFactoryFactory;
    private readonly IDepotPathSuggestionService _depotPathSuggestionService;

    /// <summary>
    /// The current text displayed in the path bar.
    /// User edits are committed when Enter is pressed.
    /// </summary>
    [Reactive] private string _pathText = "/";

    /// <summary>
    /// Candidate full paths used by the path bar autocomplete popup and inline text completion.
    /// </summary>
    [Reactive] private IReadOnlyList<string> _pathSuggestions = Array.Empty<string>();

    /// <summary>
    /// Indicates whether the path suggestion popup is open.
    /// </summary>
    [Reactive] private bool _isPathSuggestionPopupOpen;

    /// <summary>
    /// Indicates whether typed path text should be completed inline.
    /// </summary>
    [Reactive] private bool _isPathTextCompletionEnabled = true;

    /// <summary>
    /// Indicates whether a path resolution is in progress.
    /// </summary>
    [Reactive] private bool _isResolving;

    private bool _suppressExternalUpdates;
    private string? _explicitSuggestionPath;
    private int _pathSuggestionVersion;

    // Test override hooks keep path-bar suggestion behavior unit-testable without a live Perforce server.
    internal Func<Task<IReadOnlyList<DepotRecord>>>? DepotsOverride { get; set; }

    // Test override hooks keep path-bar suggestion behavior unit-testable without a live Perforce server.
    internal Func<string, Task<IReadOnlyList<FStatRecord>>>? PathSuggestionFstatOverride { get; set; }

    // Test override hooks keep path-bar navigation behavior unit-testable without a live Perforce server.
    internal Func<string, Task<IReadOnlyList<FStatRecord>>>? FstatOverride { get; set; }

    // Test override hooks keep path-bar navigation behavior unit-testable without a live Perforce server.
    internal Func<IReadOnlyList<string>, Task<IReadOnlyList<FStatRecord>>>? DirsOverride { get; set; }

    public Interaction<bool, bool> FocusPathBarInteraction { get; } = new();
    public Action<ToolViewModelBase>? ShowToolOverride { get; set; }

    private readonly UserSettings _userSettings;

    public PathBarViewModel(
        ILogger logger,
        PerforceService perforceService,
        AppState appState,
        UserSettings userSettings,
        NavToolViewModel navToolViewModel,
        Func<DockFactory> dockFactoryFactory,
        IDepotPathSuggestionService depotPathSuggestionService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _appState = appState;
        _navToolViewModel = navToolViewModel;
        _userSettings = userSettings;
        _dockFactoryFactory = dockFactoryFactory;
        _depotPathSuggestionService = depotPathSuggestionService;

        // Initialize with current depot path
        PathText = _appState.CurrentDepotPath;

        // Subscribe to nav mode changes to update the path bar
        _navToolViewModel.WhenAnyValue(x => x.SelectedNavMode)
            .Skip(1)
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(async mode => await OnNavModeChangedAsync(mode));

        // Subscribe to external depot path changes (from tree selection)
        _appState.WhenAnyValue(x => x.CurrentDepotPath)
            .Skip(1)
            .Where(_ => !_suppressExternalUpdates && _navToolViewModel.SelectedNavMode == NavViewMode.Depot)
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(path => UpdatePathTextFromExternal(path));

        // Subscribe to external local path changes (from workspace tree selection)
        _appState.WhenAnyValue(x => x.CurrentLocalPath)
            .Skip(1)
            .Where(_ => !_suppressExternalUpdates && _navToolViewModel.SelectedNavMode == NavViewMode.Workspace)
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(path => UpdatePathTextFromExternal(path));

        this.WhenAnyValue(x => x.PathText)
            .Skip(1)
            .ThrottleOnScheduler(TimeSpan.FromMilliseconds(150), global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .DistinctUntilChanged()
            .Subscribe(path => _ = UpdatePathSuggestionsAsync(path));

        this.WhenAnyValue(x => x.IsPathSuggestionPopupOpen)
            .Skip(1)
            .Where(isOpen => !isOpen)
            .Subscribe(_ => EndExplicitSuggestionMode());
    }

    [ReactiveCommand]
    private void UpdateAppFontSize(bool increase)
    {
        if (Application.Current is App app)
        {
            if (_userSettings != null)
            {
                double newScale = increase
                    ? Math.Min(_userSettings.FontScale + 0.1, UserSettings.MaxFontScale)
                    : Math.Max(_userSettings.FontScale - 0.1, UserSettings.MinFontScale);

                _userSettings.FontScale = newScale;
                app.ApplyFontScale(newScale);
                _userSettings.Save();
            }
        }
    }

    /// <summary>
    /// Commits the current path bar text. Detects path type and routes appropriately.
    /// </summary>
    [ReactiveCommand]
    private async Task CommitPathInput()
    {
        string path = PathText.Trim();
        if (string.IsNullOrWhiteSpace(path))
            return;

        IsResolving = true;
        if (path is not "/" and not "//")
        {
            path = path.TrimEnd('/').TrimEnd('\\');
        }

        try
        {
            PathType pathType = DetectPathType(path);

            switch (pathType)
            {
                case PathType.Depot:
                    await HandleDepotPathInputAsync(path);
                    break;

                case PathType.Local:
                    await HandleLocalPathInputAsync(path);
                    break;

                case PathType.Unknown:
                    // Try to resolve via p4 where
                    await HandleUnknownPathInputAsync(path);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error processing path input: {Path}", path);
        }
        finally
        {
            IsResolving = false;
        }
    }

    /// <summary>
    /// Detects the type of path based on its format.
    /// </summary>
    private PathType DetectPathType(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return PathType.Unknown;

        // Depot paths start with //; B4U also uses / as the depot navigation root.
        if (path == "/" || path.StartsWith("//"))
            return PathType.Depot;

        // Windows absolute paths (C:\, D:\, etc.)
        if (path.Length >= 2 && char.IsLetter(path[0]) && path[1] == ':')
            return PathType.Local;

        // Unix absolute paths
        if (path.StartsWith("/") && !path.StartsWith("//"))
        {
            // Could be a depot path without the leading slash or a Unix path
            // Check if it looks like a Unix filesystem path
            if (Directory.Exists(path) || File.Exists(path))
                return PathType.Local;

            // Treat as depot path (user might have typed /depot/... instead of //depot/...)
            return PathType.Depot;
        }

        // UNC paths (\\server\share)
        if (path.StartsWith(@"\\"))
            return PathType.Local;

        return PathType.Unknown;
    }

    /// <summary>
    /// Handles depot path input - switches to depot mode and navigates.
    /// </summary>
    private async Task HandleDepotPathInputAsync(string depotPath)
    {
        _suppressExternalUpdates = true;
        try
        {
            ShowToolOverride?.Invoke(_navToolViewModel);
            TryShowNavTool();

            // Switch to depot mode if not already
            if (_navToolViewModel.SelectedNavMode != NavViewMode.Depot)
            {
                _navToolViewModel.SelectedNavMode = NavViewMode.Depot;
            }

            PathText = depotPath;
            using (_navToolViewModel.SuppressExternalDepotPathNavigation())
            {
                _appState.CurrentDepotPath = depotPath;
            }

            await _navToolViewModel.NavigateToPathAsync(depotPath, verifyExists: false);
            await PublishActiveDepotRecordAsync(depotPath);

            // Also try to resolve the local path for cross-reference
            await TryResolveAndCacheLocalPathAsync(depotPath);
        }
        finally
        {
            _suppressExternalUpdates = false;
        }
    }

    /// <summary>
    /// Handles local path input - switches to workspace mode and navigates.
    /// </summary>
    private async Task HandleLocalPathInputAsync(string localPath)
    {
        _suppressExternalUpdates = true;
        try
        {
            ShowToolOverride?.Invoke(_navToolViewModel);
            TryShowNavTool();

            // Normalize the path
            localPath = Path.GetFullPath(localPath);

            // Verify the path exists on the filesystem
            if (!File.Exists(localPath) && !Directory.Exists(localPath))
            {
                _logger.Warning("Local path does not exist: {Path}", localPath);
                return;
            }

            // Check if this path is under the workspace root
            string? workspaceRoot = _navToolViewModel.WorkspaceRoot;
            bool isUnderWorkspace = !string.IsNullOrEmpty(workspaceRoot) &&
                                    IsPathUnderRoot(localPath, workspaceRoot);

            if (!isUnderWorkspace)
            {
                _logger.Warning("Local path is not under workspace root: {Path}", localPath);
                return;
            }

            // Switch to workspace mode
            if (_navToolViewModel.SelectedNavMode != NavViewMode.Workspace)
            {
                _navToolViewModel.SelectedNavMode = NavViewMode.Workspace;
            }

            PathText = localPath;
            _appState.CurrentLocalPath = localPath;

            // Navigate in workspace tree (no p4 where needed - just filesystem navigation)
            await _navToolViewModel.NavigateToWorkspacePathAsync(localPath);

            // Only try to resolve depot path if this is NOT the workspace root
            // (p4 where fails on workspace root)
            if (!IsWorkspaceRoot(localPath, workspaceRoot))
            {
                await TryResolveAndCacheDepotPathAsync(localPath);

                if (!string.IsNullOrWhiteSpace(_appState.CurrentDepotPath) &&
                    _appState.CurrentDepotPath != "/")
                {
                    await PublishActiveDepotRecordAsync(_appState.CurrentDepotPath);
                }
            }
        }
        finally
        {
            _suppressExternalUpdates = false;
        }
    }

    /// <summary>
    /// Handles unknown path input - tries to resolve via p4 where.
    /// </summary>
    private async Task HandleUnknownPathInputAsync(string path)
    {
        try
        {
            var whereResult = await _perforceService.WhereAsync(path);
            if (whereResult != null && !whereResult.Unmap)
            {
                // Successfully resolved - determine which type it was
                if (!string.IsNullOrEmpty(whereResult.DepotFile))
                {
                    await HandleDepotPathInputAsync(whereResult.DepotFile);
                }
            }
            else
            {
                _logger.Debug("Could not resolve path via p4 where: {Path}", path);
            }
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Error resolving unknown path: {Path}", path);
        }
    }

    private async Task UpdatePathSuggestionsAsync(string path)
    {
        if (string.Equals(path, _explicitSuggestionPath, StringComparison.Ordinal))
        {
            return;
        }

        _explicitSuggestionPath = null;
        IsPathTextCompletionEnabled = true;
        int version = Interlocked.Increment(ref _pathSuggestionVersion);

        try
        {
            IReadOnlyList<string> suggestions = await GetPathSuggestionsAsync(path);
            if (version == Volatile.Read(ref _pathSuggestionVersion))
            {
                PathSuggestions = suggestions;
            }
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Could not update path suggestions for: {Path}", path);
            if (version == Volatile.Read(ref _pathSuggestionVersion))
            {
                PathSuggestions = Array.Empty<string>();
            }
        }
    }

    /// <summary>
    /// Loads every completion available at the current path and opens the suggestion popup.
    /// </summary>
    [ReactiveCommand]
    private async Task ShowAllPathSuggestions()
    {
        string path = PathText;
        _explicitSuggestionPath = path;
        IsPathTextCompletionEnabled = false;
        int version = Interlocked.Increment(ref _pathSuggestionVersion);

        try
        {
            IReadOnlyList<string> suggestions = await GetAllPathSuggestionsAsync(path);
            if (version != Volatile.Read(ref _pathSuggestionVersion))
            {
                return;
            }

            PathSuggestions = suggestions;
            IsPathSuggestionPopupOpen = suggestions.Count > 0;
            if (suggestions.Count == 0)
            {
                EndExplicitSuggestionMode();
            }
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Could not show all path suggestions for: {Path}", path);
            if (version == Volatile.Read(ref _pathSuggestionVersion))
            {
                PathSuggestions = Array.Empty<string>();
                IsPathSuggestionPopupOpen = false;
            }
        }
    }

    private void EndExplicitSuggestionMode()
    {
        _explicitSuggestionPath = null;
        IsPathTextCompletionEnabled = true;
    }

    private async Task<IReadOnlyList<string>> GetAllPathSuggestionsAsync(string path)
    {
        string trimmed = path.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            if (_navToolViewModel.SelectedNavMode == NavViewMode.Workspace
                && !string.IsNullOrWhiteSpace(_navToolViewModel.WorkspaceRoot))
            {
                return GetAllLocalPathSuggestions(_navToolViewModel.WorkspaceRoot);
            }

            return await GetDepotRootSuggestionsAsync(string.Empty);
        }

        if (trimmed.StartsWith("/", StringComparison.Ordinal))
        {
            return await GetAllDepotPathSuggestionsAsync(trimmed);
        }

        return DetectPathType(trimmed) == PathType.Local
            ? GetAllLocalPathSuggestions(trimmed)
            : Array.Empty<string>();
    }

    private async Task<IReadOnlyList<string>> GetPathSuggestionsAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return Array.Empty<string>();
        }

        string trimmed = path.Trim();
        if (trimmed.StartsWith("/", StringComparison.Ordinal))
        {
            return await GetDepotPathSuggestionsAsync(trimmed);
        }

        return DetectPathType(trimmed) == PathType.Local
            ? GetLocalPathSuggestions(trimmed)
            : Array.Empty<string>();
    }

    private async Task<IReadOnlyList<string>> GetDepotPathSuggestionsAsync(string path)
    {
        if (DepotsOverride is null && PathSuggestionFstatOverride is null)
        {
            return await _depotPathSuggestionService.GetSuggestionsAsync(path);
        }

        if (!path.StartsWith("/", StringComparison.Ordinal))
        {
            return Array.Empty<string>();
        }

        if (!path.StartsWith("//", StringComparison.Ordinal))
        {
            path = "/" + path.TrimStart('/');
        }

        if (ShouldSuggestDepotRoots(path))
        {
            string depotPrefix = path.Trim('/'); 
            return await GetDepotRootSuggestionsAsync(depotPrefix);
        }

        bool hasTrailingSeparator = path.EndsWith("/", StringComparison.Ordinal);
        string normalizedPath = hasTrailingSeparator ? path.TrimEnd('/') : path;
        int separatorIndex = normalizedPath.LastIndexOf('/');
        if (separatorIndex <= 1)
        {
            return Array.Empty<string>();
        }

        string parentPath = hasTrailingSeparator ? normalizedPath : normalizedPath[..separatorIndex];
        string namePrefix = hasTrailingSeparator ? string.Empty : normalizedPath[(separatorIndex + 1)..];

        IReadOnlyList<FStatRecord> records = PathSuggestionFstatOverride != null
            ? await PathSuggestionFstatOverride($"{parentPath}/*")
            : await _perforceService.FstatAsync($"{parentPath}/*");

        return BuildDepotChildSuggestions(records, namePrefix);
    }

    private async Task<IReadOnlyList<string>> GetAllDepotPathSuggestionsAsync(string path)
    {
        if (DepotsOverride is null && PathSuggestionFstatOverride is null)
        {
            return await _depotPathSuggestionService.GetChildrenAsync(path);
        }

        if (!path.StartsWith("//", StringComparison.Ordinal))
        {
            path = "/" + path.TrimStart('/');
        }

        if (path is "/" or "//")
        {
            return await GetDepotRootSuggestionsAsync(string.Empty);
        }

        string normalizedPath = path.TrimEnd('/');
        IReadOnlyList<FStatRecord> childRecords = await QueryPathSuggestionsAsync($"{normalizedPath}/*");
        IReadOnlyList<string> childSuggestions = BuildDepotChildSuggestions(childRecords, string.Empty);
        if (childSuggestions.Count > 0)
        {
            return childSuggestions;
        }

        int separatorIndex = normalizedPath.LastIndexOf('/');
        if (separatorIndex <= 1)
        {
            return await GetDepotRootSuggestionsAsync(string.Empty);
        }

        string parentPath = normalizedPath[..separatorIndex];
        IReadOnlyList<FStatRecord> siblingRecords = await QueryPathSuggestionsAsync($"{parentPath}/*");
        return BuildDepotChildSuggestions(siblingRecords, string.Empty);
    }

    private async Task<IReadOnlyList<DepotRecord>> GetDepotsAsync()
    {
        return DepotsOverride != null
            ? await DepotsOverride()
            : await _perforceService.DepotsAsync();
    }

    private async Task<IReadOnlyList<string>> GetDepotRootSuggestionsAsync(string namePrefix)
    {
        IReadOnlyList<DepotRecord> depots = await GetDepotsAsync();
        return depots
            .Where(depot => depot.Name.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase))
            .OrderBy(depot => depot.Name, StringComparer.OrdinalIgnoreCase)
            .Select(depot => $"//{depot.Name}")
            .Take(MaxPathSuggestions)
            .ToArray();
    }

    private async Task<IReadOnlyList<FStatRecord>> QueryPathSuggestionsAsync(string path)
    {
        return PathSuggestionFstatOverride != null
            ? await PathSuggestionFstatOverride(path)
            : await _perforceService.FstatAsync(path);
    }

    private static bool ShouldSuggestDepotRoots(string path)
    {
        if (path == "/" || path == "//")
        {
            return true;
        }

        string withoutPrefix = path[2..];
        return withoutPrefix.IndexOf('/') < 0;
    }

    private static IReadOnlyList<string> BuildDepotChildSuggestions(
        IReadOnlyList<FStatRecord> records,
        string namePrefix)
    {
        List<(string Path, bool IsDirectory)> matches = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (FStatRecord record in records)
        {
            bool isDirectory = record.IsDirectory;
            string candidatePath = isDirectory ? record.Dir : record.DepotFile;
            if (string.IsNullOrWhiteSpace(candidatePath) || !seen.Add(candidatePath))
            {
                continue;
            }

            string candidateName = candidatePath.Split('/').LastOrDefault() ?? candidatePath;
            if (candidateName.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add((candidatePath, isDirectory));
            }
        }

        matches.Sort((x, y) =>
        {
            if (x.IsDirectory != y.IsDirectory)
            {
                return x.IsDirectory ? -1 : 1;
            }

            return StringComparer.OrdinalIgnoreCase.Compare(x.Path, y.Path);
        });

        return matches
            .Select(match => match.Path)
            .Take(MaxPathSuggestions)
            .ToArray();
    }

    private static IReadOnlyList<string> GetLocalPathSuggestions(string path)
    {
        (string? ParentPath, string NamePrefix) parts = GetLocalSuggestionParts(path);
        return EnumerateLocalPathSuggestions(parts.ParentPath, parts.NamePrefix);
    }

    private static IReadOnlyList<string> GetAllLocalPathSuggestions(string path)
    {
        if (Directory.Exists(path))
        {
            return EnumerateLocalPathSuggestions(path, string.Empty);
        }

        (string? ParentPath, _) = GetLocalSuggestionParts(path);
        return EnumerateLocalPathSuggestions(ParentPath, string.Empty);
    }

    private static IReadOnlyList<string> EnumerateLocalPathSuggestions(string? parentPath, string namePrefix)
    {
        if (string.IsNullOrWhiteSpace(parentPath) || !Directory.Exists(parentPath))
        {
            return Array.Empty<string>();
        }

        try
        {
            List<(string Path, bool IsDirectory)> matches = [];
            foreach (string childPath in Directory.EnumerateFileSystemEntries(parentPath))
            {
                string childName = Path.GetFileName(childPath);
                if (childName.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add((childPath, Directory.Exists(childPath)));
                }
            }

            matches.Sort((x, y) =>
            {
                if (x.IsDirectory != y.IsDirectory)
                {
                    return x.IsDirectory ? -1 : 1;
                }

                return StringComparer.OrdinalIgnoreCase.Compare(x.Path, y.Path);
            });

            return matches
                .Select(match => match.Path)
                .Take(MaxPathSuggestions)
                .ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static (string? ParentPath, string NamePrefix) GetLocalSuggestionParts(string path)
    {
        if (path.Length == 2 && char.IsLetter(path[0]) && path[1] == ':')
        {
            return (path + Path.DirectorySeparatorChar, string.Empty);
        }

        bool hasTrailingSeparator = path.EndsWith(Path.DirectorySeparatorChar)
            || path.EndsWith(Path.AltDirectorySeparatorChar);
        if (hasTrailingSeparator)
        {
            string? root = Path.GetPathRoot(path);
            if (!string.IsNullOrEmpty(root)
                && path.TrimEnd(LocalPathSeparators).Equals(root.TrimEnd(LocalPathSeparators), StringComparison.OrdinalIgnoreCase))
            {
                return (root, string.Empty);
            }

            return (path.TrimEnd(LocalPathSeparators), string.Empty);
        }

        return (Path.GetDirectoryName(path), Path.GetFileName(path));
    }

    /// <summary>
    /// Tries to resolve a depot path to local path and cache it.
    /// </summary>
    private async Task TryResolveAndCacheLocalPathAsync(string depotPath)
    {
        try
        {
            var whereResult = await _perforceService.WhereAsync(depotPath);
            if (whereResult != null && !whereResult.Unmap && !string.IsNullOrEmpty(whereResult.Path))
            {
                _appState.CurrentLocalPath = whereResult.Path;
            }
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Could not resolve depot path to local: {Path}", depotPath);
        }
    }

    /// <summary>
    /// Tries to resolve a local path to depot path and cache it.
    /// Skips resolution for workspace root paths which fail with p4 where.
    /// </summary>
    private async Task TryResolveAndCacheDepotPathAsync(string localPath)
    {
        // Skip if this is the workspace root (p4 where fails on it as it's not in the client workspace)
        string? workspaceRoot = _navToolViewModel.WorkspaceRoot;
        if (!string.IsNullOrEmpty(workspaceRoot) && IsWorkspaceRoot(localPath, workspaceRoot))
        {
            _logger.Debug("Skipping p4 where for workspace root: {Path}", localPath);
            return;
        }

        try
        {
            var whereResult = await _perforceService.WhereAsync(localPath);
            if (whereResult != null && !whereResult.Unmap && !string.IsNullOrEmpty(whereResult.DepotFile))
            {
                _appState.CurrentDepotPath = whereResult.DepotFile;
            }
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Could not resolve local path to depot: {Path}", localPath);
        }
    }

    private async Task PublishActiveDepotRecordAsync(string depotPath)
    {
        if (string.IsNullOrWhiteSpace(depotPath) || depotPath == "/")
        {
            return;
        }

        try
        {
            var fstatRecords = FstatOverride != null
                ? await FstatOverride(depotPath)
                : await _perforceService.FstatAsync(depotPath);
            var exactRecord = fstatRecords.FirstOrDefault(record =>
                string.Equals(record.DepotFile, depotPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(record.Dir, depotPath, StringComparison.OrdinalIgnoreCase));

            if (exactRecord != null)
            {
                _appState.ActiveFileRecord = exactRecord;
                return;
            }

            IReadOnlyList<FStatRecord> matchingDirs = DirsOverride != null
                ? await DirsOverride([depotPath])
                : await _perforceService.DirsAsync([depotPath]);
            if (matchingDirs.Count > 0)
            {
                _appState.ActiveFileRecord = new FStatRecord
                {
                    Dir = depotPath
                };
                return;
            }

            _appState.ActiveFileRecord = new FStatRecord
            {
                DepotFile = depotPath
            };
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Could not publish active depot record for path bar navigation: {Path}", depotPath);
        }
    }

    /// <summary>
    /// Handles nav mode changes - updates the path bar to show the appropriate path type.
    /// </summary>
    private async Task OnNavModeChangedAsync(NavViewMode newMode)
    {
        if (_suppressExternalUpdates)
        {
            return;
        }

        _suppressExternalUpdates = true;
        try
        {
            string? workspaceRoot = _navToolViewModel.WorkspaceRoot;

            if (newMode == NavViewMode.Depot)
            {
                // Switching to depot mode - show depot path
                string currentLocalPath = _appState.CurrentLocalPath;
                if (!string.IsNullOrEmpty(currentLocalPath))
                {
                    // Skip p4 where for workspace root - just use existing depot path
                    if (!string.IsNullOrEmpty(workspaceRoot) && IsWorkspaceRoot(currentLocalPath, workspaceRoot))
                    {
                        PathText = _appState.CurrentDepotPath;
                    }
                    else
                    {
                        // Try to convert current local path to depot path
                        try
                        {
                            var whereResult = await _perforceService.WhereAsync(currentLocalPath);
                            if (whereResult != null && !whereResult.Unmap && !string.IsNullOrEmpty(whereResult.DepotFile))
                            {
                                PathText = whereResult.DepotFile;
                                _appState.CurrentDepotPath = whereResult.DepotFile;
                            }
                            else
                            {
                                PathText = _appState.CurrentDepotPath;
                            }
                        }
                        catch
                        {
                            // p4 where failed, fall back to existing depot path
                            PathText = _appState.CurrentDepotPath;
                        }
                    }
                }
                else
                {
                    PathText = _appState.CurrentDepotPath;
                }
            }
            else if (newMode == NavViewMode.Workspace)
            {
                // Switching to workspace mode - show local path
                string currentDepotPath = _appState.CurrentDepotPath;
                if (!string.IsNullOrEmpty(currentDepotPath) && currentDepotPath != "/")
                {
                    // Try to convert current depot path to local path
                    try
                    {
                        var whereResult = await _perforceService.WhereAsync(currentDepotPath);
                        if (whereResult != null && !whereResult.Unmap && !string.IsNullOrEmpty(whereResult.Path))
                        {
                            PathText = whereResult.Path;
                            _appState.CurrentLocalPath = whereResult.Path;
                        }
                        else
                        {
                            // Fall back to local path or workspace root
                            PathText = !string.IsNullOrEmpty(_appState.CurrentLocalPath)
                                ? _appState.CurrentLocalPath
                                : workspaceRoot ?? string.Empty;
                        }
                    }
                    catch
                    {
                        // p4 where failed, fall back to local path or workspace root
                        PathText = !string.IsNullOrEmpty(_appState.CurrentLocalPath)
                            ? _appState.CurrentLocalPath
                            : workspaceRoot ?? string.Empty;
                    }
                }
                else
                {
                    // No depot path, show local path or workspace root
                    PathText = !string.IsNullOrEmpty(_appState.CurrentLocalPath)
                        ? _appState.CurrentLocalPath
                        : workspaceRoot ?? string.Empty;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Error updating path bar on mode change");
        }
        finally
        {
            _suppressExternalUpdates = false;
        }
    }

    /// <summary>
    /// Updates the path text from an external source (tree selection).
    /// </summary>
    private void UpdatePathTextFromExternal(string path)
    {
        if (!string.IsNullOrEmpty(path))
        {
            _suppressExternalUpdates = true;
            PathText = path;
            _suppressExternalUpdates = false;
        }
    }

    /// <summary>
    /// Checks if a path is under a root directory.
    /// </summary>
    private static bool IsPathUnderRoot(string path, string root)
    {
        string normalizedPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return normalizedPath.Equals(normalizedRoot, StringComparison.OrdinalIgnoreCase) ||
               normalizedPath.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks if a path is exactly the workspace root.
    /// </summary>
    private static bool IsWorkspaceRoot(string path, string? workspaceRoot)
    {
        if (string.IsNullOrEmpty(workspaceRoot))
            return false;

        string normalizedPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string normalizedRoot = Path.GetFullPath(workspaceRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return normalizedPath.Equals(normalizedRoot, StringComparison.OrdinalIgnoreCase);
    }

    private void TryShowNavTool()
    {
        try
        {
            _dockFactoryFactory().ShowTool(_navToolViewModel);
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "Could not activate Navigator tool from PathBar.");
        }
    }

    [ReactiveCommand]
    private async Task FocusPathBar()
    {
        await FocusPathBarInteraction.Handle(true).ToTask();
    }
}

/// <summary>
/// Represents the detected type of a path.
/// </summary>
public enum PathType
{
    Unknown,
    Depot,
    Local
}
