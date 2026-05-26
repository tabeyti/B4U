using B4U.Configuration;
using B4U.Perforce;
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

    private static LabelWorkflowService CreateService(RecordingPerforceService svc, FakeDialogService dialog)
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
            new NullNotificationService(),
            manager);
    }

    private sealed class RecordingPerforceService : PerforceService
    {
        public RecordingPerforceService() : base(new LoggerConfiguration().CreateLogger())
        {
        }

        public string? LastRunRawCommand { get; private set; }
        public IReadOnlyList<string> LastRunRawArgs { get; private set; } = [];

        public override Task<string?> RunAsync(string command, params string[] args)
        {
            if (command == "labels")
            {
                return Task.FromResult<string?>("""{"label":"rel-A","owner":"alice","description":"release","access":1,"update":2}""");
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
            return Task.FromResult<string?>("ok");
        }
    }

    private sealed class FakeDialogService : IDialogService
    {
        public Queue<TagWithLabelDialogResult?> TagResults { get; set; } = new();

        public Task<TagWithLabelDialogResult?> ShowTagWithLabelDialogAsync(TagWithLabelDialogRequest request) =>
            Task.FromResult(TagResults.Count > 0 ? TagResults.Dequeue() : null);

        public Task ShowModalAsync<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public Task<TResult?> ShowModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, DialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public void Show<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public Task ShowOverlayModalAsync<TView, TViewModel>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public Task<TResult?> ShowOverlayModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public void ShowOverlay<TView, TViewModel>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null) where TView : Avalonia.Controls.UserControl, new() where TViewModel : class => throw new NotSupportedException();
        public Task<bool> ShowConfirmationAsync(string message, string title = "Confirm", MessageBoxIcon icon = MessageBoxIcon.None) => Task.FromResult(false);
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
        public Task<LabelEditorDialogResult?> ShowCreateLabelEditorDialogAsync(string currentUser) => throw new NotSupportedException();
        public Task<LabelEditorDialogResult?> ShowEditLabelEditorDialogAsync(LabelSpecRecord spec, string currentUser) => throw new NotSupportedException();
        public Task<LabelEditorDialogResult?> ShowCloneLabelEditorDialogAsync(LabelSpecRecord sourceSpec, string currentUser) => throw new NotSupportedException();
        public Task<B4U.Configuration.HistoryToolSettings?> ShowHistoryToolSettingsDialogAsync(B4U.Configuration.HistoryToolSettings currentSettings) => throw new NotSupportedException();
        public Task<CreateReviewDialogResult?> ShowCreateReviewDialogAsync(string changeId, string description, string workspace) => throw new NotSupportedException();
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
}
