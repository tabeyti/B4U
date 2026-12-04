using System;
using System.Collections.Generic;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using ReactiveUI;
using Serilog;
using B4U.Perforce.Models;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using B4U.Models.MergeCopy;
using B4U.Services.Base;
using B4U.Tests.Stubs;
using B4U.ViewModels.Tools.MergeCopy;
using Xunit;

namespace B4U.Tests;

/// <summary>
/// Unit tests for the Merge &amp; Copy tool ViewModels.
/// </summary>
public sealed class MergeCopyToolTests
{
    private static readonly ILogger Logger = new LoggerConfiguration().CreateLogger();

    // ── BranchListItemViewModel ─────────────────────────────────────

    [Fact]
    public void BranchListItem_PopulatesFromRecord()
    {
        var record = new BranchRecord
        {
            Branch = "main-to-dev",
            Owner = "jdoe",
            Description = "Forward merge",
            Update = 1700000000,
            Access = 1700100000
        };

        var vm = new BranchListItemViewModel(record);

        Assert.Equal("main-to-dev", vm.Name);
        Assert.Equal("jdoe", vm.Owner);
        Assert.Equal("Forward merge", vm.Description);
        Assert.NotNull(vm.Updated);
        Assert.NotNull(vm.Accessed);
    }

    [Fact]
    public void BranchListItem_ZeroTimestamps_YieldNullDates()
    {
        var record = new BranchRecord
        {
            Branch = "empty-times",
            Owner = "user",
            Update = 0,
            Access = 0
        };

        var vm = new BranchListItemViewModel(record);

        Assert.Null(vm.Updated);
        Assert.Null(vm.Accessed);
    }

    [Fact]
    public void BranchListItem_TestConstructor_Works()
    {
        var vm = new BranchListItemViewModel("test-branch", "owner", "desc");

        Assert.Equal("test-branch", vm.Name);
        Assert.Equal("owner", vm.Owner);
        Assert.Equal("desc", vm.Description);
        Assert.Null(vm.Updated);
        Assert.Null(vm.Accessed);
    }

    // ── BranchViewMappingViewModel ──────────────────────────────────

    [Fact]
    public void ViewMappingVm_PopulatesFromMapping()
    {
        var mapping = new BranchViewMapping
        {
            LeftPath = "//depot/main/...",
            RightPath = "//depot/dev/...",
            IsExclusion = false
        };

        var vm = new BranchViewMappingViewModel(mapping, new StubDepotPathSuggestionService(), Logger);

        Assert.Equal("//depot/main/...", vm.LeftPath);
        Assert.Equal("//depot/dev/...", vm.RightPath);
        Assert.False(vm.IsExclusion);
    }

    [Fact]
    public void ViewMappingVm_ToViewLine_Normal()
    {
        var vm = new BranchViewMappingViewModel(new StubDepotPathSuggestionService(), Logger)
        {
            LeftPath = "//depot/main/...",
            RightPath = "//depot/dev/..."
        };

        Assert.Equal("//depot/main/... //depot/dev/...", vm.ToViewLine());
    }

    [Fact]
    public void ViewMappingVm_ToViewLine_Exclusion()
    {
        var vm = new BranchViewMappingViewModel(new StubDepotPathSuggestionService(), Logger)
        {
            LeftPath = "//depot/main/tmp/...",
            RightPath = "//depot/dev/tmp/...",
            IsExclusion = true
        };

        Assert.Equal("-//depot/main/tmp/... //depot/dev/tmp/...", vm.ToViewLine());
    }

    [Fact]
    public void ViewMappingVm_ToViewLine_EmptyPaths_ReturnsEmpty()
    {
        var vm = new BranchViewMappingViewModel(new StubDepotPathSuggestionService(), Logger);

        Assert.Equal(string.Empty, vm.ToViewLine());
    }

    // ── BranchSpecDetailViewModel ───────────────────────────────────

