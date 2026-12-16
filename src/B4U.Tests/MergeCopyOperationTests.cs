using System.Reactive.Linq;
using System.Text.Json;
using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using B4U.Models.MergeCopy;
using B4U.Perforce;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.Tests.Stubs;
using B4U.ViewModels.Tools.MergeCopy;
using B4U.Views.Tools.MergeCopy;
using ReactiveUI;
using Serilog;

namespace B4U.Tests;

public sealed class MergeCopyOperationTests
{
    private static readonly ILogger Logger = new LoggerConfiguration().CreateLogger();

    [AvaloniaFact]
    public async Task LoadAsync_ReversedRequestDisplaysReversedMappings()
    {
        var branchService = CreateBranchService();
        MergeCopyOperationViewModel viewModel = CreateViewModel(branchService);

        await viewModel.LoadAsync(new MergeCopyLaunchRequest
        {
            BranchSpec = "main-to-dev",
            OperationType = MergeOperationType.Integrate,
            Reverse = true
        });

        MergeMappingRowViewModel mapping = Assert.Single(viewModel.Mappings);
        Assert.Equal("//depot/dev/...", mapping.SourcePath);
        Assert.Equal("//depot/main/...", mapping.TargetPath);
        Assert.True(viewModel.Reverse);
        Assert.True(viewModel.SourcePathPicker.IsReadOnly);
        Assert.True(viewModel.TargetPathPicker.IsReadOnly);
        Assert.False(viewModel.CanExecuteOperation);
    }

    [AvaloniaFact]
    public void OperationView_CreatesWithCompiledBindings()
    {
        MergeCopyOperationViewModel viewModel = CreateViewModel(CreateBranchService());
        var view = new MergeCopyOperationView
        {
            DataContext = viewModel
        };

        Assert.Same(viewModel, view.DataContext);
    }

    [AvaloniaFact]
    public async Task Preview_CurrentResultEnablesExecutionAndDraftChangeInvalidatesIt()
    {
        var branchService = CreateBranchService();
        var operationService = new RecordingMergeOperationService
        {
            PreviewResult = new MergeOperationResult
            {
                Success = true,
                PreviewFiles =
                [
                    new IntegratePreviewRecord
                    {
                        DepotFile = "//depot/dev/a.cs",
                        FromFile = "//depot/main/a.cs",
                        Action = "integrate"
                    }
                ]
            }
        };
        MergeCopyOperationViewModel viewModel = CreateViewModel(branchService, operationService);
        await viewModel.LoadAsync(new MergeCopyLaunchRequest
        {
            BranchSpec = "main-to-dev",
            OperationType = MergeOperationType.Integrate
        });

        await viewModel.PreviewCommand.Execute();

        Assert.True(viewModel.HasPreview);
        Assert.True(viewModel.CanExecuteOperation);
        Assert.Single(viewModel.PreviewFiles);

        viewModel.Reverse = true;

        Assert.False(viewModel.HasPreview);
        Assert.False(viewModel.CanExecuteOperation);
        Assert.Empty(viewModel.PreviewFiles);
    }

    [AvaloniaFact]
    public async Task DirectPathDraft_SwapsPathsAndBuildsPathRequest()
    {
        var operationService = new RecordingMergeOperationService();
        MergeCopyOperationViewModel viewModel = CreateViewModel(CreateBranchService(), operationService);
        await viewModel.LoadAsync(new MergeCopyLaunchRequest
        {
            SourcePath = "//depot/main/...",
            TargetPath = "//depot/dev/...",
            OperationType = MergeOperationType.Copy
        });

        viewModel.SwapDirectionCommand.Execute().Subscribe();
        await viewModel.PreviewCommand.Execute();

        Assert.False(viewModel.IsUsingBranchMapping);
        Assert.False(viewModel.SourcePathPicker.IsReadOnly);
        Assert.False(viewModel.TargetPathPicker.IsReadOnly);
        Assert.Equal("//depot/dev/...", viewModel.SourcePath);
        Assert.Equal("//depot/main/...", viewModel.TargetPath);
        Assert.NotNull(operationService.PreviewedRequest);
        Assert.Null(operationService.PreviewedRequest.BranchSpec);
        Assert.Equal("//depot/dev/...", operationService.PreviewedRequest.FromPath);
        Assert.Equal("//depot/main/...", operationService.PreviewedRequest.ToPath);
    }

