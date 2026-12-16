using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Workflows;
using Serilog;
using Xunit;

namespace B4U.Tests;

public sealed class PendingFileWorkflowServiceTests
{
    [Fact]
    public async Task ShelveFilesAsync_WhenPickerCancels_ReturnsCancelledAndSkipsOperation()
    {
        var fileOperations = new FakeFileOperationService
        {
            SelectedChangeId = "12345"
        };
        var picker = new FakePendingChangelistPicker { Result = null };
        var service = CreateService(fileOperations, picker);

        CommandResult result = await service.ShelveFilesAsync(["//depot/main/file.txt"]);

        Assert.False(result.Success);
        Assert.Equal("Shelve cancelled", result.Message);
        Assert.Empty(fileOperations.ShelveCalls);
        Assert.Single(picker.Requests);
    }

    [Fact]
    public async Task ShelveFilesAsync_WithExplicitChangeId_DelegatesWithoutPrompt()
    {
        var fileOperations = new FakeFileOperationService();
        var picker = new FakePendingChangelistPicker { Result = "99999" };
        var service = CreateService(fileOperations, picker);

        CommandResult result = await service.ShelveFilesAsync(["//depot/main/file.txt"], "24680");

        Assert.True(result.Success);
        Assert.Single(fileOperations.ShelveCalls);
        Assert.Empty(picker.Requests);
        Assert.Equal("24680", fileOperations.ShelveCalls[0].ChangeId);
    }

    [Fact]
    public async Task UnshelveFilesAsync_WhenPickerCancels_ReturnsCancelledAndSkipsOperation()
    {
        var fileOperations = new FakeFileOperationService
        {
            SelectedChangeId = "12345"
        };
        var picker = new FakePendingChangelistPicker { Result = null };
        var service = CreateService(fileOperations, picker);

        CommandResult result = await service.UnshelveFilesAsync(["//depot/main/file.txt"], "12345");

        Assert.False(result.Success);
        Assert.Equal("Unshelve cancelled", result.Message);
        Assert.Empty(fileOperations.UnshelveCalls);
        Assert.Single(picker.Requests);
    }

    [Fact]
    public async Task UnshelveFilesAsync_WhenSourceMissing_ReturnsFailure()
    {
        var fileOperations = new FakeFileOperationService();
        var picker = new FakePendingChangelistPicker { Result = "24680" };
        var service = CreateService(fileOperations, picker);

        CommandResult result = await service.UnshelveFilesAsync(["//depot/main/file.txt"]);

        Assert.False(result.Success);
        Assert.Equal("Select a pending changelist to unshelve from.", result.Message);
        Assert.Empty(fileOperations.UnshelveCalls);
    }

    [Fact]
    public async Task MarkForAddAsync_WithPaths_DelegatesToFileOperations()
    {
        var fileOperations = new FakeFileOperationService();
        var service = CreateService(fileOperations, new FakePendingChangelistPicker());

        CommandResult result = await service.MarkForAddAsync(["C:\\workspace\\new.txt"], "24680");

        Assert.True(result.Success);
        Assert.Single(fileOperations.MarkForAddCalls);
        Assert.Equal("24680", fileOperations.MarkForAddCalls[0].ChangeId);
    }

    [Fact]
    public async Task MarkForDeleteAsync_WithPaths_DelegatesToFileOperations()
    {
        var fileOperations = new FakeFileOperationService();
        var service = CreateService(fileOperations, new FakePendingChangelistPicker());

        CommandResult result = await service.MarkForDeleteAsync(["//depot/main/delete.txt"], "24680");

        Assert.True(result.Success);
        Assert.Single(fileOperations.MarkForDeleteCalls);
        Assert.Equal("24680", fileOperations.MarkForDeleteCalls[0].ChangeId);
    }

    [Fact]
    public void GetSelectedPendingChangeId_ReturnsSelectedValue()
    {
        var fileOperations = new FakeFileOperationService
        {
            SelectedChangeId = "13579"
        };
        var service = CreateService(fileOperations, new FakePendingChangelistPicker());

        string? result = service.GetSelectedPendingChangeId();

        Assert.Equal("13579", result);
    }