    [Fact]
    public async Task DetailVm_LoadAsync_PopulatesFields()
    {
        var stub = new StubBranchService
        {
            GetBranchSpecResult = new BranchSpecRecord
            {
                Branch = "main-to-dev",
                Owner = "jdoe",
                Description = "Forward merge mapping",
                Options = "unlocked",
                ViewText = "//depot/main/... //depot/dev/...",
                Update = "2025/01/15 10:00:00",
                Access = "2025/01/15 12:00:00"
            }
        };

        var vm = CreateDetailViewModel(stub);
        await vm.LoadAsync("main-to-dev");

        Assert.True(vm.HasSpec);
        Assert.Equal("main-to-dev", vm.BranchName);
        Assert.Equal("jdoe", vm.Owner);
        Assert.Equal("Forward merge mapping", vm.Description);
        Assert.False(vm.IsLocked);
        Assert.False(vm.IsEditing);
        Assert.False(vm.IsNewSpec);
        Assert.Single(vm.ViewMappings);
        Assert.Equal("//depot/main/...", vm.ViewMappings[0].LeftPath);
        Assert.Equal("//depot/dev/...", vm.ViewMappings[0].RightPath);
    }

    [Fact]
    public async Task DetailVm_LoadAsync_NotFound_SetsError()
    {
        var stub = new StubBranchService { GetBranchSpecResult = null };

        var vm = CreateDetailViewModel(stub);
        await vm.LoadAsync("nonexistent");

        Assert.False(vm.HasSpec);
        Assert.NotNull(vm.ErrorMessage);
        Assert.Contains("not found", vm.ErrorMessage);
    }

    [Fact]
    public void DetailVm_StartNew_SetsEditingState()
    {
        var stub = new StubBranchService();
        var vm = CreateDetailViewModel(stub);

        vm.StartNew("currentuser");

        Assert.True(vm.HasSpec);
        Assert.True(vm.IsEditing);
        Assert.True(vm.IsNewSpec);
        Assert.Equal("currentuser", vm.Owner);
        Assert.Equal(string.Empty, vm.BranchName);
        Assert.Single(vm.ViewMappings);
    }

    [Fact]
    public void DetailVm_Clear_ResetsAll()
    {
        var stub = new StubBranchService();
        var vm = CreateDetailViewModel(stub);

        vm.StartNew("user");
        Assert.True(vm.HasSpec);

        vm.Clear();

        Assert.False(vm.HasSpec);
        Assert.False(vm.IsEditing);
        Assert.False(vm.IsNewSpec);
        Assert.Equal(string.Empty, vm.BranchName);
        Assert.Empty(vm.ViewMappings);
    }

    [Fact]
    public void DetailVm_CancelEdit_OnNewSpec_Clears()
    {
        var stub = new StubBranchService();
        var vm = CreateDetailViewModel(stub);

        vm.StartNew("user");
        vm.CancelEditCommand.Execute().Subscribe();

        Assert.False(vm.HasSpec);
        Assert.False(vm.IsEditing);
    }

