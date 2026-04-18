using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls.Notifications;
using B4U.Configuration;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using ReactiveUI;
using Serilog;

namespace B4U.Tests;

public class PendingPassiveRefreshTests
{
    [Fact]
    public void OpenedFilesGrid_Update_PreservesExistingInstanceAndSelection()
    {
        var viewModel = new OpenedFilesGridViewModel(CreateUserSettings());
        PendingFileViewModel original = CreateOpenedFile("//depot/main/a.txt", "edit");
        viewModel.Update([original, CreateOpenedFile("//depot/main/b.txt", "add")]);
        viewModel.SelectedFile = original;

        viewModel.Update([CreateOpenedFile("//depot/main/a.txt", "integrate"), CreateOpenedFile("//depot/main/c.txt", "edit")]);

        PendingFileViewModel updated = Assert.Single(viewModel.AllFiles, file => file.DepotFile == "//depot/main/a.txt");
        Assert.Same(original, updated);
        Assert.Equal("integrate", updated.Action);
        Assert.Same(updated, viewModel.SelectedFile);
        Assert.DoesNotContain(viewModel.AllFiles, file => file.DepotFile == "//depot/main/b.txt");
    }

    [Fact]
    public void OpenedFilesGrid_Update_PreservesMultipleSelectionForRemainingFiles()
    {
        var viewModel = new OpenedFilesGridViewModel(CreateUserSettings());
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
    }

    [Fact]
    public void ShelvedFilesGrid_Update_UsesStableKeyIncludingRevision()
    {
        var viewModel = new ShelvedFilesGridViewModel(CreateUserSettings());
        PendingFileViewModel original = CreateShelvedFile("//depot/main/a.txt", "3");
        viewModel.Update([original]);
        viewModel.SelectedFile = original;

        viewModel.Update([CreateShelvedFile("//depot/main/a.txt", "3"), CreateShelvedFile("//depot/main/a.txt", "4")]);

        Assert.Equal(2, viewModel.AllFiles.Count);
        Assert.Same(original, Assert.Single(viewModel.AllFiles, file => file.Rev == "3"));
        Assert.Same(original, viewModel.SelectedFile);
    }

    [Fact]
    public void ShelvedFilesGrid_Update_PreservesMultipleSelectionByRevisionKey()
    {
        var viewModel = new ShelvedFilesGridViewModel(CreateUserSettings());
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
    }

    [Fact]
    public void ChangeGrid_Update_ClearsSelectionWhenFileDisappears()
    {
        var viewModel = new OpenedFilesGridViewModel(CreateUserSettings());
        PendingFileViewModel original = CreateOpenedFile("//depot/main/a.txt", "edit");
        viewModel.Update([original]);
        viewModel.SelectedFile = original;

        viewModel.Update([CreateOpenedFile("//depot/main/b.txt", "edit")]);

        Assert.Null(viewModel.SelectedFile);
    }

    [Fact]
    public void ChangeGrid_Update_TrimsMultipleSelectionToRemainingFiles()
    {
        var viewModel = new OpenedFilesGridViewModel(CreateUserSettings());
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
    }

    [Fact]
    public void ChangeGrid_Update_WithCapturedSelection_PreservesSelectionAcrossExplicitClear()
    {
        var viewModel = new OpenedFilesGridViewModel(CreateUserSettings());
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
    }

    [Fact]
    public void ShelvedGrid_Update_WithCapturedSelection_PreservesRevisionSpecificSelectionAcrossExplicitClear()
    {
        var viewModel = new ShelvedFilesGridViewModel(CreateUserSettings());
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
    }

    [Fact]
    public void ChangeGrid_Update_PreservesFilterAndClampsPage()
    {
        var settings = CreateUserSettings();
        settings.DefaultPageSize = 2;
        var viewModel = new OpenedFilesGridViewModel(settings)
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
    }

    [Fact]
    public void ChangeGrid_Update_ReconcilesPagedRowsInPlace()
    {
        var settings = CreateUserSettings();
        settings.DefaultPageSize = 2;
        var viewModel = new OpenedFilesGridViewModel(settings);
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
    }

    [Fact]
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

    [Fact]
    public void RefreshPlan_Merge_PreservesPendingListChanges()
    {
        RefreshPlan merged = RefreshPlan.Merge(
            new RefreshPlan().AddPendingList("1001"),
            new RefreshPlan().AddPendingList("1002"));

        Assert.Contains("1001", merged.PendingListChanges);
        Assert.Contains("1002", merged.PendingListChanges);
    }

    [Fact]
    public void PendingChangeDetails_SetSelectedChange_ClearsPreviousGridContent()
    {
        var viewModel = CreateDetailsViewModel();
        viewModel.OpenedFilesGrid.Update([CreateOpenedFile("//depot/old-opened.txt", "edit")]);
        viewModel.ShelvedFilesGrid.Update([CreateShelvedFile("//depot/old-shelved.txt", "2")]);

        viewModel.SetSelectedChange(CreateChangelist("2001", "new description"));

        Assert.Empty(viewModel.OpenedFilesGrid.AllFiles);
        Assert.Empty(viewModel.ShelvedFilesGrid.AllFiles);
        Assert.Equal("new description", viewModel.EditableDescription);
        Assert.Equal("new description", viewModel.OriginalDescription);
    }

    [Fact]
    public void PendingChangeDetails_Clear_ResetsLoadingAndContent()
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
    }

    private static UserSettings CreateUserSettings() => new(Path.GetTempFileName());

    private static PendingChangeDetailsViewModel CreateDetailsViewModel()
    {
        var perforceService = new PerforceService(new LoggerConfiguration().CreateLogger())
        {
            Port = "test:1666"
        };

        return new PendingChangeDetailsViewModel(
            new LoggerConfiguration().CreateLogger(),
            perforceService,
            new StubNotificationService(),
            new StubSwarmService(),
            new OpenedFilesGridViewModel(CreateUserSettings()),
            new ShelvedFilesGridViewModel(CreateUserSettings()));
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
        public Task<bool> ApproveReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> RejectReviewAsync(int reviewId) => Task.FromResult(false);
        public Task<bool> RequestRevisionsAsync(int reviewId, string comment) => Task.FromResult(false);
        public Task<bool> ArchiveReviewAsync(int reviewId) => Task.FromResult(false);
        public void OpenReviewInBrowser(int reviewId) { }
        public void OpenChangeInBrowser(string changeId) { }
        public void OpenFileInBrowser(string depotPath) { }
        public Task<List<string>> GetProjectsAsync() => Task.FromResult(new List<string>());
        public Task<List<string>> GetGroupsAsync() => Task.FromResult(new List<string>());
    }
}
