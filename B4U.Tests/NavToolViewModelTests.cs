using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Reactive.Threading.Tasks;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using B4U.Tests.Stubs;
using Avalonia.Threading;
using B4U.ViewModels.Tools;
using ReactiveUI;

namespace B4U.Tests;

public sealed class NavToolViewModelTests : IDisposable
{
    private readonly string _tempRoot;

    public NavToolViewModelTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "B4U.Tests.Nav", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    [AvaloniaFact]
    public async Task BecomingVisible_InDepotMode_RefreshesAndRestoresSelectedDepotPath()
    {
        var appState = new AppState
        {
            CurrentDepotPath = "//depot/main/file.txt"
        };

        var viewModel = CreateViewModel(appState);
        int refreshCount = 0;
        string? restoredPath = null;
        viewModel.RefreshDepotTreeOverride = () =>
        {
            refreshCount++;
            return Task.CompletedTask;
        };
        viewModel.RestoreDepotSelectionOverride = path =>
        {
            restoredPath = path;
            return Task.CompletedTask;
        };

        viewModel.IsActive = true;
        await WaitForAsync(() => refreshCount == 1 && restoredPath != null);

        Assert.Equal("//depot/main/file.txt", restoredPath);
    }

    [AvaloniaFact]
    public async Task BecomingVisible_InWorkspaceMode_RefreshesAndRestoresSelectedLocalPath()
    {
        string filePath = Path.Combine(_tempRoot, "folder", "file.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        await File.WriteAllTextAsync(filePath, "nav");

        var appState = new AppState
        {
            CurrentLocalPath = filePath,
            UserInfo = new InfoRecord
            {
                ClientRoot = _tempRoot
            }
        };

        var viewModel = CreateViewModel(appState);
        viewModel.SelectedNavMode = NavViewMode.Workspace;

        int refreshCount = 0;
        string? restoredPath = null;
        viewModel.RefreshWorkspaceTreeOverride = () =>
        {
            refreshCount++;
            return Task.CompletedTask;
        };
        viewModel.RestoreWorkspaceSelectionOverride = path =>
        {
            restoredPath = path;
            return Task.CompletedTask;
        };

        viewModel.IsSelected = true;
        await WaitForAsync(() => refreshCount == 1 && restoredPath != null);

        Assert.Equal(filePath, restoredPath);
    }

    [AvaloniaFact]
    public async Task RefreshCommand_UsesCurrentModeRefreshPath()
    {
        var appState = new AppState
        {
            CurrentDepotPath = "//depot/main/file.txt"
        };

        var viewModel = CreateViewModel(appState);
        int refreshCount = 0;
        viewModel.RefreshDepotTreeOverride = () =>
        {
            refreshCount++;
            return Task.CompletedTask;
        };
        viewModel.RestoreDepotSelectionOverride = _ => Task.CompletedTask;

        await viewModel.RefreshCommand.Execute().ToTask();

        Assert.Equal(1, refreshCount);
    }

    [AvaloniaFact]
    public async Task RestrictToWorkspaceView_FiltersDepotRootsWithoutSwitchingToWorkspaceMode()
    {
        var viewModel = CreateViewModel(new AppState());
        viewModel.LoadDepotsOverride = () => Task.FromResult<IReadOnlyList<DepotRecord>>(
        [
            new DepotRecord { Name = "mapped", Type = "local" },
            new DepotRecord { Name = "unmapped", Type = "local" }
        ]);
        viewModel.LoadWorkspaceMappingsOverride = paths => Task.FromResult<IReadOnlyList<WhereRecord>>(
        [
            new WhereRecord
            {
                DepotFile = "//mapped/...",
                ClientFile = "//workspace/mapped/...",
                Path = Path.Combine("C:", "workspace", "mapped")
            }
        ]);

        viewModel.RestrictToWorkspaceView = true;
        await viewModel.RefreshCommand.Execute().ToTask();

        Assert.Equal(NavViewMode.Depot, viewModel.SelectedNavMode);
        NavTreeItemViewModel root = Assert.Single(viewModel.DepotRootItems);
        Assert.Equal("//mapped", root.Path);
    }

    [AvaloniaFact]
    public async Task DepotChildren_ExcludeDeletedFilesOnInitialLoadWhenShowDeletedIsFalse()
    {
        var root = new NavTreeItemViewModel(new FStatRecord
        {
            Dir = "//depot/main"
        }, new StubPerforceService())
        {
            ChildFilter = (_, child) => !string.Equals(child.FstatRecord?.HeadAction, "delete", StringComparison.OrdinalIgnoreCase),
            RefreshChildrenFstatOverride = _ => Task.FromResult<IReadOnlyList<FStatRecord>>(
            [
                new FStatRecord { DepotFile = "//depot/main/live.txt", HeadAction = "edit" },
                new FStatRecord { DepotFile = "//depot/main/deleted.txt", HeadAction = "delete" }
            ])
        };

        _ = root.Children;
        await root.EnsureChildrenLoadedAsync();

        NavTreeItemViewModel child = Assert.Single(root.Children);
        Assert.Equal("//depot/main/live.txt", child.Path);
    }

    [AvaloniaFact]
    public async Task RefreshFileStatusesAsync_StartsMultipleFstatRequestsInParallel()
    {
        var appState = new AppState();
        var viewModel = CreateViewModel(appState);

        string[] depotFiles =
        [
            "//depot/main/file1.txt",
            "//depot/main/file2.txt",
            "//depot/main/file3.txt"
        ];

        foreach (string depotFile in depotFiles)
        {
            viewModel.DepotRootItems.Add(new NavTreeItemViewModel(new FStatRecord
            {
                DepotFile = depotFile,
                HaveRev = 1,
                HeadRev = 1
            }, new StubPerforceService()));
        }

        int startedCount = 0;
        var releaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        viewModel.RefreshFileStatusFstatOverride = async depotFile =>
        {
            Interlocked.Increment(ref startedCount);
            await releaseGate.Task;
            return
            [
                new FStatRecord
                {
                    DepotFile = depotFile,
                    HaveRev = 1,
                    HeadRev = 2,
                    Action = "edit"
                }
            ];
        };

        Task refreshTask = viewModel.RefreshFileStatusesAsync(depotFiles);
        await WaitForAsync(() => Volatile.Read(ref startedCount) == depotFiles.Length);

        releaseGate.SetResult();
        await refreshTask;

        Assert.All(viewModel.DepotRootItems, item =>
        {
            Assert.True(item.IsOutOfDate);
            Assert.True(item.IsCheckedOut);
        });
    }

    [Fact]
    public async Task RefreshLoadedChildrenAsync_StartsExpandedChildDirectoryRefreshesInParallel()
    {
        var perforceService = new StubPerforceService();
        var root = new NavTreeItemViewModel(new FStatRecord
        {
            Dir = "//depot/main"
        }, perforceService)
        {
            IsExpanded = true
        };

        var childOne = CreateExpandedDirectory("//depot/main/one", perforceService);
        var childTwo = CreateExpandedDirectory("//depot/main/two", perforceService);
        var childThree = CreateExpandedDirectory("//depot/main/three", perforceService);

        int startedCount = 0;
        var releaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<string, Task<IReadOnlyList<FStatRecord>>> blockingRefresh = async path =>
        {
            Interlocked.Increment(ref startedCount);
            await releaseGate.Task;
            return [];
        };

        childOne.RefreshChildrenFstatOverride = blockingRefresh;
        childTwo.RefreshChildrenFstatOverride = blockingRefresh;
        childThree.RefreshChildrenFstatOverride = blockingRefresh;

        root.SetLoadedChildrenForTesting([childOne, childTwo, childThree]);
        root.RefreshChildrenFstatOverride = _ => Task.FromResult<IReadOnlyList<FStatRecord>>(
        [
            new FStatRecord { Dir = "//depot/main/one" },
            new FStatRecord { Dir = "//depot/main/two" },
            new FStatRecord { Dir = "//depot/main/three" }
        ]);

        Task refreshTask = root.RefreshLoadedChildrenAsync();
        await WaitForAsync(() => Volatile.Read(ref startedCount) == 3);

        releaseGate.SetResult();
        await refreshTask;
    }

    [AvaloniaFact]
    public async Task DepotChildren_ReturnsImmediatelyAndLoadsPerforceChildrenAsync()
    {
        var perforceService = new StubPerforceService();
        var root = new NavTreeItemViewModel(new FStatRecord
        {
            Dir = "//depot/main"
        }, perforceService);

        int startedCount = 0;
        var releaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        root.RefreshChildrenFstatOverride = async path =>
        {
            Assert.Equal("//depot/main/*", path);
            Interlocked.Increment(ref startedCount);
            await releaseGate.Task;
            return
            [
                new FStatRecord { DepotFile = "//depot/main/file.txt" }
            ];
        };

        ObservableCollection<NavTreeItemViewModel> children = root.Children;

        NavTreeItemViewModel placeholder = Assert.Single(children);
        Assert.True(placeholder.IsLoadingPlaceholder);
        Assert.Equal("Loading...", placeholder.Name);
        Assert.False(root.HasLoadedChildren);
        await WaitForAsync(() => Volatile.Read(ref startedCount) == 1);

        releaseGate.SetResult();
        await root.EnsureChildrenLoadedAsync();

        NavTreeItemViewModel child = Assert.Single(children);
        Assert.Equal("//depot/main/file.txt", child.Path);
        Assert.True(root.HasLoadedChildren);
    }

    [AvaloniaFact]
    public async Task WorkspaceChildren_LoadLocalFilesBeforePerforceMetadataCompletes()
    {
        string folderPath = Path.Combine(_tempRoot, "folder");
        string filePath = Path.Combine(_tempRoot, "file.txt");
        Directory.CreateDirectory(folderPath);
        await File.WriteAllTextAsync(filePath, "workspace");

        var perforceService = new BlockingMetadataPerforceService();
        var root = new WorkspacesTreeItemViewModel(_tempRoot, perforceService);

        ObservableCollection<WorkspacesTreeItemViewModel> children = root.Children;

        WorkspacesTreeItemViewModel placeholder = Assert.Single(children);
        Assert.True(placeholder.IsLoadingPlaceholder);
        Assert.Equal("Loading...", placeholder.Name);

        await WaitForAsync(() => children.Count == 2 && Volatile.Read(ref perforceService.WhereStartedCount) == 1);
        Assert.True(root.HasLoadedChildren);
        Assert.False(root.EnsureChildrenLoadedAsync().IsCompleted);

        perforceService.ReleaseMetadata();
        await root.EnsureChildrenLoadedAsync();

        Assert.Contains(children, child => child.LocalPath == folderPath);
        Assert.Contains(children, child => child.LocalPath == filePath);
    }

    private static NavToolViewModel CreateViewModel(AppState appState)
    {
        return new NavToolViewModel(
            Serilog.Log.Logger,
            new StubPerforceService(),
            new StubNotificationService(),
            appState)
        {
            DeferredDispatchPriority = DispatcherPriority.Default
        };
    }

    private static NavTreeItemViewModel CreateExpandedDirectory(string depotPath, StubPerforceService perforceService)
    {
        var item = new NavTreeItemViewModel(new FStatRecord
        {
            Dir = depotPath
        }, perforceService)
        {
            IsExpanded = true
        };
        item.SetLoadedChildrenForTesting([]);
        return item;
    }

    private static async Task WaitForAsync(Func<bool> condition, int timeoutMs = 1000, int pollMs = 25)
    {
        int elapsed = 0;
        while (!condition())
        {
            if (elapsed >= timeoutMs)
            {
                throw new TimeoutException("Condition was not met within the timeout.");
            }

            await Task.Delay(pollMs);
            elapsed += pollMs;
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private sealed class StubNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public Interaction<Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }

    private sealed class BlockingMetadataPerforceService : PerforceService
    {
        private readonly TaskCompletionSource _releaseMetadata = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public BlockingMetadataPerforceService()
            : base(Serilog.Log.Logger)
        {
        }

        public int WhereStartedCount;

        public void ReleaseMetadata() => _releaseMetadata.TrySetResult();

        public override async Task<IReadOnlyList<System.Text.Json.JsonElement>> RunRecordsAsync(string command, params string[] args)
        {
            if (string.Equals(command, "where", StringComparison.OrdinalIgnoreCase))
            {
                Interlocked.Increment(ref WhereStartedCount);
                await _releaseMetadata.Task;
            }

            return [];
        }
    }
}
