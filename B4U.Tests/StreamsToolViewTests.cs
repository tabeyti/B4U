using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Tools;
using B4U.State;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Tools.Streams;
using B4U.Views.Dialogs;
using B4U.Views.Tools.Streams;
using ReactiveUI;
using Serilog;

namespace B4U.Tests;

public sealed class StreamsToolViewTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void StreamsToolView_CreatesWithCompiledBindings()
    {
        StreamsToolViewModel vm = CreateStreamsToolViewModel();

        var view = new StreamsToolView
        {
            DataContext = vm
        };

        Assert.NotNull(view);
        Assert.Same(vm, view.DataContext);
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void StreamSpecDialogView_CreatesWithCompiledBindings()
    {
        var spec = new StreamSpecRecord
        {
            Stream = "//Ace/dev",
            Parent = "//Ace/main",
            Type = "development",
            Name = "Dev",
            Owner = "alice",
            Description = "Development stream",
            PathsText = "share ...",
            RawSpecText = "Stream: //Ace/dev"
        };
        var vm = new StreamSpecDialogViewModel(
            new LoggerConfiguration().CreateLogger(),
            new NullNotificationService(),
            spec,
            StreamSpecDialogMode.ReadOnly);

        var view = new StreamSpecDialogView
        {
            DataContext = vm
        };

        Assert.NotNull(view);
        Assert.Same(vm, view.DataContext);
    }

    private static StreamsToolViewModel CreateStreamsToolViewModel()
    {
        var logger = new LoggerConfiguration().CreateLogger();
        var settings = new UserSettings(Path.Combine(Path.GetTempPath(), $"b4u-streams-view-test-{Guid.NewGuid():N}.json"));
        var appState = new AppState();
        var manager = new ConnectionManager(logger, appState, new StubPerforceService(), settings)
        {
            ActiveConnection = new ConnectionInfo("Test", "ssl:1666", "alice", "ws", null)
        };

        return new StreamsToolViewModel(
            logger,
            new StubStreamService(),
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

    private sealed class StubStreamService : IStreamService
    {
        public Task<IReadOnlyList<StreamRecord>> GetStreamsAsync(
            StreamQuery query,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<StreamRecord>>([]);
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
            return Task.FromResult<IstatRecord?>(null);
        }

        public Task<string?> SwitchStreamAsync(StreamSwitchRequest request, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<string?>("switched");
        }
    }

    private sealed class StubPerforceService : PerforceService
    {
        public StubPerforceService() : base(new LoggerConfiguration().CreateLogger())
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
