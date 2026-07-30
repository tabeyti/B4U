using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using B4U.Models.MergeCopy;
using B4U.Perforce.Records;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Tools.MergeCopy;

/// <summary>
/// Preview-first editor for a classic branch mapping integrate or copy operation.
/// </summary>
public partial class MergeCopyOperationViewModel : ViewModelBase
{
    private readonly ILogger _logger;
    private readonly IBranchService _branchService;
    private readonly IMergeOperationService _mergeOperationService;
    private readonly IPendingChangelistPicker _pendingChangelistPicker;
    private readonly IMergeCopyWorkflowService _workflowService;
    private readonly IResolveWorkflowService _resolveWorkflowService;
    private readonly INotificationService _notificationService;
    private BranchSpecRecord? _branchSpec;
    private bool _isLoadingRequest;

    /// <summary>
    /// Gets the supported classic branch operation types.
    /// </summary>
    public IReadOnlyList<MergeOperationType> OperationTypes { get; } =
        [MergeOperationType.Integrate, MergeOperationType.Copy];

    /// <summary>
    /// Gets the source-to-target mappings in the currently selected direction.
    /// </summary>
    public ObservableCollection<MergeMappingRowViewModel> Mappings { get; } = [];

    /// <summary>
    /// Gets the structured affected-file preview.
    /// </summary>
    public ObservableCollection<IntegratePreviewRecord> PreviewFiles { get; } = [];

    /// <summary>
    /// Gets the structured preview grid source.
    /// </summary>
    public FlatTreeDataGridSource<IntegratePreviewRecord> PreviewSource { get; }

    [Reactive] private string _branchName = string.Empty;
    [Reactive] private MergeOperationType _operationType = MergeOperationType.Integrate;
    [Reactive] private bool _reverse;
    [Reactive] private string? _targetChangelist;
    [Reactive] private bool _isLoading;
    [Reactive] private bool _hasPreview;
    [Reactive] private bool _canExecuteOperation;
    [Reactive] private bool _hasExecutionResult;
    [Reactive] private bool _executionSucceeded;
    [Reactive] private string _statusMessage = "Configure the operation, then preview the affected files.";
    [Reactive] private string? _errorMessage;

    /// <summary>
    /// Gets the changelist label shown in the operation editor.
    /// </summary>
    public string TargetChangelistLabel => string.IsNullOrWhiteSpace(TargetChangelist)
        ? "Default changelist"
        : $"Changelist {TargetChangelist}";

    /// <summary>
    /// Gets the primary execution button text.
    /// </summary>
    public string ExecuteButtonText => OperationType == MergeOperationType.Copy
        ? "Run Copy"
        : "Run Integrate";

    /// <summary>
    /// Gets a value indicating whether Resolve handoff applies to the completed operation.
    /// </summary>
    public bool CanOpenResolve =>
        HasExecutionResult && ExecutionSucceeded && OperationType == MergeOperationType.Integrate;