    [AvaloniaFact]
    public async Task Execute_UsesPreviewedDraftAndEnablesPendingAndResolveHandoffs()
    {
        var branchService = CreateBranchService();
        var operationService = new RecordingMergeOperationService
        {
            PreviewResult = new MergeOperationResult
            {
                Success = true,
                PreviewFiles = [new IntegratePreviewRecord { DepotFile = "//depot/dev/a.cs" }]
            },
            ExecuteResult = new MergeOperationResult
            {
                Success = true,
                FilesAffected = 1
            }
        };
        var workflow = new RecordingMergeCopyWorkflowService();
        var resolve = new RecordingResolveWorkflowService();
        MergeCopyOperationViewModel viewModel = CreateViewModel(
            branchService,
            operationService,
            workflow: workflow,
            resolve: resolve);
        await viewModel.LoadAsync(new MergeCopyLaunchRequest
        {
            BranchSpec = "main-to-dev",
            OperationType = MergeOperationType.Integrate,
            Reverse = true,
            TargetChangelist = "123"
        });
        await viewModel.PreviewCommand.Execute();

        await viewModel.ExecuteCommand.Execute();
        await viewModel.OpenPendingChangelistCommand.Execute();
        await viewModel.OpenResolveCommand.Execute();

        Assert.NotNull(operationService.ExecutedRequest);
        Assert.Equal("main-to-dev", operationService.ExecutedRequest.BranchSpec);
        Assert.Equal(MergeOperationType.Integrate, operationService.ExecutedRequest.Type);
        Assert.True(operationService.ExecutedRequest.Reverse);
        Assert.Equal("123", operationService.ExecutedRequest.TargetChangelist);
        Assert.True(viewModel.HasExecutionResult);
        Assert.True(viewModel.ExecutionSucceeded);
        Assert.True(viewModel.CanOpenResolve);
        Assert.Equal("123", workflow.PendingChangeId);
        Assert.Equal(["123"], resolve.ChangeIds);
    }

    [AvaloniaFact]
    public async Task Execute_UnresolvedFilesShowsWarningInsteadOfSuccess()
    {
        var operationService = new RecordingMergeOperationService
        {
            PreviewResult = new MergeOperationResult
            {
                Success = true,
                PreviewFiles = [new IntegratePreviewRecord { DepotFile = "//depot/dev/a.cs" }]
            },
            ExecuteResult = new MergeOperationResult
            {
                Success = true,
                FilesAffected = 2,
                FilesNeedingResolve = 2
            }
        };
        var notifications = new StubNotificationService();
        MergeCopyOperationViewModel viewModel = CreateViewModel(
            CreateBranchService(),
            operationService,
            notifications: notifications);
        await viewModel.LoadAsync(new MergeCopyLaunchRequest
        {
            BranchSpec = "main-to-dev",
            OperationType = MergeOperationType.Integrate,
            TargetChangelist = "123"
        });
        await viewModel.PreviewCommand.Execute();

        await viewModel.ExecuteCommand.Execute();

        Assert.Equal("Resolve Required", notifications.WarningTitle);
        Assert.Contains("2 files still need to be resolved", notifications.WarningMessage);
        Assert.Equal(0, notifications.SuccessCount);
        Assert.True(viewModel.CanOpenResolve);
    }

    [Fact]
    public async Task MergeOperationService_CopyPreviewBuildsBranchArguments()
    {
        var perforce = new RecordingPerforceService();
        var service = new MergeOperationService(perforce, Logger);

        MergeOperationResult result = await service.PreviewAsync(new MergeOperationRequest
        {
            Type = MergeOperationType.Copy,
            BranchSpec = "main-to-dev",
            Reverse = true,
            TargetChangelist = "123"
        });

        Assert.True(result.Success);
        Assert.Equal("copy", perforce.Command);
        Assert.Equal(["-n", "-c", "123", "-b", "main-to-dev", "-r"], perforce.Arguments);
    }

