using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Tools;
using B4U.State;
using B4U.ViewModels;
using B4U.ViewModels.Tools.Streams;
using ReactiveUI;
using Serilog;
using System.Reactive.Threading.Tasks;

namespace B4U.Tests;

public sealed class StreamsToolViewModelTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void BuildQuery_MapsFiltersToServerQuery()
    {
        StreamsToolViewModel vm = CreateViewModel(new FakeStreamService());

        vm.DepotFilter = "Ace";
        vm.OwnerFilter = "alice";
        vm.TypeFilter = "development";
        vm.ParentFilter = "//Ace/main";
        vm.ShowDeleted = true;
        vm.ShowUnloadedTaskStreams = true;
        vm.MaxResults = 25;

        StreamQuery query = vm.BuildQuery();

        Assert.Equal("//Ace/...", query.PathSpec);
        Assert.True(query.IncludeDeleted);
        Assert.True(query.IncludeUnloadedTaskStreams);
        Assert.Equal(25, query.MaxResults);
        Assert.Equal("Owner=alice & Type=development & Parent=//Ace/main", query.Filter);
        Assert.Equal("Stream,Parent,Type,Name,Owner,Options,Update,Access,ParentView", query.Fields);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task Refresh_LoadsListAndBuildsTree()
    {
        var service = new FakeStreamService
        {
            Streams =
            [
                new StreamRecord { Stream = "//Ace/main", Parent = "none", Type = "mainline", Name = "Main", Owner = "alice" },
                new StreamRecord { Stream = "//Ace/dev", Parent = "//Ace/main", Type = "development", Name = "Dev", Owner = "bob" },
                new StreamRecord { Stream = "//Ace/release", Parent = "//Ace/main", Type = "release", Name = "Release", Owner = "carol" }
            ]
        };
        StreamsToolViewModel vm = CreateViewModel(service);

        await vm.RefreshCommand.Execute().ToTask();

        Assert.Equal(3, vm.AllStreams.Count);
        Assert.Equal(3, vm.DisplayableStreams.Count);
        StreamTreeItemViewModel root = Assert.Single(vm.StreamRoots);
        Assert.Equal("//Ace/main", root.Stream);
        Assert.Equal(2, root.Children.Count);
        Assert.Contains(root.Children, child => child.Stream == "//Ace/dev");
        Assert.Contains(root.Children, child => child.Stream == "//Ace/release");
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task Refresh_AppliesClientTextFilter()
    {
        var service = new FakeStreamService
        {
            Streams =
            [
                new StreamRecord { Stream = "//Ace/main", Parent = "none", Type = "mainline", Name = "Main", Owner = "alice" },
                new StreamRecord { Stream = "//Ace/dev", Parent = "//Ace/main", Type = "development", Name = "Dev", Owner = "bob" }
            ]
        };
        StreamsToolViewModel vm = CreateViewModel(service);
        vm.TextFilter = "dev";

        await vm.RefreshCommand.Execute().ToTask();

        StreamRecord stream = Assert.Single(vm.DisplayableStreams);
        Assert.Equal("//Ace/dev", stream.Stream);
        Assert.Equal("//Ace/dev", Assert.Single(vm.StreamRoots).Stream);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task Selection_WritesActiveStreamToAppState()
    {
        var service = new FakeStreamService
        {
            Streams = [new StreamRecord { Stream = "//Ace/main", Parent = "none", Type = "mainline", Name = "Main", Owner = "alice" }]
        };
        AppState appState = new();
        StreamsToolViewModel vm = CreateViewModel(service, appState);

        await vm.RefreshCommand.Execute().ToTask();
        vm.ListSource.RowSelection?.Select(0);

        Assert.Equal("//Ace/main", appState.ActiveStreamPath);
        Assert.Equal("//Ace/main", appState.ActiveStreamRecord?.Stream);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task ShowInStreamGraph_BuildsMetroGraphWithoutAutoLoadingHints()
    {
        var service = new FakeStreamService
        {
            Streams =
            [
                new StreamRecord { Stream = "//Ace/main", Parent = "none", Type = "mainline", Name = "Main", Owner = "alice" },
                new StreamRecord { Stream = "//Ace/dev", Parent = "//Ace/main", Type = "development", Name = "Dev", Owner = "bob" },
                new StreamRecord { Stream = "//Ace/task", Parent = "//Ace/dev", Type = "task", Name = "Task", Owner = "bob" },
                new StreamRecord { Stream = "//Ace/release", Parent = "//Ace/main", Type = "release", Name = "Release", Owner = "carol" },
                new StreamRecord { Stream = "//Other/main", Parent = "none", Type = "mainline", Name = "Other", Owner = "alice" },
                new StreamRecord { Stream = "//Other/task", Parent = "//Other/main", Type = "task", Name = "Other Task", Owner = "alice" }
            ],
            Status = new IstatRecord
            {
                Stream = "//Ace/dev",
                Parent = "//Ace/main",
                FromParentMergeStatus = string.Empty,
                ToParentCopyStatus = string.Empty
            }
        };
        AppState appState = new();
        StreamsToolViewModel vm = CreateViewModel(service, appState);

        await vm.RefreshCommand.Execute().ToTask();
        await vm.ShowInStreamGraphCommand.Execute(service.Streams[1]).ToTask();

        Assert.True(vm.IsGraphMode);
        Assert.Equal(4, vm.GraphNodes.Count);
        Assert.Equal(3, vm.GraphEdges.Count);
        Assert.DoesNotContain(vm.GraphNodes, node => node.Path.StartsWith("//Other/", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("//Ace/dev", vm.SelectedGraphNode?.Path);
        Assert.Equal("//Ace/dev", appState.ActiveStreamPath);
        Assert.Null(service.LastStatusStream);
        Assert.Contains("//Ace/main", vm.SelectedStreamHintText);

        vm.SelectedGraphNode = vm.GraphNodes.Single(node => node.Path == "//Ace/task");

        Assert.Null(service.LastStatusStream);
        Assert.Equal(0.18d, vm.GraphEdges.Single(edge => edge.ParentNode.Path == "//Ace/main" && edge.ChildNode.Path == "//Ace/release").Opacity);
        Assert.Equal(1d, vm.GraphEdges.Single(edge => edge.ChildNode.Path == "//Ace/task").Opacity);
        Assert.True(vm.GraphNodes.Single(node => node.Path == "//Ace/task").IsSelected);
        Assert.False(vm.GraphNodes.Single(node => node.Path == "//Ace/main").IsSelected);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public async Task SelectingGraphNode_SyncsActiveStream()
    {
        var service = new FakeStreamService
        {
            Streams =
            [
                new StreamRecord { Stream = "//Ace/main", Parent = "none", Type = "mainline", Name = "Main", Owner = "alice" },
                new StreamRecord { Stream = "//Ace/dev", Parent = "//Ace/main", Type = "development", Name = "Dev", Owner = "bob" }
            ]
        };
        AppState appState = new();
        StreamsToolViewModel vm = CreateViewModel(service, appState);

        await vm.RefreshCommand.Execute().ToTask();
        vm.ViewMode = StreamsViewMode.Graph;
        vm.SelectedGraphNode = vm.GraphNodes.Single(node => node.Path == "//Ace/dev");

        Assert.Equal("//Ace/dev", vm.SelectedStream?.Stream);
        Assert.Equal("//Ace/dev", appState.ActiveStreamPath);
    }

    private static StreamsToolViewModel CreateViewModel(FakeStreamService streamService, AppState? appState = null)
    {
        var logger = new LoggerConfiguration().CreateLogger();
        var settings = new UserSettings(Path.Combine(Path.GetTempPath(), $"b4u-streams-test-{Guid.NewGuid():N}.json"));
        appState ??= new AppState();
        var manager = new ConnectionManager(logger, appState, new FakePerforceService(), settings)
        {
            ActiveConnection = new ConnectionInfo("Test", "ssl:1666", "alice", "ws", null)
        };

        return new StreamsToolViewModel(
            logger,
            streamService,
            new NullNotificationService(),
            null!,
            new NullClipboardService(),
            new StubStreamWorkspaceService(),
            new StreamGraphLayoutService(),
            new StubToolNavigationService(),
            manager,
            appState,
            settings);
    }

    private sealed class FakeStreamService : IStreamService
    {
        public IReadOnlyList<StreamRecord> Streams { get; set; } = [];
        public IstatRecord? Status { get; set; }
        public StreamQuery? LastQuery { get; private set; }
        public string? LastStatusStream { get; private set; }
        public StreamGraphHintScope? LastStatusScope { get; private set; }

        public Task<IReadOnlyList<StreamRecord>> GetStreamsAsync(
            StreamQuery query,
            CancellationToken cancellationToken = default)
        {
            LastQuery = query;
            return Task.FromResult(Streams);
        }

        public Task<StreamSpecRecord?> GetStreamSpecAsync(string stream, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<StreamSpecRecord?>(null);
        }

        public Task<SpecSaveResult> SaveStreamSpecAsync(StreamSpecRecord spec, bool force = false, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new SpecSaveResult { Success = true, Message = "ok" });
        }

        public Task<StreamCommandResult> CheckOutCurrentStreamSpecAsync(string? changeId = null, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new StreamCommandResult { Success = true, Message = "ok" });
        }

        public Task<IReadOnlyList<OpenedStreamSpecRecord>> GetOpenedStreamSpecsAsync(string? changeId = null, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<OpenedStreamSpecRecord>>([]);
        }

        public Task<IstatRecord?> GetIntegrationStatusAsync(string stream, StreamGraphHintScope scope, CancellationToken cancellationToken = default)
        {
            LastStatusStream = stream;
            LastStatusScope = scope;
            return Task.FromResult(Status);
        }

        public Task<string?> SwitchStreamAsync(StreamSwitchRequest request, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<string?>("switched");
        }
    }

    private sealed class FakePerforceService : PerforceService
    {
        public FakePerforceService() : base(new LoggerConfiguration().CreateLogger())
        {
        }
    }

    private sealed class NullNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public Interaction<Avalonia.Controls.Notifications.Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }

    private sealed class NullClipboardService : IClipboardService
    {
        public Task<bool> SetTextAsync(string text) => Task.FromResult(true);
    }

    private sealed class StubStreamWorkspaceService : IStreamWorkspaceService
    {
        public Task<bool> WorkInStreamAsync(StreamRecord stream, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> CreateWorkspaceForStreamAsync(StreamRecord stream, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private sealed class StubToolNavigationService : IToolNavigationService
    {
        public Task ShowInNavigatorAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInHistoryAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInRevisionGraphAsync(string depotFile) => Task.CompletedTask;
        public Task ShowUserInHistoryAsync(string user) => Task.CompletedTask;
        public Task ShowUserInWorkspacesAsync(string user) => Task.CompletedTask;
        public Task ShowUserInUsersAsync(string user) => Task.CompletedTask;
        public Task ShowWorkspaceDetailsAsync(string workspace) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(string changeNumber, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(ChangeRecord changeRecord, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeByIdAsync(long changeId) => Task.CompletedTask;
        public Task ShowBlameAsync(B4U.Perforce.Models.BlameRequest request) => Task.CompletedTask;
        public Task ShowInSwarmAsync(string depotPath) => Task.CompletedTask;
        public Task OpenReviewAsync(int reviewId) => Task.CompletedTask;
    }
}
