using B4U.Configuration;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Native;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Workflows;
using B4U.State;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels;
using ReactiveUI;
using Serilog;
using System.Collections.Generic;
using System.IO;
using Ursa.Controls;

namespace B4U.Tests;

public sealed class LabelWorkflowServiceTests
{
    [Fact]
    public async Task TagWithLabelAsync_PendingWorkspaceMode_UsesLabelsync()
    {
        var svc = new RecordingPerforceService();
        var dialog = new FakeDialogService
        {
            TagResults = new Queue<TagWithLabelDialogResult?>([
                new TagWithLabelDialogResult
                {
                    IsConfirmed = true,
                    Action = TagWithLabelDialogAction.Apply,
                    LabelName = "rel-A",
                    Operation = LabelTagOperationKind.TagWorkspaceRevisions
                }
            ])
        };
        var workflow = CreateService(svc, dialog);

        bool result = await workflow.TagWithLabelAsync(new LabelTagSource
        {
            SourceDescription = "Pending opened files",
            FileSpecs = ["//depot/main/a.txt"],
            AllowedOperations = [LabelTagOperationKind.TagWorkspaceRevisions, LabelTagOperationKind.TagHeadRevisions],
            DefaultOperation = LabelTagOperationKind.TagWorkspaceRevisions
        });

        Assert.True(result);
        Assert.Equal("labelsync", svc.LastRunRawCommand);
        Assert.Contains("-l", svc.LastRunRawArgs);
        Assert.Contains("rel-A", svc.LastRunRawArgs);
    }

    [Fact]
    public async Task TagWithLabelAsync_ExactRevision_UsesTag()
    {
        var svc = new RecordingPerforceService();
        var dialog = new FakeDialogService
        {
            TagResults = new Queue<TagWithLabelDialogResult?>([
                new TagWithLabelDialogResult
                {
                    IsConfirmed = true,
                    Action = TagWithLabelDialogAction.Apply,
                    LabelName = "rel-A",
                    Operation = LabelTagOperationKind.TagExactRevisions
                }
            ])
        };
        var workflow = CreateService(svc, dialog);

        bool result = await workflow.TagWithLabelAsync(new LabelTagSource
        {
            SourceDescription = "History file revision",
            FileSpecs = ["//depot/main/a.txt#3"],
            AllowedOperations = [LabelTagOperationKind.TagExactRevisions],
            DefaultOperation = LabelTagOperationKind.TagExactRevisions
        });

        Assert.True(result);
        Assert.Equal("tag", svc.LastRunRawCommand);
        Assert.Contains("//depot/main/a.txt#3", svc.LastRunRawArgs);
    }