    /// <summary>
    /// Initializes a new instance of the <see cref="MergeCopyOperationViewModel"/> class.
    /// </summary>
    public MergeCopyOperationViewModel(
        ILogger logger,
        IBranchService branchService,
        IMergeOperationService mergeOperationService,
        IPendingChangelistPicker pendingChangelistPicker,
        IMergeCopyWorkflowService workflowService,
        IResolveWorkflowService resolveWorkflowService,
        INotificationService notificationService)
    {
        _logger = logger;
        _branchService = branchService;
        _mergeOperationService = mergeOperationService;
        _pendingChangelistPicker = pendingChangelistPicker;
        _workflowService = workflowService;
        _resolveWorkflowService = resolveWorkflowService;
        _notificationService = notificationService;

        PreviewSource = new FlatTreeDataGridSource<IntegratePreviewRecord>(PreviewFiles)
        {
            Columns =
            {
                new TextColumn<IntegratePreviewRecord, string>(
                    "Target file", file => file.DepotFile, width: new GridLength(2, GridUnitType.Star)),
                new TextColumn<IntegratePreviewRecord, string>(
                    "Action", file => file.Action, width: new GridLength(140)),
                new TextColumn<IntegratePreviewRecord, string>(
                    "Source file", file => file.FromFile, width: new GridLength(2, GridUnitType.Star))
            }
        };

        this.WhenAnyValue(
                viewModel => viewModel.OperationType,
                viewModel => viewModel.Reverse,
                viewModel => viewModel.TargetChangelist)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(ExecuteButtonText));
                this.RaisePropertyChanged(nameof(TargetChangelistLabel));
                this.RaisePropertyChanged(nameof(CanOpenResolve));
                RebuildMappings();
                InvalidatePreview();
            });

        this.WhenAnyValue(
                viewModel => viewModel.HasExecutionResult,
                viewModel => viewModel.ExecutionSucceeded)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(CanOpenResolve)));
    }

    /// <summary>
    /// Loads an operation draft and its branch mapping.
    /// </summary>
    public async Task LoadAsync(MergeCopyLaunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.OperationType == MergeOperationType.Merge)
        {
            throw new ArgumentException("Classic branch mappings support Integrate and Copy.", nameof(request));
        }

        IsLoading = true;
        ErrorMessage = null;
        try
        {
            BranchSpecRecord? spec = await _branchService.GetBranchSpecAsync(request.BranchSpec);
            if (spec == null)
            {
                ErrorMessage = $"Branch mapping '{request.BranchSpec}' was not found.";
                ResetPreviewState();
                return;
            }

            _isLoadingRequest = true;
            _branchSpec = spec;
            BranchName = spec.Branch;
            OperationType = request.OperationType;
            Reverse = request.Reverse;
            TargetChangelist = NormalizeChangelist(request.TargetChangelist);
            _isLoadingRequest = false;

            RebuildMappings();
            ResetPreviewState();
            StatusMessage = "Review the direction and changelist, then preview the affected files.";
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load merge/copy operation for {BranchSpec}", request.BranchSpec);
            ErrorMessage = ex.Message;
            ResetPreviewState();
        }
        finally
        {
            _isLoadingRequest = false;
            IsLoading = false;
        }
    }

    /// <summary>
    /// Clears the active operation.
    /// </summary>
    public void Reset()
    {
        _branchSpec = null;
        BranchName = string.Empty;
        Mappings.Clear();
        TargetChangelist = null;
        Reverse = false;
        OperationType = MergeOperationType.Integrate;
        ErrorMessage = null;
        StatusMessage = "Configure the operation, then preview the affected files.";
        ResetPreviewState();
    }

    [ReactiveCommand]
    private void ReverseDirection()
    {
        Reverse = !Reverse;
    }

    [ReactiveCommand]
    private async Task ChooseChangelist()
    {
        string? selected = await _pendingChangelistPicker.PickAsync(
            "Choose Integration Changelist",
            "Use Changelist",
            TargetChangelist);
        if (selected != null)
        {
            TargetChangelist = NormalizeChangelist(selected);
        }
    }

    [ReactiveCommand]
    private void UseDefaultChangelist()
    {
        TargetChangelist = null;
    }

    [ReactiveCommand]
    private async Task Preview()
    {
        ErrorMessage = null;
        IsLoading = true;
        try
        {
            MergeOperationResult result = await _mergeOperationService.PreviewAsync(BuildRequest());
            PreviewFiles.Clear();
            foreach (IntegratePreviewRecord file in result.PreviewFiles)
            {
                PreviewFiles.Add(file);
            }

            HasPreview = result.Success;
            CanExecuteOperation = result.Success && result.PreviewFiles.Count > 0;
            HasExecutionResult = false;
            ExecutionSucceeded = false;
            ErrorMessage = result.ErrorMessage;
            StatusMessage = result.Success
                ? result.PreviewFiles.Count == 0
                    ? "Preview is current. No files need to be opened."
                    : $"{result.PreviewFiles.Count} file(s) will be opened by this operation."
                : "Preview failed.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Preview cancelled.";
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to preview {OperationType} for {BranchSpec}", OperationType, BranchName);
            ErrorMessage = ex.Message;
            StatusMessage = "Preview failed.";
            ResetPreviewState();
        }
        finally
        {
            IsLoading = false;
        }
    }

    [ReactiveCommand]
    private async Task Execute()
    {
        if (!CanExecuteOperation)
        {
            await _notificationService.NotifyWarning(
                "Preview the current operation before executing it.",
                "Merge & Copy");
            return;
        }

        ErrorMessage = null;
        IsLoading = true;
        try
        {
            MergeOperationResult result = await _mergeOperationService.ExecuteAsync(BuildRequest());
            HasExecutionResult = true;
            ExecutionSucceeded = result.Success;
            CanExecuteOperation = false;
            ErrorMessage = result.ErrorMessage;
            StatusMessage = result.Success
                ? $"{ExecuteButtonText} completed for {result.FilesAffected} file(s)."
                : $"{ExecuteButtonText} failed.";

            if (result.Success)
            {
                await _notificationService.NotifySuccess(StatusMessage, "Merge & Copy");
            }
            else
            {
                await _notificationService.NotifyError(
                    result.ErrorMessage ?? "The operation failed.",
                    "Merge & Copy");
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Operation cancelled.";
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to execute {OperationType} for {BranchSpec}", OperationType, BranchName);
            ErrorMessage = ex.Message;
            StatusMessage = "Operation failed.";
            HasExecutionResult = true;
            ExecutionSucceeded = false;
            CanExecuteOperation = false;
        }
        finally
        {
            IsLoading = false;
            this.RaisePropertyChanged(nameof(CanOpenResolve));
        }
    }

    [ReactiveCommand]
    private Task OpenPendingChangelist()
    {
        return _workflowService.ShowPendingChangelistAsync(TargetChangelist ?? "default");
    }

    [ReactiveCommand]
    private Task OpenResolve()
    {
        return _resolveWorkflowService.ShowResolveToolForChangesAsync(
            [TargetChangelist ?? "default"]);
    }

    private MergeOperationRequest BuildRequest()
    {
        return new MergeOperationRequest
        {
            Type = OperationType,
            BranchSpec = BranchName,
            Reverse = Reverse,
            TargetChangelist = TargetChangelist
        };
    }

    private void RebuildMappings()
    {
        Mappings.Clear();
        if (_branchSpec == null)
        {
            return;
        }

        foreach (BranchViewMapping mapping in _branchSpec.ViewMappings)
        {
            Mappings.Add(Reverse
                ? new MergeMappingRowViewModel(mapping.RightPath, mapping.LeftPath, mapping.IsExclusion)
                : new MergeMappingRowViewModel(mapping.LeftPath, mapping.RightPath, mapping.IsExclusion));
        }
    }

    private void InvalidatePreview()
    {
        if (_isLoadingRequest)
        {
            return;
        }

        ResetPreviewState();
        StatusMessage = "Operation changed. Preview again before executing.";
    }

    private void ResetPreviewState()
    {
        PreviewFiles.Clear();
        HasPreview = false;
        CanExecuteOperation = false;
        HasExecutionResult = false;
        ExecutionSucceeded = false;
        this.RaisePropertyChanged(nameof(CanOpenResolve));
    }

    private static string? NormalizeChangelist(string? changeId)
    {
        return string.IsNullOrWhiteSpace(changeId)
            || string.Equals(changeId, "default", StringComparison.OrdinalIgnoreCase)
            ? null
            : changeId.Trim();
    }
}

/// <summary>
/// Displays one branch mapping row in the active operation direction.
/// </summary>
public sealed record MergeMappingRowViewModel(string SourcePath, string TargetPath, bool IsExclusion);