    [Fact]
    public async Task MergeOperationService_IntegrateExecutionBuildsBranchArguments()
    {
        var perforce = new RecordingPerforceService
        {
            RawResult = "//depot/dev/a.cs#1 - integrate from //depot/main/a.cs#1"
        };
        var service = new MergeOperationService(perforce, Logger);

        MergeOperationResult result = await service.ExecuteAsync(new MergeOperationRequest
        {
            Type = MergeOperationType.Integrate,
            BranchSpec = "main-to-dev",
            Reverse = true,
            TargetChangelist = "123"
        });

        Assert.True(result.Success);
        Assert.Equal("integrate", perforce.Command);
        Assert.Equal(["-c", "123", "-b", "main-to-dev", "-r"], perforce.Arguments);
    }

    [Fact]
    public async Task MergeOperationService_IntegrateExecutionQueriesRemainingUnresolvedFiles()
    {
        using JsonDocument unresolvedRecord = JsonDocument.Parse(
            """{"depotFile":"//depot/dev/a.cs","change":"123","unresolved":"1"}""");
        var perforce = new RecordingPerforceService
        {
            RawResult = "//depot/dev/a.cs#1 - integrate from //depot/main/a.cs#1",
            RecordsResult = [unresolvedRecord.RootElement.Clone()]
        };
        var service = new MergeOperationService(perforce, Logger);

        MergeOperationResult result = await service.ExecuteAsync(new MergeOperationRequest
        {
            Type = MergeOperationType.Integrate,
            BranchSpec = "main-to-dev",
            TargetChangelist = "123"
        });

        Assert.True(result.Success);
        Assert.Equal(1, result.FilesNeedingResolve);
        Assert.Equal("fstat", perforce.RecordsCommand);
        Assert.Contains("-Rcu", perforce.RecordsArguments);
        Assert.Contains("123", perforce.RecordsArguments);
    }

    [Fact]
    public async Task MergeOperationService_PathPreviewBuildsPathArguments()
    {
        var perforce = new RecordingPerforceService();
        var service = new MergeOperationService(perforce, Logger);

        MergeOperationResult result = await service.PreviewAsync(new MergeOperationRequest
        {
            Type = MergeOperationType.Integrate,
            FromPath = "//depot/main/...",
            ToPath = "//depot/dev/...",
            TargetChangelist = "123"
        });

        Assert.True(result.Success);
        Assert.Equal("integrate", perforce.Command);
        Assert.Equal(["-n", "-c", "123", "//depot/main/...", "//depot/dev/..."], perforce.Arguments);
    }

    private static StubBranchService CreateBranchService() =>
        new()
        {
            Spec = new BranchSpecRecord
            {
                Branch = "main-to-dev",
                ViewText = "//depot/main/... //depot/dev/..."
            }
        };

    private static MergeCopyOperationViewModel CreateViewModel(
        IBranchService branchService,
        IMergeOperationService? operationService = null,
        IMergeCopyWorkflowService? workflow = null,
        IResolveWorkflowService? resolve = null,
        INotificationService? notifications = null)
    {
        return new MergeCopyOperationViewModel(
            Logger,
            branchService,
            operationService ?? new RecordingMergeOperationService(),
            new StubPendingChangelistPicker(),
            workflow ?? new RecordingMergeCopyWorkflowService(),
            resolve ?? new RecordingResolveWorkflowService(),
            notifications ?? new StubNotificationService(),
            new StubDepotPathSuggestionService());
    }

    private sealed class RecordingMergeOperationService : IMergeOperationService
    {
        public MergeOperationResult PreviewResult { get; set; } =
            new() { Success = true };
        public MergeOperationResult ExecuteResult { get; set; } =
            new() { Success = true };
        public MergeOperationRequest? ExecutedRequest { get; private set; }
        public MergeOperationRequest? PreviewedRequest { get; private set; }

        public Task<MergeOperationResult> ExecuteAsync(
            MergeOperationRequest request,
            CancellationToken ct = default)
        {
            ExecutedRequest = request;
            return Task.FromResult(ExecuteResult);
        }

        public Task<MergeOperationResult> PreviewAsync(
            MergeOperationRequest request,
            CancellationToken ct = default)
        {
            PreviewedRequest = request;
            return Task.FromResult(PreviewResult);
        }
    }

    private sealed class RecordingPerforceService : PerforceService
    {
        public RecordingPerforceService()
            : base(MergeCopyOperationTests.Logger)
        {
        }

