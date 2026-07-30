using System;
using System.Threading.Tasks;
using B4U.Models.MergeCopy;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Tools.MergeCopy;
using B4U.ViewModels.Tools.Pending;

namespace B4U.Services.Workflows;

/// <summary>
/// Coordinates reusable entry points into the docked Merge &amp; Copy workflow.
/// </summary>
public sealed class MergeCopyWorkflowService : IMergeCopyWorkflowService
{
    private readonly Func<DockFactory> _dockFactoryFactory;
    private readonly Func<MergeCopyToolViewModel> _mergeCopyToolFactory;
    private readonly Func<PendingViewModel> _pendingToolFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="MergeCopyWorkflowService"/> class.
    /// </summary>
    public MergeCopyWorkflowService(
        Func<DockFactory> dockFactoryFactory,
        Func<MergeCopyToolViewModel> mergeCopyToolFactory,
        Func<PendingViewModel> pendingToolFactory)
    {
        _dockFactoryFactory = dockFactoryFactory;
        _mergeCopyToolFactory = mergeCopyToolFactory;
        _pendingToolFactory = pendingToolFactory;
    }

    /// <inheritdoc />
    public async Task OpenOperationAsync(MergeCopyLaunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.BranchSpec))
        {
            throw new ArgumentException("A branch mapping is required.", nameof(request));
        }

        MergeCopyToolViewModel tool = _mergeCopyToolFactory();
        _dockFactoryFactory().ShowTool(tool);
        await tool.ShowBranchAsync(request.BranchSpec);
        await tool.OpenOperationAsync(request);
    }

    /// <inheritdoc />
    public async Task ShowPendingChangelistAsync(string changeId)
    {
        if (string.IsNullOrWhiteSpace(changeId))
        {
            return;
        }

        PendingViewModel pending = _pendingToolFactory();
        _dockFactoryFactory().ShowTool(pending);
        await pending.ShowChangeAsync(changeId);
    }
}
