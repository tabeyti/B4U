using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.MergeCopy;
using B4U.ViewModels.Tools.Streams;
using Serilog;

namespace B4U.Services.Workflows;

/// <summary>
/// Opens Perforce specs from a P4V-style Go To Spec request.
/// </summary>
public sealed class GoToSpecService : IGoToSpecService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly Func<DockFactory> _dockFactoryFactory;
    private readonly Func<MergeCopyToolViewModel> _mergeCopyToolFactory;
    private readonly Func<LabelsToolViewModel> _labelsToolFactory;
    private readonly Func<WorkspacesToolViewModel> _workspacesToolFactory;
    private readonly Func<UsersToolViewModel> _usersToolFactory;
    private readonly Func<StreamsToolViewModel> _streamsToolFactory;

    public GoToSpecService(
        ILogger logger,
        PerforceService perforceService,
        INotificationService notificationService,
        IToolNavigationService toolNavigationService,
        Func<DockFactory> dockFactoryFactory,
        Func<MergeCopyToolViewModel> mergeCopyToolFactory,
        Func<LabelsToolViewModel> labelsToolFactory,
        Func<WorkspacesToolViewModel> workspacesToolFactory,
        Func<UsersToolViewModel> usersToolFactory,
        Func<StreamsToolViewModel> streamsToolFactory)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _toolNavigationService = toolNavigationService;
        _dockFactoryFactory = dockFactoryFactory;
        _mergeCopyToolFactory = mergeCopyToolFactory;
        _labelsToolFactory = labelsToolFactory;
        _workspacesToolFactory = workspacesToolFactory;
        _usersToolFactory = usersToolFactory;
        _streamsToolFactory = streamsToolFactory;
    }

    /// <inheritdoc />
    public async Task GoToSpecAsync(GoToSpecTargetKind targetKind, string specName)
    {
        string name = specName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            await _notificationService.NotifyWarning("Enter a spec name or number.", "Go To Spec");
            return;
        }

        try
        {
            switch (targetKind)
            {
                case GoToSpecTargetKind.Changelist:
                    await OpenChangelistAsync(name);
                    break;
                case GoToSpecTargetKind.Branch:
                    await OpenBranchAsync(name);
                    break;
                case GoToSpecTargetKind.Label:
                    await OpenLabelAsync(name);
                    break;
                case GoToSpecTargetKind.Workspace:
                    await OpenWorkspaceAsync(name);
                    break;
                case GoToSpecTargetKind.User:
                    await OpenUserAsync(name);
                    break;
                case GoToSpecTargetKind.Job:
                    await OpenJobAsync(name);
                    break;
                case GoToSpecTargetKind.Stream:
                    await OpenStreamAsync(name);
                    break;
                default:
                    await _notificationService.NotifyWarning("Unsupported spec type.", "Go To Spec");
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open {SpecKind} spec {SpecName}", targetKind, name);
            await _notificationService.NotifyError(ex, "Failed to open spec", "Go To Spec");
        }
    }

    private async Task OpenChangelistAsync(string changeNumber)
    {
        await _toolNavigationService.OpenSubmittedChangeAsync(changeNumber);
    }

    private async Task OpenBranchAsync(string branchName)
    {
        IReadOnlyList<BranchRecord> branches = await _perforceService.BranchesAsync(branchName, maxResults: 10);
        if (!branches.Any(branch => string.Equals(branch.Branch, branchName, StringComparison.OrdinalIgnoreCase)))
        {
            await NotifyNotFoundAsync("Branch mapping", branchName);
            return;
        }

        MergeCopyToolViewModel tool = _mergeCopyToolFactory();
        _dockFactoryFactory().ShowTool(tool);
        await tool.ShowBranchAsync(branchName);
    }

    private async Task OpenLabelAsync(string labelName)
    {
        IReadOnlyList<LabelRecord> labels = await _perforceService.LabelsAsync(new LabelQuery
        {
            NameFilter = labelName,
            MaxResults = 10
        });

        if (!labels.Any(label => string.Equals(label.Label, labelName, StringComparison.OrdinalIgnoreCase)))
        {
            await NotifyNotFoundAsync("Label", labelName);
            return;
        }

        LabelsToolViewModel tool = _labelsToolFactory();
        _dockFactoryFactory().ShowTool(tool);
        await tool.ShowLabelAsync(labelName);
    }

    private async Task OpenWorkspaceAsync(string workspaceName)
    {
        IReadOnlyList<WorkspaceRecord> workspaces = await _perforceService.WorkspacesAsync(workspaceNameFilter: workspaceName);
        if (!workspaces.Any(workspace => string.Equals(workspace.Client, workspaceName, StringComparison.OrdinalIgnoreCase)))
        {
            await NotifyNotFoundAsync("Workspace", workspaceName);
            return;
        }

        _dockFactoryFactory().ShowTool(_workspacesToolFactory());
        await _toolNavigationService.ShowWorkspaceDetailsAsync(workspaceName);
    }

    private async Task OpenUserAsync(string userName)
    {
        IReadOnlyList<UserRecord> users = await _perforceService.UsersAsync();
        if (!users.Any(user => string.Equals(user.User, userName, StringComparison.OrdinalIgnoreCase)))
        {
            await NotifyNotFoundAsync("User", userName);
            return;
        }

        UsersToolViewModel tool = _usersToolFactory();
        _dockFactoryFactory().ShowTool(tool);
        await tool.ShowForUserAsync(userName);
    }

    private async Task OpenJobAsync(string jobName)
    {
        string? raw = await _perforceService.RunRawAsync("jobs", "-e", $"Job={jobName}");
        if (string.IsNullOrWhiteSpace(raw)
            || !raw.Contains(jobName, StringComparison.OrdinalIgnoreCase))
        {
            await NotifyNotFoundAsync("Job", jobName);
            return;
        }

        await _notificationService.NotifyInfo("Job specs are found, but B4U does not have a job details tool yet.", "Go To Spec");
    }

    private async Task OpenStreamAsync(string streamName)
    {
        StreamSpecRecord? stream = await _perforceService.GetStreamSpecAsync(
            streamName,
            change: null,
            includeInherited: false);
        if (stream is null || !string.Equals(stream.Stream, streamName, StringComparison.OrdinalIgnoreCase))
        {
            await NotifyNotFoundAsync("Stream", streamName);
            return;
        }

        StreamsToolViewModel tool = _streamsToolFactory();
        _dockFactoryFactory().ShowTool(tool);
        await tool.ShowStreamAsync(streamName);
    }

    private Task NotifyNotFoundAsync(string specType, string specName) =>
        _notificationService.NotifyWarning($"{specType} '{specName}' was not found.", "Go To Spec");
}