    private static PendingFileWorkflowService CreateService(
        FakeFileOperationService fileOperations,
        FakePendingChangelistPicker picker)
    {
        return new PendingFileWorkflowService(
            new LoggerConfiguration().CreateLogger(),
            fileOperations,
            picker);
    }

    private sealed class FakePendingChangelistPicker : IPendingChangelistPicker
    {
        public string? Result { get; set; }
        public List<(string Title, string ConfirmText, string? PreferredChangeId)> Requests { get; } = [];

        public Task<string?> PickAsync(string title, string confirmText, string? preferredChangeId = null)
        {
            Requests.Add((title, confirmText, preferredChangeId));
            return Task.FromResult(Result);
        }
    }

    private sealed class FakeFileOperationService : IFileOperationService
    {
        public string? SelectedChangeId { get; set; }
        public List<(IReadOnlyList<string> DepotFiles, string? ChangeId)> ShelveCalls { get; } = [];
        public List<(IReadOnlyList<string> DepotFiles, string? SourceChangeId, string? TargetChangeId)> UnshelveCalls { get; } = [];
        public List<(IReadOnlyList<string> LocalPaths, string? ChangeId)> MarkForAddCalls { get; } = [];
        public List<(IReadOnlyList<string> DepotPaths, string? ChangeId)> MarkForDeleteCalls { get; } = [];

        public Task<CommandResult> ShelveFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null)
        {
            ShelveCalls.Add((depotFiles, changeId));
            return Task.FromResult(new CommandResult { Success = true, Message = "Shelved" });
        }

        public Task<CommandResult> UnshelveFilesAsync(IReadOnlyList<string> depotFiles, string? sourceChangeId = null, string? targetChangeId = null)
        {
            UnshelveCalls.Add((depotFiles, sourceChangeId, targetChangeId));
            return Task.FromResult(new CommandResult { Success = true, Message = "Unshelved" });
        }

        public Task<CommandResult> RevertFilesAsync(IReadOnlyList<string> depotFiles) =>
            Task.FromResult(new CommandResult { Success = true, Message = "Reverted" });

        public Task<CommandResult> RevertUnchangedFilesAsync(IReadOnlyList<string> depotFiles) =>
            Task.FromResult(new CommandResult { Success = true, Message = "Reverted unchanged" });

        public Task<CommandResult> CheckoutFilesAsync(IReadOnlyList<string> depotPaths, string? changeId = null) =>
            Task.FromResult(new CommandResult { Success = true, Message = "Checked out" });

        public Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null)
        {
            MarkForAddCalls.Add((localPaths, changeId));
            return Task.FromResult(new CommandResult { Success = true, Message = "Marked for add" });
        }

        public Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null)
        {
            MarkForDeleteCalls.Add((depotPaths, changeId));
            return Task.FromResult(new CommandResult { Success = true, Message = "Marked for delete" });
        }

        public Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) =>
            Task.FromResult(new CommandResult { Success = true, Message = "Deleted shelved" });

        public Task<CommandResult> ReopenFilesToChangeAsync(
            IReadOnlyList<string> depotFiles,
            string targetChangeId,
            string? sourceChangeId = null) =>
            Task.FromResult(new CommandResult { Success = true, Message = "Reopened" });

        public Task<CommandResult> ShelveAllFilesInChangeAsync(string changeId) =>
            Task.FromResult(new CommandResult { Success = true, Message = "Shelved all" });

        public Task<CommandResult> RevertAllFilesInChangeAsync(string changeId) =>
            Task.FromResult(new CommandResult { Success = true, Message = "Reverted all" });

        public Task<CommandResult> RevertAllUnchangedFilesInChangeAsync(string changeId) =>
            Task.FromResult(new CommandResult { Success = true, Message = "Reverted unchanged" });

        public Task<CommandResult> DeleteAllShelvedFilesInChangeAsync(string changeId) =>
            Task.FromResult(new CommandResult { Success = true, Message = "Deleted all shelved" });

        public Task<CommandResult> DeleteChangelistsAsync(IReadOnlyList<string> changeIds) =>
            Task.FromResult(new CommandResult { Success = true, Message = "Deleted CLs" });

        public string? GetSelectedPendingChangeId() => SelectedChangeId;

        public Task<string?> TryGetSinglePendingNumberedChangelistForDepotPathsAsync(IReadOnlyList<string> depotPaths) =>
            Task.FromResult<string?>(null);
    }
}
