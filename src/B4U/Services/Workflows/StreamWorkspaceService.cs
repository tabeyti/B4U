using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace B4U.Services.Workflows;

public sealed class StreamWorkspaceService : IStreamWorkspaceService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly IStreamService _streamService;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly ConnectionManager _connectionManager;
    private readonly UserSettings _userSettings;

    public StreamWorkspaceService(
        ILogger logger,
        PerforceService perforceService,
        IStreamService streamService,
        INotificationService notificationService,
        IDialogService dialogService,
        ConnectionManager connectionManager,
        UserSettings userSettings)
    {
        _logger = logger;
        _perforceService = perforceService;
        _streamService = streamService;
        _notificationService = notificationService;
        _dialogService = dialogService;
        _connectionManager = connectionManager;
        _userSettings = userSettings;
    }

    public async Task<bool> WorkInStreamAsync(StreamRecord stream, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(stream.Stream))
        {
            await _notificationService.NotifyWarning("No stream selected.", "Work in Stream");
            return false;
        }

        WorkInStreamBehavior behavior = _userSettings.StreamWorkspaces.WorkInStreamBehavior;
        if (behavior == WorkInStreamBehavior.Ask)
        {
            bool reuse = await _dialogService.ShowConfirmationAsync(
                $"Reuse current workspace and switch it to {stream.Stream}? Choose No to use/create a different workspace.",
                "Work in Stream");
            behavior = reuse ? WorkInStreamBehavior.ReuseCurrentWorkspace : WorkInStreamBehavior.UseDifferentWorkspace;
        }

        if (behavior == WorkInStreamBehavior.ReuseCurrentWorkspace)
        {
            return await ReuseCurrentWorkspaceAsync(stream, cancellationToken);
        }

        return await UseDifferentWorkspaceAsync(stream, cancellationToken);
    }

    public async Task<bool> CreateWorkspaceForStreamAsync(StreamRecord stream, CancellationToken cancellationToken = default)
    {
        string defaultOwner = _perforceService.User ?? string.Empty;
        string defaultHost = Environment.MachineName;
        WorkspaceEditorDialogResult? dialogResult = await _dialogService.ShowCreateWorkspaceDialogAsync(defaultOwner, defaultHost);
        if (dialogResult?.IsConfirmed != true)
        {
            return false;
        }

        dialogResult.WorkspaceSpec.Stream = stream.Stream;
        WorkspaceSaveResult saveResult = await _perforceService.SaveWorkspaceSpecAsync(dialogResult.WorkspaceSpec, cancellationToken);
        if (!saveResult.Success)
        {
            await _notificationService.NotifyError(saveResult.Message, "New Workspace");
            return false;
        }

        await _notificationService.NotifySuccess(saveResult.Message, "New Workspace");
        return true;
    }

    private async Task<bool> UseDifferentWorkspaceAsync(StreamRecord stream, CancellationToken cancellationToken)
    {
        IReadOnlyList<WorkspaceRecord> workspaceRows = await _perforceService.StreamWorkspacesAsync(stream.Stream, cancellationToken);
        string currentUser = _perforceService.User ?? string.Empty;
        List<WorkspaceRecord> userWorkspaces = workspaceRows
            .Where(w => string.Equals(w.Owner, currentUser, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (userWorkspaces.Count == 1)
        {
            return await _connectionManager.SwitchWorkspaceAsync(userWorkspaces[0].Client);
        }

        if (userWorkspaces.Count == 0)
        {
            bool created = await CreateWorkspaceForStreamAsync(stream, cancellationToken);
            if (!created)
            {
                return false;
            }

            IReadOnlyList<WorkspaceRecord> refreshed = await _perforceService.StreamWorkspacesAsync(stream.Stream, cancellationToken);
            WorkspaceRecord? newest = refreshed
                .Where(w => string.Equals(w.Owner, currentUser, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(w => w.Update)
                .FirstOrDefault();
            if (newest == null)
            {
                return false;
            }

            bool switched = await _connectionManager.SwitchWorkspaceAsync(newest.Client);
            if (switched)
            {
                await _notificationService.NotifySuccess($"Now working in stream {stream.Stream} with workspace {newest.Client}.", "Work in Stream");
            }

            return switched;
        }

        await _notificationService.NotifyWarning(
            $"Multiple workspaces are mapped to {stream.Stream}. Switch to one in Workspaces tool, then retry.",
            "Work in Stream");
        return false;
    }

    private async Task<bool> ReuseCurrentWorkspaceAsync(StreamRecord stream, CancellationToken cancellationToken)
    {
        StreamSwitchRequest request = new()
        {
            Stream = stream.Stream,
            NoSync = _userSettings.StreamWorkspaces.NoSyncOnSwitch,
            AllowUnrelated = _userSettings.StreamWorkspaces.AllowUnrelatedOnSwitch
        };

        string? output = await _streamService.SwitchStreamAsync(request, cancellationToken);
        if (string.IsNullOrWhiteSpace(output)
            || output.Contains("error", StringComparison.OrdinalIgnoreCase)
            || output.Contains("can't", StringComparison.OrdinalIgnoreCase))
        {
            await _notificationService.NotifyError(output ?? "p4 switch failed.", "Work in Stream");
            return false;
        }

        await _notificationService.NotifySuccess($"Switched current workspace to {stream.Stream}.", "Work in Stream");
        return true;
    }
}
