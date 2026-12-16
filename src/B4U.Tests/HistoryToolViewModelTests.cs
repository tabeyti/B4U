using System;
using System.Collections.Generic;
using System.Reactive.Threading.Tasks;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using B4U.Configuration;
using B4U.Models;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using Avalonia.Threading;
using B4U.Tests.Stubs;
using B4U.ViewModels.Tools;

namespace B4U.Tests;

public sealed class HistoryToolViewModelTests
{
    [AvaloniaFact]
    public async Task BecomingVisible_WithActiveFileRecord_RefreshesCurrentHistory()
    {
        var appState = new AppState
        {
            ActiveFileRecord = new FStatRecord
            {
                DepotFile = "//depot/main/file.txt"
            }
        };

        var viewModel = CreateViewModel(appState);
        int refreshCount = 0;
        viewModel.LoadHistoryOverride = _ =>
        {
            refreshCount++;
            return Task.CompletedTask;
        };

        viewModel.IsActive = true;
        await WaitForAsync(() => refreshCount == 1);
    }

    [AvaloniaFact]
    public async Task BecomingVisible_PrefersPendingRecord_AndClearsItAfterRefresh()
    {
        var appState = new AppState();
        var pendingRecord = new FStatRecord
        {
            DepotFile = "//depot/main/pending.txt"
        };

        var viewModel = CreateViewModel(appState);
        string? refreshedDepotFile = null;
        viewModel.LoadHistoryOverride = record =>
        {
            refreshedDepotFile = record.DepotFile;
            return Task.CompletedTask;
        };

        appState.ActiveFileRecord = pendingRecord;
        viewModel.IsActive = false;
        appState.ActiveFileRecord = null;
        viewModel.IsSelected = true;

        await WaitForAsync(() => refreshedDepotFile != null);
        Assert.Equal("//depot/main/pending.txt", refreshedDepotFile);

        viewModel.LoadHistoryOverride = _ => throw new InvalidOperationException("Should not refresh again without a current target.");
        viewModel.IsSelected = false;
        viewModel.IsSelected = true;
        await Task.Delay(100);
    }

    [AvaloniaFact]
    public async Task BecomingVisible_WithExternalChangelistResults_PrefersHistoryOwnedLoader()
    {
        var appState = new AppState
        {
            ActiveFileRecord = new FStatRecord
            {
                DepotFile = "//depot/main/file.txt"
            }
        };

        var viewModel = CreateViewModel(appState);
        int activeFileRefreshCount = 0;
        int externalRefreshCount = 0;
        viewModel.LoadHistoryOverride = _ =>
        {
            activeFileRefreshCount++;
            return Task.CompletedTask;
        };

        await viewModel.ShowChangelistResultsAsync(
            [new ChangeRecord { Change = "100" }],
            () =>
            {
                externalRefreshCount++;
                return Task.FromResult<IReadOnlyList<ChangeRecord>>(
                    [new ChangeRecord { Change = "200", User = "tester", Desc = "External" }]);
            });

        viewModel.IsActive = true;

        await WaitForAsync(() => externalRefreshCount == 1);
        Assert.Equal(0, activeFileRefreshCount);
        Assert.Single(viewModel.HistoryItems);
        Assert.Equal("200", viewModel.HistoryItems[0].Change);
    }

    [AvaloniaFact]
    public async Task OpenSubmittedChange_OpensTheInvokedHistoryRow()
    {
        var navigation = new StubToolNavigationService();
        var viewModel = CreateViewModel(new AppState(), navigation);
        var change = new ChangeRecord { Change = "1234", User = "alice", Desc = "Submitted change" };
        await viewModel.ShowChangelistResultsAsync([change]);

        await viewModel.OpenSubmittedChangeCommand.Execute(viewModel.HistoryItems[0]).ToTask();

        Assert.Same(change, navigation.LastOpenedChange);
        Assert.False(navigation.LastBindToSingleInstance);
    }