    [Fact]
    public async Task TagWithLabelAsync_AutomaticLabelPreview_ShowsValidationMessage()
    {
        var svc = new RecordingPerforceService
        {
            LabelsOutput = """{"label":"bacon","owner":"alice","description":"release","access":1,"update":2,"revision":"@1234"}"""
        };
        var dialog = new FakeDialogService
        {
            TagResults = new Queue<TagWithLabelDialogResult?>([
                new TagWithLabelDialogResult
                {
                    IsConfirmed = true,
                    Action = TagWithLabelDialogAction.Preview,
                    LabelName = "bacon",
                    Operation = LabelTagOperationKind.TagHeadRevisions
                },
                null
            ])
        };
        var notifications = new RecordingNotificationService();
        var workflow = CreateService(svc, dialog, notifications: notifications);

        bool result = await workflow.TagWithLabelAsync(new LabelTagSource
        {
            SourceDescription = "Navigator selection",
            FileSpecs = ["//depot/main/a.txt"],
            AllowedOperations = [LabelTagOperationKind.TagHeadRevisions],
            DefaultOperation = LabelTagOperationKind.TagHeadRevisions
        });

        Assert.False(result);
        Assert.Contains("automatic", notifications.LastWarning ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Null(svc.LastRunRawCommand);
    }

    [Fact]
    public async Task TagWithLabelAsync_CommandThrows_NotifiesAndReturnsFalse()
    {
        var svc = new RecordingPerforceService { ThrowOnRunRaw = true };
        var dialog = new FakeDialogService
        {
            TagResults = new Queue<TagWithLabelDialogResult?>([
                new TagWithLabelDialogResult
                {
                    IsConfirmed = true,
                    Action = TagWithLabelDialogAction.Apply,
                    LabelName = "rel-A",
                    Operation = LabelTagOperationKind.TagHeadRevisions
                }
            ])
        };
        var notifications = new RecordingNotificationService();
        var workflow = CreateService(svc, dialog, notifications: notifications);

        bool result = await workflow.TagWithLabelAsync(new LabelTagSource
        {
            SourceDescription = "Navigator selection",
            FileSpecs = ["//depot/main/a.txt"],
            AllowedOperations = [LabelTagOperationKind.TagHeadRevisions],
            DefaultOperation = LabelTagOperationKind.TagHeadRevisions
        });

        Assert.False(result);
        Assert.Contains("Revision field", notifications.LastWarning ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SyncToLabelAsync_PathScoped_UsesGetRevisionFlow()
    {
        var svc = new RecordingPerforceService();
        var dialog = new FakeDialogService();
        var sync = new RecordingSyncWorkflowService();
        var workflow = CreateService(svc, dialog, sync);

        bool result = await workflow.SyncToLabelAsync("rel-A", ["//depot/main/a.txt"]);

        Assert.True(result);
        Assert.Single(sync.LastGetRevisionPaths);
        Assert.Equal("//depot/main/a.txt", sync.LastGetRevisionPaths[0]);
        Assert.Equal("rel-A", sync.LastGetRevisionHistoryChangeId);
    }

    [Fact]
    public async Task SyncToLabelAsync_WorkspaceRecreate_RequiresExplicitConfirmation()
    {
        var svc = new RecordingPerforceService();
        var dialog = new FakeDialogService
        {
            ConfirmationResults = new Queue<bool>([false, true])
        };
        var sync = new RecordingSyncWorkflowService();
        var workflow = CreateService(svc, dialog, sync);

        bool first = await workflow.SyncToLabelAsync("rel-A", []);
        bool second = await workflow.SyncToLabelAsync("rel-A", []);

        Assert.False(first);
        Assert.True(second);
        Assert.Equal("@rel-A", Assert.Single(sync.LastSyncToRevisionPaths));
    }

    private static LabelWorkflowService CreateService(
        RecordingPerforceService svc,
        FakeDialogService dialog,
        ISyncWorkflowService? syncWorkflowService = null,
        INotificationService? notifications = null)
    {
        var settings = new UserSettings(Path.Combine(Path.GetTempPath(), $"b4u-test-{Guid.NewGuid():N}.json"));
        var manager = new ConnectionManager(
            new LoggerConfiguration().CreateLogger(),
            new AppState(),
            svc,
            settings)
        {
            ActiveConnection = new ConnectionInfo("test", "ssl:1666", "alice", "ws", null)
        };

        return new LabelWorkflowService(
            new LoggerConfiguration().CreateLogger(),
            svc,
            dialog,
            notifications ?? new NullNotificationService(),
            manager,
            syncWorkflowService ?? new NoOpSyncWorkflowService(),
            new NoOpToolNavigationService(),
            new NoOpDiffCoordinatorService());
    }

    private sealed class RecordingPerforceService : PerforceService
    {
        public RecordingPerforceService() : base(new LoggerConfiguration().CreateLogger())
        {
        }

        public string? LastRunRawCommand { get; private set; }
        public IReadOnlyList<string> LastRunRawArgs { get; private set; } = [];
        public bool ThrowOnRunRaw { get; set; }
        public string LabelsOutput { get; set; } = """{"label":"rel-A","owner":"alice","description":"release","access":1,"update":2}""";

        public override Task<string?> RunAsync(string command, params string[] args)
        {
            if (command == "labels")
            {
                return Task.FromResult<string?>(LabelsOutput);
            }

            if (command == "info")
            {
                return Task.FromResult<string?>("""{"userName":"alice","clientName":"ws"}""");
            }

            return Task.FromResult<string?>(null);
        }

        public override Task<string?> RunRawAsync(string command, params string[] args)
        {
            LastRunRawCommand = command;
            LastRunRawArgs = args.ToArray();
            if (ThrowOnRunRaw)
            {
                throw new PerforceException("Label 'bacon' has a Revision field and must remain empty.");
            }
            return Task.FromResult<string?>("ok");
        }
    }

    private sealed class FakeDialogService : IDialogService
    {
        public Queue<TagWithLabelDialogResult?> TagResults { get; set; } = new();
        public Queue<bool> ConfirmationResults { get; set; } = new();

        public Task<TagWithLabelDialogResult?> ShowTagWithLabelDialogAsync(TagWithLabelDialogRequest request) =>
            Task.FromResult(TagResults.Count > 0 ? TagResults.Dequeue() : null);

        public Task ShowModalAsync<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public Task<TResult?> ShowModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, DialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public void Show<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public Task ShowOverlayModalAsync<TView, TViewModel>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public Task<TResult?> ShowOverlayModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public void ShowOverlay<TView, TViewModel>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public Task<bool> ShowConfirmationAsync(string message, string title = "Confirm", MessageBoxIcon icon = MessageBoxIcon.None) =>
            Task.FromResult(ConfirmationResults.Count > 0 ? ConfirmationResults.Dequeue() : false);
        public Task ShowMessageAsync(string message, string title = "Information") => throw new NotSupportedException();
        public Task<string?> ShowInputAsync(string prompt, string title = "Input", string? defaultValue = null) => throw new NotSupportedException();
        public Task<ChangeGroupDialogResult?> ShowCreateChangeGroupDialogAsync(Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null) => throw new NotSupportedException();
        public Task<ChangeGroupDialogResult?> ShowEditChangeGroupDialogAsync(string groupId, string groupName, string description, string borderColor, Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null) => throw new NotSupportedException();
        public Task<bool> ShowSettingsDialogAsync() => throw new NotSupportedException();
        public Task ShowConnectionManagerDialogAsync() => throw new NotSupportedException();
        public Task<LayoutEditorDialogResult?> ShowCreateLayoutDialogAsync(Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null) => throw new NotSupportedException();
        public Task<LayoutEditorDialogResult?> ShowEditLayoutDialogAsync(B4U.Models.LayoutDefinition layout, Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null) => throw new NotSupportedException();
        public Task<bool> ShowWorkspaceDetailsDialogAsync(WorkspaceSpecRecord workspaceSpec) => throw new NotSupportedException();
        public Task<WorkspaceEditorDialogResult?> ShowCreateWorkspaceDialogAsync(string defaultOwner, string defaultHost) => throw new NotSupportedException();
        public Task<WorkspaceEditorDialogResult?> ShowEditWorkspaceDialogAsync(WorkspaceSpecRecord workspaceSpec) => throw new NotSupportedException();
        public Task<StreamSpecRecord?> ShowStreamSpecDialogAsync(StreamSpecRecord spec, StreamSpecDialogMode mode) => throw new NotSupportedException();
        public Task<LabelEditorDialogResult?> ShowCreateLabelEditorDialogAsync(string currentUser) => throw new NotSupportedException();
        public Task<LabelEditorDialogResult?> ShowEditLabelEditorDialogAsync(LabelSpecRecord spec, string currentUser) => throw new NotSupportedException();
        public Task<LabelEditorDialogResult?> ShowCloneLabelEditorDialogAsync(LabelSpecRecord sourceSpec, string currentUser) => throw new NotSupportedException();
        public Task<B4U.Configuration.HistoryToolSettings?> ShowHistoryToolSettingsDialogAsync(B4U.Configuration.HistoryToolSettings currentSettings) => throw new NotSupportedException();
        public Task<CreateReviewDialogResult?> ShowCreateReviewDialogAsync(string changeId, string description, string workspace) => throw new NotSupportedException();
        public Task<ApproveReviewDialogResult?> ShowApproveReviewDialogAsync(int reviewId) => throw new NotSupportedException();
        public Task<SubmitConfirmationDialogResult?> ShowSubmitConfirmationDialogAsync(SubmitConfirmationRequest request) => throw new NotSupportedException();
        public Task<bool> ShowExternalToolsDialogAsync() => throw new NotSupportedException();
        public Task<GetRevisionDialogResult?> ShowGetRevisionDialogAsync(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null) => throw new NotSupportedException();
        public Task<ReconcileDialogResult?> ShowReconcileDialogAsync(IReadOnlyList<string> localPaths, string? preferredChangeId = null) => throw new NotSupportedException();
        public Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(ChangeRecord sourceChange, string? preferredChangeId = null) => throw new NotSupportedException();
        public Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(B4U.ViewModels.Tools.FileHistoryRowViewModel sourceFile, string? preferredChangeId = null) => throw new NotSupportedException();
        public Task<PendingChangelistPickerResult?> ShowPendingChangelistPickerAsync(PendingChangelistPickerRequest request) => throw new NotSupportedException();
        public Task ShowProgressQueueDialogAsync(B4U.ViewModels.ProgressQueueViewModel progressQueueViewModel) => throw new NotSupportedException();
        public Task ShowIconEditorDialogAsync() => throw new NotSupportedException();
        public Task<B4U.Models.Onboarding.OnboardingCompletionResult?> ShowOnboardingDialogAsync(bool isStartup, int initialStepIndex = 0) => throw new NotSupportedException();
        public Task<string?> ShowOpenFileDialogAsync(string title, IReadOnlyList<string>? filters = null) => throw new NotSupportedException();
        public Task<string?> ShowOpenFolderDialogAsync(string title) => throw new NotSupportedException();
    }

    private sealed class NoOpSyncWorkflowService : ISyncWorkflowService
    {
        public Task<CommandResult> SyncToHeadAsync(IReadOnlyList<string> paths) => Task.FromResult(new CommandResult { Success = true });
        public Task<CommandResult> SyncOpenedFilesToHeadAsync(IReadOnlyList<string> paths) => Task.FromResult(new CommandResult { Success = true });
        public Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths) => Task.FromResult(new CommandResult { Success = true });
        public Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null) => Task.FromResult(new CommandResult { Success = true });
        public Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null) => Task.FromResult(new CommandResult { Success = true });
        public Task<CommandResult> SyncToRevisionAsync(IReadOnlyList<string> paths, string? revision = null, B4U.Perforce.Models.SyncOptions? options = null) => Task.FromResult(new CommandResult { Success = true });
        public Task ShowGetRevisionDialogAsync(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null) => Task.CompletedTask;
    }

