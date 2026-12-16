using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using B4U.Tests.Stubs;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using ReactiveUI;
using System.Reactive.Threading.Tasks;

namespace B4U.Tests;

/// <summary>
/// Tests for <see cref="PathBarViewModel"/> routing and synchronization behavior.
/// This is a high-risk surface because it is global, changes navigation mode, and
/// updates shared app state consumed by the Nav tool and other views.
/// </summary>
public sealed class PathBarViewModelTests : IDisposable
{
    private readonly string _tempRoot;

    public PathBarViewModelTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "B4U.Tests.PathBar", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    [AvaloniaFact]
    public void Constructor_InitializesFromCurrentDepotPath()
    {
        var appState = new AppState
        {
            CurrentDepotPath = "//depot/main"
        };

        var viewModel = CreateViewModel(appState, CreateNavTool(appState));

        Assert.Equal("//depot/main", viewModel.PathText);
    }

    [AvaloniaFact]
    public async Task PathText_DepotPath_UpdatesDepotModeAndAppState()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        bool navShown = false;
        var viewModel = CreateViewModel(appState, navTool, _ => navShown = true);
        viewModel.FstatOverride = depotPath => Task.FromResult<IReadOnlyList<FStatRecord>>(
        [
            new FStatRecord { DepotFile = depotPath }
        ]);
        viewModel.DirsOverride = _ => Task.FromResult<IReadOnlyList<FStatRecord>>([]);

        viewModel.PathText = "//depot/main/project/file.txt";
        await Task.Delay(100);

        Assert.Equal("/", appState.CurrentDepotPath);

        await viewModel.CommitPathInputCommand.Execute().ToTask();
        await WaitForAsync(() => appState.CurrentDepotPath == "//depot/main/project/file.txt");