    [AvaloniaFact]
    public async Task OpenFileHistoryChange_OpensTheRowsSubmittedChange()
    {
        var navigation = new StubToolNavigationService();
        var viewModel = CreateViewModel(new AppState(), navigation);
        var row = new FileHistoryRowViewModel(
            "//depot/main/file.txt",
            revision: 3,
            change: 4321,
            unixTime: 0,
            user: "alice",
            action: "edit",
            description: "Submitted change");

        await viewModel.OpenFileHistoryChangeCommand.Execute(row).ToTask();

        Assert.Equal(4321, navigation.LastOpenedChangeId);
    }

    private static HistoryToolViewModel CreateViewModel(
        AppState appState,
        StubToolNavigationService? navigation = null)
    {
        return new HistoryToolViewModel(
            Serilog.Log.Logger,
            new StubPerforceService(),
            appState,
            new UserSettings(System.IO.Path.GetTempFileName()),
            null!,
            null!,
            navigation ?? new StubToolNavigationService(),
            new StubSyncWorkflowService(),
            new StubUndoWorkflowService(),
            new StubDiffCoordinatorService())
        {
            DeferredDispatchPriority = DispatcherPriority.Default
        };
    }

    private static async Task WaitForAsync(Func<bool> condition, int timeoutMs = 5000, int pollMs = 25)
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

    private sealed class StubToolNavigationService : IToolNavigationService
    {
        public ChangeRecord? LastOpenedChange { get; private set; }
        public long? LastOpenedChangeId { get; private set; }
        public bool LastBindToSingleInstance { get; private set; }

        public Task ShowInNavigatorAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInHistoryAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInRevisionGraphAsync(string depotFile) => Task.CompletedTask;
        public Task ShowUserInHistoryAsync(string user) => Task.CompletedTask;
        public Task ShowUserInWorkspacesAsync(string user) => Task.CompletedTask;
        public Task ShowUserInUsersAsync(string user) => Task.CompletedTask;
        public Task ShowWorkspaceDetailsAsync(string workspace) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(string changeNumber, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(ChangeRecord changeRecord, bool bindToSingleInstance = false)
        {
            LastOpenedChange = changeRecord;
            LastBindToSingleInstance = bindToSingleInstance;
            return Task.CompletedTask;
        }
        public Task OpenSubmittedChangeByIdAsync(long changeId)
        {
            LastOpenedChangeId = changeId;
            return Task.CompletedTask;
        }
        public Task ShowBlameAsync(B4U.Perforce.Models.BlameRequest request) => Task.CompletedTask;
        public Task ShowInSwarmAsync(string depotPath) => Task.CompletedTask;
        public Task OpenReviewAsync(int reviewId) => Task.CompletedTask;
    }

    private sealed class StubSyncWorkflowService : ISyncWorkflowService
    {
        public Task<CommandResult> SyncToHeadAsync(IReadOnlyList<string> paths) => Task.FromResult(new CommandResult());
        public Task<CommandResult> SyncOpenedFilesToHeadAsync(IReadOnlyList<string> paths) => Task.FromResult(new CommandResult());
        public Task<CommandResult> RemoveFromWorkspaceAsync(IReadOnlyList<string> depotPaths) => Task.FromResult(new CommandResult());
        public Task<CommandResult> SyncToRevisionAsync(IReadOnlyList<string> paths, string? revision = null, B4U.Perforce.Models.SyncOptions? options = null) => Task.FromResult(new CommandResult());
        public Task ShowGetRevisionDialogAsync(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null) => Task.CompletedTask;
    }

    private sealed class StubUndoWorkflowService : IUndoWorkflowService
    {
        public Task ShowChangeUndoDialogAsync(ChangeRecord sourceChange) => Task.CompletedTask;
        public Task ShowFileUndoDialogAsync(FileHistoryRowViewModel sourceFile) => Task.CompletedTask;
    }

    private sealed class StubDiffCoordinatorService : IDiffCoordinatorService
    {
        public Task ShowDiffRequestAsync(B4U.Models.DiffRequest request, bool usePreviewTab = false) => Task.CompletedTask;
        public Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowDiffAsync(FileDiff diff, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowWorkspaceDiffAgainstSpecAsync(string depotSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public void InvalidateDiffsForFiles(IReadOnlyList<string> depotFiles) { }
    }
}