        public string Command { get; private set; } = string.Empty;
        public IReadOnlyList<string> Arguments { get; private set; } = [];
        public string RecordsCommand { get; private set; } = string.Empty;
        public IReadOnlyList<string> RecordsArguments { get; private set; } = [];
        public string? RawResult { get; init; }
        public IReadOnlyList<JsonElement> RecordsResult { get; init; } = [];

        public override Task<IReadOnlyList<JsonElement>> RunRecordsAsync(
            string command,
            IReadOnlyList<string> args,
            CancellationToken cancellationToken)
        {
            RecordsCommand = command;
            RecordsArguments = args;
            if (string.IsNullOrEmpty(Command))
            {
                Command = command;
                Arguments = args;
            }

            return Task.FromResult(RecordsResult);
        }

        public override Task<string?> RunRawAsync(
            string command,
            IReadOnlyList<string> args,
            CancellationToken cancellationToken)
        {
            Command = command;
            Arguments = args;
            return Task.FromResult(RawResult);
        }
    }

    private sealed class StubBranchService : IBranchService
    {
        public BranchSpecRecord? Spec { get; init; }

        public Task<IReadOnlyList<BranchRecord>> ListBranchesAsync(
            string? nameFilter = null,
            string? ownerFilter = null,
            int maxResults = 500,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<BranchRecord>>([]);

        public Task<BranchSpecRecord?> GetBranchSpecAsync(string name, CancellationToken ct = default) =>
            Task.FromResult(Spec);

        public Task<SpecSaveResult> SaveBranchSpecAsync(BranchSpecRecord spec, CancellationToken ct = default) =>
            Task.FromResult(new SpecSaveResult { Success = true });

        public Task<bool> DeleteBranchSpecAsync(string name, CancellationToken ct = default) =>
            Task.FromResult(true);

        public Task<IReadOnlyList<InterchangeRecord>> GetInterchangesAsync(
            string branchSpec, bool reverse = false, int maxResults = 200, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<InterchangeRecord>>([]);

        public Task<IReadOnlyList<InterchangeRecord>> GetInterchangesByPathAsync(
            string fromPath, string toPath, int maxResults = 200, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<InterchangeRecord>>([]);

        public Task<IReadOnlyList<IntegratedRecord>> GetIntegrationHistoryAsync(
            string depotPath, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<IntegratedRecord>>([]);

        public Task<IReadOnlyList<IntegratePreviewRecord>> PreviewIntegrateAsync(
            string branchSpec, bool reverse = false, string? targetChangelist = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<IntegratePreviewRecord>>([]);

        public Task<IstatRecord?> GetStreamIntegrationStatusAsync(
            string stream, CancellationToken ct = default) =>
            Task.FromResult<IstatRecord?>(null);

        public Task<IReadOnlyList<BranchDiffEntry>> GetBranchDiffSummaryAsync(
            string branchSpec, bool reverse = false, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<BranchDiffEntry>>([]);
    }

    private sealed class StubPendingChangelistPicker : IPendingChangelistPicker
    {
        public Task<string?> PickAsync(string title, string confirmText, string? preferredChangeId = null) =>
            Task.FromResult<string?>(null);
    }

    private sealed class RecordingMergeCopyWorkflowService : IMergeCopyWorkflowService
    {
        public string? PendingChangeId { get; private set; }
        public Task OpenOperationAsync(MergeCopyLaunchRequest request) => Task.CompletedTask;

        public Task ShowPendingChangelistAsync(string changeId)
        {
            PendingChangeId = changeId;
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingResolveWorkflowService : IResolveWorkflowService
    {
        public IReadOnlyList<string> ChangeIds { get; private set; } = [];

        public Task ShowResolveToolForFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) =>
            Task.CompletedTask;

        public Task ShowResolveToolForChangesAsync(IReadOnlyList<string> changeIds)
        {
            ChangeIds = changeIds;
            return Task.CompletedTask;
        }
    }

    private sealed class StubNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public string? WarningMessage { get; private set; }
        public string? WarningTitle { get; private set; }
        public int SuccessCount { get; private set; }
        public Interaction<Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null)
        {
            SuccessCount++;
            return Task.CompletedTask;
        }
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null)
        {
            WarningMessage = message;
            WarningTitle = title;
            return Task.CompletedTask;
        }
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }
}
