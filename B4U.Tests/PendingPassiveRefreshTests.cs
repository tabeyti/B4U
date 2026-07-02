using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Headless.XUnit;
using Avalonia.Controls.Notifications;
using B4U.Configuration;
using B4U.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.Tests.Stubs;
using B4U.ViewModels.Tools.Pending;
using ReactiveUI;

namespace B4U.Tests;

public class PendingPassiveRefreshTests
{
    [AvaloniaFact]
    public void OpenedFilesGrid_Update_PreservesExistingInstanceAndSelection()
    {
        RunOnUiThread(() =>
        {
            var viewModel = new OpenedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService());
            PendingFileViewModel original = CreateOpenedFile("//depot/main/a.txt", "edit");
            viewModel.Update([original, CreateOpenedFile("//depot/main/b.txt", "add")]);
            viewModel.SelectedFile = original;

            viewModel.Update([CreateOpenedFile("//depot/main/a.txt", "integrate"), CreateOpenedFile("//depot/main/c.txt", "edit")]);

            PendingFileViewModel updated = Assert.Single(viewModel.AllFiles, file => file.DepotFile == "//depot/main/a.txt");
            Assert.Same(original, updated);
            Assert.Equal("integrate", updated.Action);
            Assert.Same(updated, viewModel.SelectedFile);
            Assert.DoesNotContain(viewModel.AllFiles, file => file.DepotFile == "//depot/main/b.txt");
        });
    }

    [AvaloniaFact]
    public void OpenedFilesGrid_Update_PreservesMultipleSelectionForRemainingFiles()
    {
        RunOnUiThread(() =>
        {
            var viewModel = new OpenedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService());
            viewModel.Update(
            [
                CreateOpenedFile("//depot/main/a.txt", "edit"),
                CreateOpenedFile("//depot/main/b.txt", "edit"),
                CreateOpenedFile("//depot/main/c.txt", "edit")
            ]);

            viewModel.FilesSource.RowSelection!.Select(0);
            viewModel.FilesSource.RowSelection!.Select(1);

            viewModel.Update(
            [
                CreateOpenedFile("//depot/main/a.txt", "integrate"),
                CreateOpenedFile("//depot/main/b.txt", "move/add"),
                CreateOpenedFile("//depot/main/d.txt", "edit")
            ]);

            Assert.Equal(2, viewModel.SelectedFiles.Count);
            Assert.Contains(viewModel.SelectedFiles, file => file.DepotFile == "//depot/main/a.txt");
            Assert.Contains(viewModel.SelectedFiles, file => file.DepotFile == "//depot/main/b.txt");
            Assert.True(viewModel.IsMultipleSelected);
            Assert.Equal(2, viewModel.FilesSource.RowSelection!.SelectedItems.Count);
        });
    }

    [AvaloniaFact]
    public void ShelvedFilesGrid_Update_UsesStableKeyIncludingRevision()
    {
        RunOnUiThread(() =>
        {
            var viewModel = new ShelvedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService());
            PendingFileViewModel original = CreateShelvedFile("//depot/main/a.txt", "3");
            viewModel.Update([original]);
            viewModel.SelectedFile = original;

            viewModel.Update([CreateShelvedFile("//depot/main/a.txt", "3"), CreateShelvedFile("//depot/main/a.txt", "4")]);

            Assert.Equal(2, viewModel.AllFiles.Count);
            Assert.Same(original, Assert.Single(viewModel.AllFiles, file => file.Rev == "3"));
            Assert.Same(original, viewModel.SelectedFile);
        });
    }

    [AvaloniaFact]
    public void ShelvedFilesGrid_Update_PreservesMultipleSelectionByRevisionKey()
    {
        RunOnUiThread(() =>
        {
            var viewModel = new ShelvedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService());
            viewModel.Update(
            [
                CreateShelvedFile("//depot/main/a.txt", "3"),
                CreateShelvedFile("//depot/main/a.txt", "4"),
                CreateShelvedFile("//depot/main/b.txt", "1")
            ]);

            viewModel.FilesSource.RowSelection!.Select(0);
            viewModel.FilesSource.RowSelection!.Select(1);

            viewModel.Update(
            [
                CreateShelvedFile("//depot/main/a.txt", "3"),
                CreateShelvedFile("//depot/main/a.txt", "4"),
                CreateShelvedFile("//depot/main/c.txt", "1")
            ]);

            Assert.Equal(2, viewModel.SelectedFiles.Count);
            Assert.Contains(viewModel.SelectedFiles, file => file.DepotFile == "//depot/main/a.txt" && file.Rev == "3");
            Assert.Contains(viewModel.SelectedFiles, file => file.DepotFile == "//depot/main/a.txt" && file.Rev == "4");
            Assert.True(viewModel.IsMultipleSelected);
            Assert.Equal(2, viewModel.FilesSource.RowSelection!.SelectedItems.Count);
        });
    }

    [AvaloniaFact]
    public async Task ShelvedFilesGrid_DeleteSelectedShelvedFiles_DeletesMultipleSelectedDepotFiles()
    {
        TestableShelvedFilesGridViewModel viewModel = null!;
        RunOnUiThread(() =>
        {
            viewModel = new TestableShelvedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService());
            viewModel.Update(
            [
                CreateShelvedFile("//depot/main/a.txt", "3"),
                CreateShelvedFile("//depot/main/b.txt", "4"),
                CreateShelvedFile("//depot/main/c.txt", "1")
            ]);

            viewModel.FilesSource.RowSelection!.Select(0);
            viewModel.FilesSource.RowSelection!.Select(1);
        });

        await viewModel.DeleteSelectedShelvedFiles();

        Assert.Equal(["//depot/main/a.txt", "//depot/main/b.txt"], viewModel.DeletedDepotFiles);
        Assert.True(viewModel.RefreshApplied);
    }

    [AvaloniaFact]
    public void OpenedFilesGrid_SelectAllFilteredItems_SelectsAcrossPages()
    {
        RunOnUiThread(() =>
        {
            UserSettings settings = CreateUserSettings();
            settings.DefaultPageSize = 2;
            var viewModel = new OpenedFilesGridViewModel(settings, new StubFileOpenService());
            viewModel.Update(
            [
                CreateOpenedFile("//depot/main/a.txt", "edit"),
                CreateOpenedFile("//depot/main/b.txt", "add"),
                CreateOpenedFile("//depot/main/c.txt", "edit"),
                CreateOpenedFile("//depot/main/d.txt", "delete")
            ]);
            viewModel.ActionFilter = "edit";

            viewModel.SelectAllFilteredFiles();

            Assert.Equal(2, viewModel.SelectedFiles.Count);
            Assert.True(viewModel.ShowSelectedCount);
            Assert.Equal(2, viewModel.SelectedCount);
            Assert.Contains(viewModel.SelectedFiles, file => file.DepotFile == "//depot/main/a.txt");
            Assert.Contains(viewModel.SelectedFiles, file => file.DepotFile == "//depot/main/c.txt");
            Assert.True(viewModel.IsMultipleSelected);
            Assert.Equal(["//depot/main/a.txt", "//depot/main/c.txt"], viewModel.CaptureSelectionKeys());
            Assert.Equal(2, viewModel.GetDragItems(viewModel.DisplayableFiles[0]).Count);
        });
    }

    [AvaloniaFact]
    public void OpenedFilesGrid_GetDragItems_UsesDraggedItemWhenRowIsNotSelected()
    {
        RunOnUiThread(() =>
        {
            UserSettings settings = CreateUserSettings();
            settings.DefaultPageSize = 2;
            var viewModel = new OpenedFilesGridViewModel(settings, new StubFileOpenService());
            viewModel.Update(
            [
                CreateOpenedFile("//depot/main/a.txt", "edit"),
                CreateOpenedFile("//depot/main/b.txt", "add"),
                CreateOpenedFile("//depot/main/c.txt", "edit")
            ]);
            viewModel.ActionFilter = "edit";
            viewModel.SelectAllFilteredFiles();

            IReadOnlyList<object> dragItems = viewModel.GetDragItems(viewModel.AllFiles[1]);

            object item = Assert.Single(dragItems);
            Assert.Same(viewModel.AllFiles[1], item);
        });
    }

    [AvaloniaFact]
    public void OpenedFilesGrid_ClearSelection_ClearsCrossPageSelection()
    {
        RunOnUiThread(() =>
        {
            UserSettings settings = CreateUserSettings();
            settings.DefaultPageSize = 1;
            var viewModel = new OpenedFilesGridViewModel(settings, new StubFileOpenService());
            viewModel.Update(
            [
                CreateOpenedFile("//depot/main/a.txt", "edit"),
                CreateOpenedFile("//depot/main/b.txt", "edit")
            ]);
            viewModel.SelectAllFilteredFiles();

            viewModel.ClearFileSelection();

            Assert.Empty(viewModel.SelectedFiles);
            Assert.Equal(0, viewModel.SelectedCount);
            Assert.Null(viewModel.SelectedFile);
            Assert.False(viewModel.IsMultipleSelected);
            Assert.Empty(viewModel.FilesSource.RowSelection!.SelectedItems);
        });
    }

    [AvaloniaFact]
    public void ChangeGrid_Update_ClearsSelectionWhenFileDisappears()
    {
        RunOnUiThread(() =>
        {
            var viewModel = new OpenedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService());
            PendingFileViewModel original = CreateOpenedFile("//depot/main/a.txt", "edit");
            viewModel.Update([original]);
            viewModel.SelectedFile = original;

            viewModel.Update([CreateOpenedFile("//depot/main/b.txt", "edit")]);

            Assert.Null(viewModel.SelectedFile);
        });
    }

    [AvaloniaFact]
    public void ChangeGrid_Update_TrimsMultipleSelectionToRemainingFiles()
    {
        RunOnUiThread(() =>
        {
            var viewModel = new OpenedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService());
            viewModel.Update(
            [
                CreateOpenedFile("//depot/main/a.txt", "edit"),
                CreateOpenedFile("//depot/main/b.txt", "edit")
            ]);

            viewModel.FilesSource.RowSelection!.Select(0);
            viewModel.FilesSource.RowSelection!.Select(1);

            viewModel.Update([CreateOpenedFile("//depot/main/b.txt", "integrate")]);

            PendingFileViewModel selected = Assert.Single(viewModel.SelectedFiles);
            Assert.Equal("//depot/main/b.txt", selected.DepotFile);
            Assert.False(viewModel.IsMultipleSelected);
            Assert.Same(selected, viewModel.SelectedFile);
        });
    }

    [AvaloniaFact]
    public void ChangeGrid_Update_WithCapturedSelection_PreservesSelectionAcrossExplicitClear()
    {
        RunOnUiThread(() =>
        {
            var viewModel = new OpenedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService());
            viewModel.Update(
            [
                CreateOpenedFile("//depot/main/a.txt", "edit"),
                CreateOpenedFile("//depot/main/b.txt", "edit")
            ]);

            viewModel.FilesSource.RowSelection!.Select(0);
            viewModel.FilesSource.RowSelection!.Select(1);
            List<string> selectionKeys = viewModel.CaptureSelectionKeys();

            viewModel.Clear();
            viewModel.Update(
            [
                CreateOpenedFile("//depot/main/a.txt", "integrate"),
                CreateOpenedFile("//depot/main/b.txt", "move/add")
            ],
            selectionKeys);

            Assert.Equal(2, viewModel.SelectedFiles.Count);
            Assert.Contains(viewModel.SelectedFiles, file => file.DepotFile == "//depot/main/a.txt");
            Assert.Contains(viewModel.SelectedFiles, file => file.DepotFile == "//depot/main/b.txt");
            Assert.True(viewModel.IsMultipleSelected);
        });
    }

    [AvaloniaFact]
    public void ShelvedGrid_Update_WithCapturedSelection_PreservesRevisionSpecificSelectionAcrossExplicitClear()
    {
        RunOnUiThread(() =>
        {
            var viewModel = new ShelvedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService());
            viewModel.Update(
            [
                CreateShelvedFile("//depot/main/a.txt", "3"),
                CreateShelvedFile("//depot/main/a.txt", "4")
            ]);

            viewModel.FilesSource.RowSelection!.Select(0);
            viewModel.FilesSource.RowSelection!.Select(1);
            List<string> selectionKeys = viewModel.CaptureSelectionKeys();

            viewModel.Clear();
            viewModel.Update(
            [
                CreateShelvedFile("//depot/main/a.txt", "3"),
                CreateShelvedFile("//depot/main/a.txt", "4")
            ],
            selectionKeys);

            Assert.Equal(2, viewModel.SelectedFiles.Count);
            Assert.Contains(viewModel.SelectedFiles, file => file.Rev == "3");
            Assert.Contains(viewModel.SelectedFiles, file => file.Rev == "4");
            Assert.True(viewModel.IsMultipleSelected);
        });
    }

    [AvaloniaFact]
    public void ChangeGrid_Update_PreservesFilterAndClampsPage()
    {
        RunOnUiThread(() =>
        {
            var settings = CreateUserSettings();
            settings.DefaultPageSize = 2;
            var viewModel = new OpenedFilesGridViewModel(settings, new StubFileOpenService())
            {
                TextFilter = "keep"
            };

            viewModel.Update(
            [
                CreateOpenedFile("//depot/keep1.txt", "edit"),
                CreateOpenedFile("//depot/keep2.txt", "edit"),
                CreateOpenedFile("//depot/keep3.txt", "edit"),
                CreateOpenedFile("//depot/drop.txt", "edit")
            ]);

            viewModel.CurrentPage = 2;
            viewModel.Refresh();
            Assert.Equal(2, viewModel.CurrentPage);
            Assert.Single(viewModel.DisplayableFiles);

            viewModel.Update([CreateOpenedFile("//depot/keep1.txt", "edit")]);

            Assert.Equal("keep", viewModel.TextFilter);
            Assert.Equal(1, viewModel.CurrentPage);
            Assert.Single(viewModel.DisplayableFiles);
            Assert.Equal("//depot/keep1.txt", viewModel.DisplayableFiles[0].DepotFile);
        });
    }

    [AvaloniaFact]
    public void ChangeGrid_Update_ReconcilesPagedRowsInPlace()
    {
        RunOnUiThread(() =>
        {
            var settings = CreateUserSettings();
            settings.DefaultPageSize = 2;
            var viewModel = new OpenedFilesGridViewModel(settings, new StubFileOpenService());
            PendingFileViewModel original = CreateOpenedFile("//depot/main/a.txt", "edit");

            viewModel.Update(
            [
                original,
                CreateOpenedFile("//depot/main/b.txt", "add"),
                CreateOpenedFile("//depot/main/c.txt", "branch")
            ]);

            PendingFileViewModel displayed = viewModel.DisplayableFiles[0];

            viewModel.Update(
            [
                CreateOpenedFile("//depot/main/a.txt", "integrate"),
                CreateOpenedFile("//depot/main/b.txt", "move/add"),
                CreateOpenedFile("//depot/main/d.txt", "edit")
            ]);

            Assert.Same(displayed, viewModel.DisplayableFiles[0]);
            Assert.Equal("integrate", viewModel.DisplayableFiles[0].Action);
            Assert.Equal("//depot/main/b.txt", viewModel.DisplayableFiles[1].DepotFile);
        });
    }

    [AvaloniaFact]
    public void PendingChangeViewModel_UpdateFrom_RefreshesMutableFieldsInPlace()
    {
        var originalRecord = new ChangeRecord
        {
            Change = "1001",
            Desc = "before",
            User = "alice",
            Client = "ws1",
            Time = 10
        };
        var updatedRecord = new ChangeRecord
        {
            Change = "1001",
            Desc = "after",
            User = "bob",
            Client = "ws2",
            Time = 20,
            Shelved = string.Empty
        };
        var viewModel = new PendingChangeViewModel(originalRecord);

        viewModel.UpdateFrom(updatedRecord);

        Assert.Equal("after", viewModel.Description);
        Assert.Equal("bob", viewModel.Author);
        Assert.Equal("ws2", viewModel.Workspace);
        Assert.True(viewModel.HasShelved);
        Assert.Equal(20, viewModel.ChangeRecord.Time);
    }

    [AvaloniaFact]
    public void RefreshPlan_Merge_PreservesPendingListChanges()
    {
        RefreshPlan merged = RefreshPlan.Merge(
            new RefreshPlan().AddPendingList("1001"),
            new RefreshPlan().AddPendingList("1002"));

        Assert.Contains("1001", merged.PendingListChanges);
        Assert.Contains("1002", merged.PendingListChanges);
    }

    [AvaloniaFact]
    public void PendingChangeDetails_SetSelectedChange_ClearsPreviousGridContent()
    {
        RunOnUiThread(() =>
        {
            var viewModel = CreateDetailsViewModel();
            viewModel.OpenedFilesGrid.Update([CreateOpenedFile("//depot/old-opened.txt", "edit")]);
            viewModel.ShelvedFilesGrid.Update([CreateShelvedFile("//depot/old-shelved.txt", "2")]);

            viewModel.SetSelectedChange(CreateChangelist("2001", "new description"));

            Assert.Empty(viewModel.OpenedFilesGrid.AllFiles);
            Assert.Empty(viewModel.ShelvedFilesGrid.AllFiles);
            Assert.Equal("new description", viewModel.EditableDescription);
            Assert.Equal("new description", viewModel.OriginalDescription);
        });
    }

    [AvaloniaFact]
    public void PendingChangeDetails_Clear_ResetsLoadingAndContent()
    {
        RunOnUiThread(() =>
        {
            var viewModel = CreateDetailsViewModel();
            viewModel.IsDetailsLoading = true;
            viewModel.OpenedFilesGrid.IsLoading = true;
            viewModel.ShelvedFilesGrid.IsLoading = true;
            viewModel.OpenedFilesGrid.Update([CreateOpenedFile("//depot/opened.txt", "edit")]);
            viewModel.ShelvedFilesGrid.Update([CreateShelvedFile("//depot/shelved.txt", "3")]);

            viewModel.Clear();

            Assert.False(viewModel.IsDetailsLoading);
            Assert.False(viewModel.OpenedFilesGrid.IsLoading);
            Assert.False(viewModel.ShelvedFilesGrid.IsLoading);
            Assert.Empty(viewModel.OpenedFilesGrid.AllFiles);
            Assert.Empty(viewModel.ShelvedFilesGrid.AllFiles);
            Assert.Null(viewModel.SelectedChange);
        });
    }

    [AvaloniaFact]
    public void PendingChangeDetails_GridCollapseState_PersistsAcrossSelectedChanges()
    {
        RunOnUiThread(() =>
        {
            var viewModel = CreateDetailsViewModel();
            viewModel.OpenedFilesGrid.IsContentVisible = false;
            viewModel.ShelvedFilesGrid.IsContentVisible = false;

            viewModel.SetSelectedChange(CreateChangelist("2001", "first"));
            viewModel.SetSelectedChange(CreateChangelist("2002", "second"));

            Assert.False(viewModel.OpenedFilesGrid.IsContentVisible);
            Assert.False(viewModel.ShelvedFilesGrid.IsContentVisible);
            Assert.Equal("Auto", viewModel.OpenedFilesSectionRowHeight);
            Assert.Equal("Auto", viewModel.ShelvedFilesSectionRowHeight);
            Assert.Equal(0, viewModel.OpenedFilesSectionMinHeight);
            Assert.Equal(0, viewModel.ShelvedFilesSectionMinHeight);
        });
    }

    private static void RunOnUiThread(Action action)
    {
        AvaloniaTestHelper.Run(action);
    }

    private static UserSettings CreateUserSettings() => new(Path.GetTempFileName());

    private static PendingChangeDetailsViewModel CreateDetailsViewModel()
    {
        return new PendingChangeDetailsViewModel(
            Serilog.Log.Logger,
            new StubPerforceService(),
            new StubNotificationService(),
            new StubSwarmService(),
            new StubToolNavigationService(),
            new OpenedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService()),
            new ShelvedFilesGridViewModel(CreateUserSettings(), new StubFileOpenService()));
    }

    private static PendingChangeViewModel CreateChangelist(string changeId, string description)
    {
        return new PendingChangeViewModel(new ChangeRecord
        {
            Change = changeId,
            Desc = description,
            User = "alice",
            Client = "workspace"
        });
    }

    private static PendingFileViewModel CreateOpenedFile(string depotFile, string action) =>
        new()
        {
            DepotFile = depotFile,
            Action = action,
            Type = "text",
            Change = "12345"
        };

    private static PendingFileViewModel CreateShelvedFile(string depotFile, string rev) =>
        new()
        {
            DepotFile = depotFile,
            Rev = rev,
            Action = "edit",
            Type = "text",
            Change = "12345",
            IsShelved = true
        };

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

    private sealed class StubSwarmService : ISwarmService
    {
        public bool IsConfigured => false;
        public string? ServerUrl => null;
        public Task ResetForConnectionChangeAsync() => Task.CompletedTask;
        public Task RefreshConfigurationAsync() => Task.CompletedTask;
        public Task<B4U.Models.Swarm.SwarmReviewStatus?> GetReviewStatusForChangeAsync(string changeId) => Task.FromResult<B4U.Models.Swarm.SwarmReviewStatus?>(null);
        public Task<List<B4U.Models.Swarm.SwarmReview>> GetReviewsForChangeAsync(string changeId) => Task.FromResult(new List<B4U.Models.Swarm.SwarmReview>());
        public Task<Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>> GetReviewStatusesAsync(IEnumerable<string> changeIds) => Task.FromResult(new Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>());
        public Task<Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>> GetReviewStatusesForAuthorAsync(IEnumerable<string> changeIds, string? author) => Task.FromResult(new Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>());
        public Task<B4U.Models.Swarm.SwarmReview?> CreateReviewAsync(string changeId, string description, List<string>? reviewers = null) => Task.FromResult<B4U.Models.Swarm.SwarmReview?>(null);
        public Task<B4U.Models.Swarm.SwarmReview?> UpdateReviewAsync(int reviewId, string changeId, string? description = null) => Task.FromResult<B4U.Models.Swarm.SwarmReview?>(null);
        public Task<bool> AddReviewersAsync(int reviewId, List<string> reviewers, bool required = false) => Task.FromResult(false);
        public Task<bool> ApproveReviewAsync(int reviewId, string? comment = null) => Task.FromResult(false);
        public Task<bool> RejectReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> RequestRevisionsAsync(int reviewId, string comment) => Task.FromResult(false);
        public Task<bool> ArchiveReviewAsync(int reviewId) => Task.FromResult(false);
        public void OpenReviewInBrowser(int reviewId) { }
        public void OpenChangeInBrowser(string changeId) { }
        public void OpenFileInBrowser(string depotPath) { }
        public Task<List<string>> GetProjectsAsync() => Task.FromResult(new List<string>());
        public Task<List<string>> GetGroupsAsync() => Task.FromResult(new List<string>());
        public Task<B4U.Models.Swarm.SwarmReviewListResult> ListReviewsAsync(B4U.Models.Swarm.SwarmReviewListQuery query) => Task.FromResult(new B4U.Models.Swarm.SwarmReviewListResult());
        public Task<B4U.Models.Swarm.SwarmApiReviewDetail?> GetReviewDetailAsync(int reviewId) => Task.FromResult<B4U.Models.Swarm.SwarmApiReviewDetail?>(null);
        public Task<B4U.Models.Swarm.SwarmFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null) => Task.FromResult(new B4U.Models.Swarm.SwarmFilesResult());
        public Task<List<string>> GetReviewFileReadByAsync(int reviewId) => Task.FromResult(new List<string>());
        public Task<IReadOnlyList<B4U.Models.Swarm.SwarmFileReadState>> GetReviewFileReadStatesAsync(int reviewId) => Task.FromResult<IReadOnlyList<B4U.Models.Swarm.SwarmFileReadState>>([]);
        public Task<bool> MarkReviewFileReadAsync(int reviewId, string depotFile, int version, string digest) => Task.FromResult(false);
        public Task<bool> MarkReviewFileUnreadAsync(int reviewId, string depotFile, int version, string digest) => Task.FromResult(false);
        public Task<List<B4U.Models.Swarm.SwarmApiActivity>> GetReviewActivityAsync(int reviewId) => Task.FromResult(new List<B4U.Models.Swarm.SwarmApiActivity>());
        public Task<List<B4U.Models.Swarm.SwarmApiComment>> GetReviewCommentsAsync(int reviewId) => Task.FromResult(new List<B4U.Models.Swarm.SwarmApiComment>());
        public Task<B4U.Models.Swarm.SwarmApiComment?> PostReviewCommentAsync(int reviewId, B4U.Models.Swarm.SwarmPostCommentRequest request) => Task.FromResult<B4U.Models.Swarm.SwarmApiComment?>(null);
        public Task<B4U.Models.Swarm.SwarmApiComment?> ReplyToCommentAsync(int reviewId, int parentCommentId, string body) => Task.FromResult<B4U.Models.Swarm.SwarmApiComment?>(null);
        public Task<bool> EditCommentAsync(int commentId, string? body, string? taskState = null) => Task.FromResult(false);
        public Task<bool> DeleteCommentAsync(int commentId) => Task.FromResult(false);
        public Task<List<B4U.Models.Swarm.SwarmApiTransition>> GetReviewTransitionsAsync(int reviewId) => Task.FromResult(new List<B4U.Models.Swarm.SwarmApiTransition>());
        public Task<bool> UpdateReviewDescriptionAsync(int reviewId, string description) => Task.FromResult(false);
        public Task<bool> UpdateReviewParticipantsAsync(int reviewId, List<string> addUsers, List<string>? removeUsers = null, bool required = false) => Task.FromResult(false);
        public Task<bool> AppendChangeToReviewAsync(int reviewId, string changeId) => Task.FromResult(false);
        public Task<bool> ReplaceReviewChangeAsync(int reviewId, string changeId) => Task.FromResult(false);
        public Task<bool> JoinReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> LeaveReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null) => Task.FromResult(false);
        public Task<bool> AddCommentReactionAsync(int commentId, string emoji, string username) => Task.FromResult(false);
        public Task<bool> RemoveCommentReactionAsync(int commentId, string emoji, string username) => Task.FromResult(false);
        public Task<B4U.Models.Swarm.SwarmUserInfo?> GetUserInfoAsync(string username) => Task.FromResult<B4U.Models.Swarm.SwarmUserInfo?>(null);
    }

    private sealed class StubFileOpenService : IFileOpenService
    {
        public void QueueDepotFileOpen(B4U.Perforce.Records.FStatRecord? fileRecord) { }
        public Task OpenFileInEditorAsync(string depotFile, bool isLocal = false) => Task.CompletedTask;
        public Task OpenLocalPathInEditorAsync(string localPath) => Task.CompletedTask;
        public Task OpenFolderInExplorerAsync(string localPath) => Task.CompletedTask;
    }

    private sealed class TestableShelvedFilesGridViewModel(UserSettings userSettings, IFileOpenService fileOpenService)
        : ShelvedFilesGridViewModel(userSettings, fileOpenService)
    {
        public IReadOnlyList<string> DeletedDepotFiles { get; private set; } = [];

        public bool RefreshApplied { get; private set; }

        protected override Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles)
        {
            DeletedDepotFiles = depotFiles.ToArray();
            return Task.FromResult(new CommandResult { Success = true, Refresh = new RefreshPlan().AddShelved("12345") });
        }

        protected override Task ApplyRefreshPlanAsync(RefreshPlan? refreshPlan)
        {
            RefreshApplied = refreshPlan != null;
            return Task.CompletedTask;
        }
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
        public Task OpenSubmittedChangeAsync(B4U.Perforce.Records.ChangeRecord changeRecord, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeByIdAsync(long changeId) => Task.CompletedTask;
        public Task ShowBlameAsync(B4U.Perforce.Models.BlameRequest request) => Task.CompletedTask;
        public Task ShowInSwarmAsync(string depotPath) => Task.CompletedTask;
        public Task OpenReviewAsync(int reviewId) => Task.CompletedTask;
    }
}