    private sealed class RecordingSyncWorkflowService : ISyncWorkflowService
    {
        public IReadOnlyList<string> LastGetRevisionPaths { get; private set; } = [];
        public string? LastGetRevisionHistoryChangeId { get; private set; }
        public IReadOnlyList<string> LastSyncToRevisionPaths { get; private set; } = [];

        public Task<CommandResult> SyncToHeadAsync(IReadOnlyList<string> paths) => Task.FromResult(new CommandResult { Success = true });
        public Task<CommandResult> SyncOpenedFilesToHeadAsync(IReadOnlyList<string> paths) => Task.FromResult(new CommandResult { Success = true });
        public Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths) => Task.FromResult(new CommandResult { Success = true });
        public Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null) => Task.FromResult(new CommandResult { Success = true });
        public Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null) => Task.FromResult(new CommandResult { Success = true });

        public Task<CommandResult> SyncToRevisionAsync(IReadOnlyList<string> paths, string? revision = null, B4U.Perforce.Models.SyncOptions? options = null)
        {
            LastSyncToRevisionPaths = paths;
            return Task.FromResult(new CommandResult { Success = true });
        }

        public Task ShowGetRevisionDialogAsync(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null)
        {
            LastGetRevisionPaths = paths;
            LastGetRevisionHistoryChangeId = historyChangeId;
            return Task.CompletedTask;
        }
    }

    private sealed class NoOpToolNavigationService : IToolNavigationService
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

    private sealed class NoOpDiffCoordinatorService : IDiffCoordinatorService
    {
        public Task ShowDiffRequestAsync(DiffRequest request, bool usePreviewTab = false) => Task.CompletedTask;
        public Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowDiffAsync(B4U.Perforce.Models.FileDiff diff, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowWorkspaceDiffAgainstSpecAsync(string depotSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public void InvalidateDiffsForFiles(IReadOnlyList<string> depotFiles) { }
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

    private sealed class RecordingNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public string? LastWarning { get; private set; }
        public Interaction<Avalonia.Controls.Notifications.Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null)
        {
            LastWarning = message;
            return Task.CompletedTask;
        }
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }
}