        Assert.Equal(NavViewMode.Depot, navTool.SelectedNavMode);
        Assert.Equal("//depot/main/project/file.txt", appState.CurrentDepotPath);
        Assert.Equal("//depot/main/project/file.txt", appState.ActiveFileRecord?.DepotFile);
        Assert.True(navShown);
    }

    [AvaloniaFact]
    public async Task PathText_DepotPath_NavigatesOnceWithoutExternalRetriggerOrExistenceCheck()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);

        int navigateCount = 0;
        string? navigatedPath = null;
        bool? verifyExists = null;
        navTool.NavigateToPathOverride = (path, shouldVerifyExists) =>
        {
            navigateCount++;
            navigatedPath = path;
            verifyExists = shouldVerifyExists;
            return Task.CompletedTask;
        };

        viewModel.FstatOverride = depotPath => Task.FromResult<IReadOnlyList<FStatRecord>>(
        [
            new FStatRecord { DepotFile = depotPath }
        ]);
        viewModel.DirsOverride = _ => Task.FromResult<IReadOnlyList<FStatRecord>>([]);

        viewModel.PathText = "//depot/main/project/file.txt";
        await viewModel.CommitPathInputCommand.Execute().ToTask();

        Assert.Equal(1, navigateCount);
        Assert.Equal("//depot/main/project/file.txt", navigatedPath);
        Assert.False(verifyExists);
    }

    [AvaloniaFact]
    public async Task CommitPathInput_DepotRoot_PreservesRootPath()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);
        string? navigatedPath = null;
        navTool.NavigateToPathOverride = (path, _) =>
        {
            navigatedPath = path;
            return Task.CompletedTask;
        };
        viewModel.FstatOverride = _ => Task.FromResult<IReadOnlyList<FStatRecord>>([]);
        viewModel.DirsOverride = _ => Task.FromResult<IReadOnlyList<FStatRecord>>([]);
        viewModel.PathText = "/";

        await viewModel.CommitPathInputCommand.Execute().ToTask();

        Assert.Equal("/", navigatedPath);
    }

    [AvaloniaFact]
    public async Task PathText_LocalWorkspaceFile_UpdatesWorkspaceModeAndLocalPath()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        navTool.WorkspaceRoot = _tempRoot;
        bool navShown = false;

        string filePath = Path.Combine(_tempRoot, "Folder", "file.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        await File.WriteAllTextAsync(filePath, "test");

        var viewModel = CreateViewModel(appState, navTool, _ => navShown = true);
        viewModel.FstatOverride = depotPath => Task.FromResult<IReadOnlyList<FStatRecord>>(
        [
            new FStatRecord { DepotFile = depotPath }
        ]);

        viewModel.PathText = filePath;
        await Task.Delay(100);

        Assert.Equal(string.Empty, appState.CurrentLocalPath);

        await viewModel.CommitPathInputCommand.Execute().ToTask();
        await WaitForAsync(() => appState.CurrentLocalPath == filePath);

        Assert.Equal(NavViewMode.Workspace, navTool.SelectedNavMode);
        Assert.Equal(filePath, appState.CurrentLocalPath);
        Assert.True(navShown);
    }

    [AvaloniaFact]
    public async Task PathText_DepotDirectory_PublishesDirectoryAsActiveFileRecord()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);
        viewModel.FstatOverride = _ => Task.FromResult<IReadOnlyList<FStatRecord>>([]);
        viewModel.DirsOverride = _ => Task.FromResult<IReadOnlyList<FStatRecord>>(
        [
            new FStatRecord { Dir = "//depot/main/folder" }
        ]);

        viewModel.PathText = "//depot/main/folder";
        await viewModel.CommitPathInputCommand.Execute().ToTask();

        await WaitForAsync(() => appState.ActiveFileRecord?.IsDirectory == true);
        Assert.Equal("//depot/main/folder", appState.ActiveFileRecord?.Dir);
    }

    [AvaloniaFact]
    public async Task PathText_LocalPathOutsideWorkspaceRoot_DoesNotChangeState()
    {
        var appState = new AppState
        {
            CurrentDepotPath = "//depot/original"
        };
        var navTool = CreateNavTool(appState);
        navTool.WorkspaceRoot = _tempRoot;

        string outsideRoot = Path.Combine(Path.GetTempPath(), "B4U.Tests.PathBar.Outside", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outsideRoot);

        try
        {
            var viewModel = CreateViewModel(appState, navTool);
            viewModel.PathText = outsideRoot;
            await viewModel.CommitPathInputCommand.Execute().ToTask();

            Assert.Equal("//depot/original", appState.CurrentDepotPath);
            Assert.Equal(string.Empty, appState.CurrentLocalPath);
            Assert.Equal(NavViewMode.Depot, navTool.SelectedNavMode);
        }
        finally
        {
            if (Directory.Exists(outsideRoot))
            {
                Directory.Delete(outsideRoot, recursive: true);
            }
        }
    }

    [AvaloniaFact]
    public async Task CurrentDepotPath_WhenInDepotMode_UpdatesPathText()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);

        appState.CurrentDepotPath = "//depot/updated/path";
        await WaitForAsync(() => viewModel.PathText == "//depot/updated/path");

        Assert.Equal("//depot/updated/path", viewModel.PathText);
    }

    [AvaloniaFact]
    public async Task CurrentLocalPath_WhenInWorkspaceMode_UpdatesPathText()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        navTool.SelectedNavMode = NavViewMode.Workspace;
        var viewModel = CreateViewModel(appState, navTool);

        string filePath = Path.Combine(_tempRoot, "Workspace", "mapped.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        await File.WriteAllTextAsync(filePath, "mapped");

        appState.CurrentLocalPath = filePath;
        await WaitForAsync(() => viewModel.PathText == filePath);

        Assert.Equal(filePath, viewModel.PathText);
    }

    [AvaloniaFact]
    public async Task FocusPathBarCommand_RaisesFocusInteraction()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);

        bool invoked = false;
        viewModel.FocusPathBarInteraction.RegisterHandler(context =>
        {
            invoked = context.Input;
            context.SetOutput(true);
        });

        await viewModel.FocusPathBarCommand.Execute().ToTask();

        Assert.True(invoked);
    }

    [AvaloniaFact]
    public async Task PathText_DepotRootPrefix_LoadsDepotSuggestions()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);
        viewModel.DepotsOverride = () => Task.FromResult<IReadOnlyList<DepotRecord>>(
        [
            new DepotRecord { Name = "hopper" },
            new DepotRecord { Name = "tools" }
        ]);

        viewModel.PathText = "//ho";

        await WaitForAsync(() => viewModel.PathSuggestions.Count > 0);

        Assert.Equal(["//hopper"], viewModel.PathSuggestions);
    }

    [AvaloniaFact]
    public async Task PathText_DepotChildPrefix_LoadsImmediateChildSuggestions()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);
        string? queriedPath = null;
        viewModel.PathSuggestionFstatOverride = path =>
        {
            queriedPath = path;
            return Task.FromResult<IReadOnlyList<FStatRecord>>(
            [
                new FStatRecord { Dir = "//hopper/main/Hopper/Tools/Cadet" },
                new FStatRecord { DepotFile = "//hopper/main/Hopper/Tools/Cad.txt" },
                new FStatRecord { Dir = "//hopper/main/Hopper/Tools/Build" }
            ]);
        };

        viewModel.PathText = "//hopper/main/Hopper/Tools/Cad";

        await WaitForAsync(() => viewModel.PathSuggestions.Count == 2);

        Assert.Equal("//hopper/main/Hopper/Tools/*", queriedPath);
        Assert.Equal(
        [
            "//hopper/main/Hopper/Tools/Cadet",
            "//hopper/main/Hopper/Tools/Cad.txt"
        ], viewModel.PathSuggestions);
    }

    [AvaloniaFact]
    public async Task PathText_LocalPathPrefix_LoadsImmediateChildSuggestions()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);

        string directoryPath = Path.Combine(_tempRoot, "Cadet");
        string filePath = Path.Combine(_tempRoot, "Cad.txt");
        string nonMatchPath = Path.Combine(_tempRoot, "Build");
        Directory.CreateDirectory(directoryPath);
        Directory.CreateDirectory(nonMatchPath);
        await File.WriteAllTextAsync(filePath, "test");

        viewModel.PathText = Path.Combine(_tempRoot, "Cad");

        await WaitForAsync(() => viewModel.PathSuggestions.Count == 2);

        Assert.Equal([directoryPath, filePath], viewModel.PathSuggestions);
    }

    [AvaloniaFact]
    public async Task ShowAllPathSuggestions_DepotDirectory_LoadsEveryImmediateChildAndOpensPopup()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);
        string? queriedPath = null;
        int queryCount = 0;
        viewModel.PathSuggestionFstatOverride = path =>
        {
            queriedPath = path;
            queryCount++;
            return Task.FromResult<IReadOnlyList<FStatRecord>>(
            [
                new FStatRecord { DepotFile = "//hopper/main/Zebra.txt" },
                new FStatRecord { Dir = "//hopper/main/Build" },
                new FStatRecord { DepotFile = "//hopper/main/Alpha.txt" }
            ]);
        };
        viewModel.PathText = "//hopper/main";

        await viewModel.ShowAllPathSuggestionsCommand.Execute().ToTask();
        await Task.Delay(200);

        Assert.Equal("//hopper/main/*", queriedPath);
        Assert.Equal(1, queryCount);
        Assert.Equal(
        [
            "//hopper/main/Build",
            "//hopper/main/Alpha.txt",
            "//hopper/main/Zebra.txt"
        ], viewModel.PathSuggestions);
        Assert.True(viewModel.IsPathSuggestionPopupOpen);
        Assert.False(viewModel.IsPathTextCompletionEnabled);

        viewModel.IsPathSuggestionPopupOpen = false;

        Assert.True(viewModel.IsPathTextCompletionEnabled);
    }

    [AvaloniaFact]
    public async Task ShowAllPathSuggestions_LocalDirectory_LoadsEveryImmediateChildAndOpensPopup()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);
        string directoryPath = Path.Combine(_tempRoot, "Build");
        string filePath = Path.Combine(_tempRoot, "Alpha.txt");
        Directory.CreateDirectory(directoryPath);
        await File.WriteAllTextAsync(filePath, "test");
        viewModel.PathText = _tempRoot;

        await viewModel.ShowAllPathSuggestionsCommand.Execute().ToTask();

        Assert.Equal([directoryPath, filePath], viewModel.PathSuggestions);
        Assert.True(viewModel.IsPathSuggestionPopupOpen);
        Assert.False(viewModel.IsPathTextCompletionEnabled);
    }

    [AvaloniaFact]
    public async Task ShowAllPathSuggestions_NoMatches_KeepsPopupClosed()
    {
        var appState = new AppState();
        var navTool = CreateNavTool(appState);
        var viewModel = CreateViewModel(appState, navTool);
        viewModel.PathSuggestionFstatOverride =
            _ => Task.FromResult<IReadOnlyList<FStatRecord>>([]);
        viewModel.DepotsOverride =
            () => Task.FromResult<IReadOnlyList<DepotRecord>>([]);
        viewModel.PathText = "//missing";

        await viewModel.ShowAllPathSuggestionsCommand.Execute().ToTask();

        Assert.Empty(viewModel.PathSuggestions);
        Assert.False(viewModel.IsPathSuggestionPopupOpen);
        Assert.True(viewModel.IsPathTextCompletionEnabled);
    }

    private static PathBarViewModel CreateViewModel(
        AppState appState,
        NavToolViewModel navTool,
        Action<ToolViewModelBase>? showTool = null)
    {
        var viewModel = new PathBarViewModel(
            Serilog.Log.Logger,
            new StubPerforceService(),
            appState,
            new B4U.Configuration.UserSettings(string.Empty),
            navTool,
            () => throw new InvalidOperationException("DockFactory should not be used in this test."),
            new StubDepotPathSuggestionService());
        viewModel.ShowToolOverride = showTool;
        return viewModel;
    }

    private static NavToolViewModel CreateNavTool(AppState appState)
    {
        return new NavToolViewModel(
            Serilog.Log.Logger,
            new StubPerforceService(),
            new StubNotificationService(),
            appState);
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
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
    }
}