    [Fact]
    public async Task DetailVm_Save_EmptyName_SetsError()
    {
        var stub = new StubBranchService();
        var vm = CreateDetailViewModel(stub);

        vm.StartNew("user");
        // BranchName is empty, should fail validation
        await vm.SaveCommand.Execute();

        Assert.NotNull(vm.ErrorMessage);
        Assert.Contains("name", vm.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DetailVm_Edit_AddAndRemovePathPairs()
    {
        var stub = new StubBranchService
        {
            GetBranchSpecResult = new BranchSpecRecord
            {
                Branch = "main-to-dev",
                ViewText = "//depot/main/... //depot/dev/..."
            }
        };
        var vm = CreateDetailViewModel(stub);
        await vm.LoadAsync("main-to-dev");

        Assert.True(vm.ViewMappings[0].IsReadOnly);
        vm.EditCommand.Execute().Subscribe();
        vm.AddMappingLineCommand.Execute().Subscribe();

        Assert.False(vm.ViewMappings[0].IsReadOnly);
        Assert.Equal(2, vm.ViewMappings.Count);

        BranchViewMappingViewModel added = vm.ViewMappings[1];
        vm.RemoveMappingLineCommand.Execute(added).Subscribe();

        Assert.Single(vm.ViewMappings);
    }

    [Fact]
    public async Task DetailVm_SaveNewMapping_SerializesPathPairsAndRaisesSaved()
    {
        var stub = new StubBranchService
        {
            GetBranchSpecResult = new BranchSpecRecord
            {
                Branch = "release mapping",
                ViewText = "\"//depot/release source/...\" //depot/release/..."
            }
        };
        var vm = CreateDetailViewModel(stub);
        string? savedName = null;
        vm.Saved += (_, name) => savedName = name;
        vm.StartNew("jdoe");
        vm.BranchName = "release mapping";
        vm.ViewMappings[0].LeftPath = "//depot/release source/...";
        vm.ViewMappings[0].RightPath = "//depot/release/...";

        await vm.SaveCommand.Execute();

        Assert.NotNull(stub.SavedSpec);
        Assert.Equal("\"//depot/release source/...\" //depot/release/...", stub.SavedSpec.ViewText);
        Assert.Equal("release mapping", savedName);
    }

    // ── MergeCopyToolViewModel ──────────────────────────────────────

    [AvaloniaFact]
    public void ToolVm_InitialState()
    {
        var stub = new StubBranchService();
        var p4 = new StubPerforceService();
        var notifications = new StubNotificationService();

        var diffCoordinator = new StubDiffCoordinatorService();
        var vm = new MergeCopyToolViewModel(
            Logger, stub, notifications, diffCoordinator, p4, CreateOperationPanel(stub, notifications),
            new StubDepotPathSuggestionService());

        Assert.Equal("Merge & Copy", vm.Title);
        Assert.Empty(vm.Branches);
        Assert.Equal(0, vm.TotalCount);
        Assert.Null(vm.SelectedBranch);
        Assert.NotNull(vm.DetailPanel);
        Assert.False(vm.DetailPanel.HasSpec);
    }

    [AvaloniaFact]
    public void ToolVm_ResetForConnectionChange_ClearsState()
    {
        var stub = new StubBranchService();
        var p4 = new StubPerforceService();
        var notifications = new StubNotificationService();

        var diffCoordinator = new StubDiffCoordinatorService();
        var vm = new MergeCopyToolViewModel(
            Logger, stub, notifications, diffCoordinator, p4, CreateOperationPanel(stub, notifications),
            new StubDepotPathSuggestionService());
        vm.Branches.Add(new BranchListItemViewModel("a", "x"));

        vm.ResetForConnectionChange();

        Assert.Empty(vm.Branches);
        Assert.Equal(0, vm.TotalCount);
        Assert.Null(vm.SelectedBranch);
        Assert.False(vm.DetailPanel.HasSpec);
    }

    // ── Stubs ───────────────────────────────────────────────────────

    private static MergeCopyOperationViewModel CreateOperationPanel(
        IBranchService branchService,
        INotificationService notificationService)
    {
        return new MergeCopyOperationViewModel(
            Logger,
            branchService,
            new StubMergeOperationService(),
            new StubPendingChangelistPicker(),
            new StubMergeCopyWorkflowService(),
            new StubResolveWorkflowService(),
            notificationService,
            new StubDepotPathSuggestionService());
    }

    private static BranchSpecDetailViewModel CreateDetailViewModel(IBranchService branchService) =>
        new(branchService, Logger, new StubDepotPathSuggestionService());

    private sealed class StubMergeOperationService : IMergeOperationService
    {
        public Task<MergeOperationResult> ExecuteAsync(
            MergeOperationRequest request,
            CancellationToken ct = default) =>
            Task.FromResult(new MergeOperationResult { Success = true });

        public Task<MergeOperationResult> PreviewAsync(
            MergeOperationRequest request,
            CancellationToken ct = default) =>
            Task.FromResult(new MergeOperationResult { Success = true });
    }

    private sealed class StubPendingChangelistPicker : IPendingChangelistPicker
    {
        public Task<string?> PickAsync(string title, string confirmText, string? preferredChangeId = null) =>
            Task.FromResult<string?>(null);
    }

    private sealed class StubMergeCopyWorkflowService : IMergeCopyWorkflowService
    {
        public Task OpenOperationAsync(MergeCopyLaunchRequest request) => Task.CompletedTask;
        public Task ShowPendingChangelistAsync(string changeId) => Task.CompletedTask;
    }

    private sealed class StubResolveWorkflowService : IResolveWorkflowService
    {
        public Task ShowResolveToolForFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) =>
            Task.CompletedTask;

        public Task ShowResolveToolForChangesAsync(IReadOnlyList<string> changeIds) => Task.CompletedTask;
    }

    private sealed class StubBranchService : IBranchService
    {
        public IReadOnlyList<BranchRecord> ListBranchesResult { get; set; } = [];
        public BranchSpecRecord? GetBranchSpecResult { get; set; }
        public SpecSaveResult SaveResult { get; set; } = new() { Success = true, Message = "ok" };
        public BranchSpecRecord? SavedSpec { get; private set; }
        public bool DeleteResult { get; set; } = true;
        public IReadOnlyList<InterchangeRecord> InterchangesResult { get; set; } = [];
        public IReadOnlyList<IntegratedRecord> IntegratedResult { get; set; } = [];
        public IReadOnlyList<IntegratePreviewRecord> PreviewResult { get; set; } = [];
        public IstatRecord? IstatResult { get; set; }

        public Task<IReadOnlyList<BranchRecord>> ListBranchesAsync(
            string? nameFilter = null, string? ownerFilter = null, int maxResults = 0, CancellationToken ct = default)
            => Task.FromResult(ListBranchesResult);

        public Task<BranchSpecRecord?> GetBranchSpecAsync(string branchName, CancellationToken ct = default)
            => Task.FromResult(GetBranchSpecResult);

        public Task<SpecSaveResult> SaveBranchSpecAsync(BranchSpecRecord spec, CancellationToken ct = default)
        {
            SavedSpec = spec;
            return Task.FromResult(SaveResult);
        }

        public Task<bool> DeleteBranchSpecAsync(string branchName, CancellationToken ct = default)
            => Task.FromResult(DeleteResult);

        public Task<IReadOnlyList<InterchangeRecord>> GetInterchangesAsync(
            string branchName, bool reverse = false, int maxResults = 0, CancellationToken ct = default)
            => Task.FromResult(InterchangesResult);

        public Task<IReadOnlyList<InterchangeRecord>> GetInterchangesByPathAsync(
            string fromPath, string toPath, int maxResults = 0, CancellationToken ct = default)
            => Task.FromResult(InterchangesResult);

        public Task<IReadOnlyList<IntegratedRecord>> GetIntegrationHistoryAsync(
            string filePathOrPattern, CancellationToken ct = default)
            => Task.FromResult(IntegratedResult);

        public Task<IReadOnlyList<IntegratePreviewRecord>> PreviewIntegrateAsync(
            string branchName, bool reverse = false, string? targetChangelist = null, CancellationToken ct = default)
            => Task.FromResult(PreviewResult);

        public Task<IstatRecord?> GetStreamIntegrationStatusAsync(
            string streamPath, CancellationToken ct = default)
            => Task.FromResult(IstatResult);

        public IReadOnlyList<BranchDiffEntry> BranchDiffResult { get; set; } = [];

        public Task<IReadOnlyList<BranchDiffEntry>> GetBranchDiffSummaryAsync(
            string branchSpec, bool reverse = false, CancellationToken ct = default)
            => Task.FromResult(BranchDiffResult);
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

    private sealed class StubNotificationService : INotificationService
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
