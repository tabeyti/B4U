using Avalonia.Controls;
using Avalonia.Media.Imaging;
using B4U.Common;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.Services.ContextMenus;
using B4U.State;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Svg.Skia;
using Icon = Optris.Icons.Avalonia.Icon;

namespace B4U.Services;

/// <summary>
/// Provides a reusable, context-aware changelist actions context menu.
/// </summary>
public class ChangelistContextMenuService : IChangelistContextMenuService
{
    private readonly IClipboardService _clipboardService;
    private readonly INotificationService _notificationService;
    private readonly IExternalToolService _externalToolService;
    private readonly ConnectionManager _connectionManager;
    private readonly AppState _appState;
    private readonly IToolNavigationService _toolNavigationService;
    private readonly IResolveWorkflowService _resolveWorkflowService;
    private readonly ISubmitWorkflowService _submitWorkflowService;
    private readonly IUndoWorkflowService _undoWorkflowService;
    private readonly ILabelWorkflowService _labelWorkflowService;
    private readonly ISyncWorkflowService _syncWorkflowService;
    private readonly IDiffCoordinatorService _diffCoordinatorService;
    private readonly PerforceService _perforceService;
    private readonly IFileOperationService _fileOperationService;
    private readonly IPendingChangelistPicker _pendingChangelistPicker;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly IContextMenuComposer _contextMenuComposer;

    public ChangelistContextMenuService(
        IClipboardService clipboardService,
        INotificationService notificationService,
        IExternalToolService externalToolService,
        ConnectionManager connectionManager,
        AppState appState,
        IToolNavigationService toolNavigationService,
        IResolveWorkflowService resolveWorkflowService,
        ISubmitWorkflowService submitWorkflowService,
        IUndoWorkflowService undoWorkflowService,
        ILabelWorkflowService labelWorkflowService,
        ISyncWorkflowService syncWorkflowService,
        IDiffCoordinatorService diffCoordinatorService,
        PerforceService perforceService,
        IFileOperationService fileOperationService,
        IPendingChangelistPicker pendingChangelistPicker,
        IRefreshCoordinator refreshCoordinator,
        IContextMenuComposer contextMenuComposer)
    {
        _clipboardService = clipboardService;
        _notificationService = notificationService;
        _externalToolService = externalToolService;
        _connectionManager = connectionManager;
        _appState = appState;
        _toolNavigationService = toolNavigationService;
        _resolveWorkflowService = resolveWorkflowService;
        _submitWorkflowService = submitWorkflowService;
        _undoWorkflowService = undoWorkflowService;
        _labelWorkflowService = labelWorkflowService;
        _syncWorkflowService = syncWorkflowService;
        _diffCoordinatorService = diffCoordinatorService;
        _perforceService = perforceService;
        _fileOperationService = fileOperationService;
        _pendingChangelistPicker = pendingChangelistPicker;
        _refreshCoordinator = refreshCoordinator;
        _contextMenuComposer = contextMenuComposer;
    }

    public MenuFlyout BuildFor(object? contextDataContext, IReadOnlyList<object> selectedItems)
    {
        var flyout = new MenuFlyout
        {
            Placement = PlacementMode.Pointer
        };

        var pendingItems = selectedItems
            .OfType<ChangelistBrowserEntry>()
            .ToList();

        var historyItems = selectedItems
            .OfType<HistoryTreeRowViewModel>()
            .ToList();
        var historyFileItems = selectedItems
            .OfType<FileHistoryRowViewModel>()
            .ToList();
        var revisionGraphItems = selectedItems
            .OfType<RevisionGraphNodeViewModel>()
            .ToList();
        var revisionGraphChanges = selectedItems
            .OfType<long>()
            .Where(change => change > 0)
            .Distinct()
            .ToList();

        switch (contextDataContext)
        {
            case PendingViewModel pendingViewModel:
                AddPendingActions(flyout, pendingViewModel, pendingItems);
                break;

            case HistoryToolViewModel historyViewModel:
                if (historyFileItems.Count > 0)
                {
                    AddHistoryFileActions(flyout, historyViewModel, historyFileItems);
                }
                else
                {
                    AddHistoryActions(flyout, historyViewModel, historyItems);
                }
                break;

            case RevisionGraphToolViewModel revisionGraphViewModel:
                AddRevisionGraphActions(flyout, revisionGraphViewModel, revisionGraphItems, revisionGraphChanges);
                break;
        }

        if (flyout.Items.Count == 0)
        {
            flyout.Items.Add(new MenuItem
            {
                Header = "No actions available",
                IsEnabled = false
            });
        }

        _contextMenuComposer.Apply(flyout, contextDataContext, selectedItems);

        return flyout;
    }

    private void AddPendingActions(
        MenuFlyout flyout,
        PendingViewModel pendingViewModel,
        IReadOnlyList<ChangelistBrowserEntry> selectedItems)
    {
        bool hasAny = selectedItems.Count > 0;
        ChangelistBrowserEntry? first = hasAny ? selectedItems[0] : null;
        bool isViewingOtherUser = pendingViewModel.IsViewingOtherUser;
        bool canManage = hasAny && !isViewingOtherUser;
        bool canCreateReview = first != null && !first.Changelist.HasSwarmReview && !isViewingOtherUser;
        bool canShowReview = first != null && first.Changelist.HasSwarmReview;
        bool canDelete = selectedItems.Any(i => !i.IsDefaultChangelist) && !isViewingOtherUser;
        bool canUngroup = selectedItems.Any(i => i.IsGrouped) && !isViewingOtherUser;
        bool canResolve = selectedItems.Any(i => i.Changelist.HasUnresolved) && !isViewingOtherUser;
        bool canSubmit = selectedItems.Count == 1
            && !isViewingOtherUser
            && CanSubmitPendingChange(selectedItems[0].Changelist);

        AddAction(
            flyout,
            "View Pending Changelist",
            AppIconKeys.ActionViewDetails,
            selectedItems.Count == 1,
            () => ViewPendingChangelistAsync(pendingViewModel, selectedItems),
            commandId: "pending.changelist.view");

        AddAction(
            flyout,
            "Edit Pending Changelist",
            AppIconKeys.ActionEdit,
            selectedItems.Count == 1 && !isViewingOtherUser,
            () => EditPendingChangelistAsync(pendingViewModel, selectedItems),
            commandId: "pending.changelist.edit");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Create Review",
            AppIconKeys.ActionCreateReview,
            canCreateReview,
            async () =>
            {
                if (first != null)
                {
                    await pendingViewModel.CreateReview(first);
                }
            });

        AddAction(
            flyout,
            "Show Code Review",
            AppIconKeys.ActionOpen,
            canShowReview,
            async () =>
            {
                if (first != null)
                {
                    await pendingViewModel.ShowCodeReview(first);
                }
            });

        AddAction(
            flyout,
            "Resolve...",
            AppIconKeys.ActionResolve,
            canResolve,
            () => _resolveWorkflowService.ShowResolveToolForChangesAsync(
                selectedItems
                    .Where(item => item.Changelist.HasUnresolved)
                    .Select(item => item.Changelist.Change)
                    .ToList()));

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Shelve all files",
            AppIconKeys.ActionShelve,
            canManage,
            () => ForEachSelectedPendingAsync(selectedItems, pendingViewModel.ShelveAllFiles),
            "AppBrush.Status.Shelved",
            commandId: "pending.changelist.shelveAll");

        AddAction(
            flyout,
            "Move All Files to Another Changelist...",
            AppIconKeys.ActionSwitch,
            selectedItems.Count == 1
                && !isViewingOtherUser
                && selectedItems[0].Changelist.HasOpened,
            () => MoveAllFilesToAnotherChangelistAsync(pendingViewModel, selectedItems),
            commandId: "pending.changelist.moveAllFilesToChangelist");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Revert all unchanged files",
            AppIconKeys.ActionRevertUnchanged,
            canManage,
            () => ForEachSelectedPendingAsync(selectedItems, pendingViewModel.RevertAllUnchangedFiles),
            commandId: "pending.changelist.revertUnchangedAll");

        AddAction(
            flyout,
            "Revert all files",
            AppIconKeys.ActionRevert,
            canManage,
            () => ForEachSelectedPendingAsync(selectedItems, pendingViewModel.RevertAllFiles),
            commandId: "pending.changelist.revertAll");

        AddAction(
            flyout,
            "Delete all shelved files",
            AppIconKeys.ActionClear,
            canManage,
            () => ForEachSelectedPendingAsync(selectedItems, pendingViewModel.DeleteAllShelvedFiles),
            "AppBrush.Danger",
            "AppBrush.Danger",
            "pending.changelist.deleteShelvedAll");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Refresh Pending Changelist",
            AppIconKeys.ActionSync,
            selectedItems.Count == 1,
            () => RefreshPendingChangelistAsync(pendingViewModel, selectedItems),
            commandId: "pending.refreshChangelist");

        AddAction(
            flyout,
            "Refresh All Pending Changelists",
            AppIconKeys.ActionSync,
            !isViewingOtherUser,
            () => RefreshAllPendingChangelistsAsync(pendingViewModel),
            commandId: "pending.refreshAll");

        AddAction(
            flyout,
            "Copy Pending Changelist Number",
            AppIconKeys.ActionCopy,
            hasAny,
            () => CopyPendingChangeNumbersAsync(selectedItems),
            commandId: "pending.changelist.copyNumber");

        AddSeparator(flyout);

        AddSubmitAction(flyout, canSubmit, selectedItems);

        AddAction(
            flyout,
            "Delete changelist",
            AppIconKeys.ActionDelete,
            canDelete,
            () => DeletePendingChangesAsync(pendingViewModel, selectedItems),
            iconForegroundResourceKey: "AppBrush.Danger",
            foregroundResourceKey: "AppBrush.Danger");

        AddAction(
            flyout,
            "Ungroup change",
            AppIconKeys.ActionUngroup,
            canUngroup,
            () => UngroupPendingChangesAsync(pendingViewModel, selectedItems),
            commandId: "pending.changelist.ungroup");

        // Add external tools for PendingChangelist context
        AddExternalTools(flyout, ExternalToolContext.PendingChangelist, selectedItems);
    }

    private async Task MoveAllFilesToAnotherChangelistAsync(
        PendingViewModel pendingViewModel,
        IReadOnlyList<ChangelistBrowserEntry> selectedItems)
    {
        if (selectedItems.Count != 1)
        {
            return;
        }

        string sourceChangeId = selectedItems[0].Changelist.Change;
        if (string.IsNullOrWhiteSpace(sourceChangeId))
        {
            return;
        }

        string? targetChangeId = await _pendingChangelistPicker.PickAsync(
            "Move All Files to Another Changelist",
            "Move",
            sourceChangeId);
        if (string.IsNullOrWhiteSpace(targetChangeId)
            || string.Equals(sourceChangeId, targetChangeId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        IReadOnlyList<OpenedFileRecord> openedFiles = await _perforceService.OpenedAsync(sourceChangeId);
        IReadOnlyList<string> depotFiles = openedFiles
            .Select(file => file.DepotFile)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (depotFiles.Count == 0)
        {
            await _notificationService.NotifyInfo(
                $"CL {sourceChangeId} has no opened files to move.",
                "Move Files");
            return;
        }

        CommandResult result = await _fileOperationService.ReopenFilesToChangeAsync(
            depotFiles,
            targetChangeId,
            sourceChangeId);
        if (!result.Success)
        {
            await _notificationService.NotifyWarning(result.Message ?? "Move failed.", "Move Files");
            return;
        }

        await _refreshCoordinator.ApplyRefreshPlanAsync(result.Refresh);
    }

    internal static bool CanSubmitPendingChange(PendingChangeViewModel change)
    {
        if (change.IsDefaultChangelist || string.Equals(change.Change, "0", StringComparison.Ordinal))
        {
            return false;
        }

        if (!change.HasOpened)
        {
            return false;
        }

        if (change.HasUnresolved || change.HasOutOfDate)
        {
            return false;
        }

        return true;
    }

    private void AddHistoryActions(
        MenuFlyout flyout,
        HistoryToolViewModel historyViewModel,
        IReadOnlyList<HistoryTreeRowViewModel> selectedItems)
    {
        bool hasAny = selectedItems.Count > 0;

        AddAction(
            flyout,
            "View Submitted Changelist",
            AppIconKeys.ActionViewDetails,
            hasAny,
            () => OpenSubmittedChangesAsync(historyViewModel, selectedItems),
            commandId: "history.changelist.view");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Undo Changes...",
            AppIconKeys.ActionRevert,
            CanUndoSubmittedChange(selectedItems),
            async () =>
            {
                if (selectedItems.Count == 1)
                {
                    await _undoWorkflowService.ShowChangeUndoDialogAsync(selectedItems[0].ChangeRecord);
                }
            },
            iconForegroundResourceKey: "AppBrush.Danger",
            foregroundResourceKey: "AppBrush.Danger",
            commandId: "history.changelist.undo");

        AddAction(
            flyout,
            "Tag with Label...",
            AppIconKeys.ToolLabels,
            selectedItems.Count == 1 && !string.IsNullOrWhiteSpace(selectedItems[0].Change),
            async () =>
            {
                if (selectedItems.Count == 1)
                {
                    string changeId = selectedItems[0].Change;
                    IReadOnlyList<DescribeRecord> describe = await _perforceService.DescribeAsync([changeId], int.MaxValue);
                    IReadOnlyList<string> fileSpecs = describe
                        .SelectMany(record => record.Files)
                        .Where(file => !string.IsNullOrWhiteSpace(file.DepotFile) && !string.IsNullOrWhiteSpace(file.Rev))
                        .Select(file => $"{file.DepotFile}@{changeId},{changeId}")
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    await _labelWorkflowService.TagWithLabelAsync(new Workflows.LabelTagSource
                    {
                        SourceDescription = $"History changelist {changeId}",
                        FileSpecs = fileSpecs,
                        AllowedOperations = [ViewModels.Dialogs.LabelTagOperationKind.TagSubmittedChangelistFiles, ViewModels.Dialogs.LabelTagOperationKind.RemoveSelectedFilesFromLabel],
                        DefaultOperation = ViewModels.Dialogs.LabelTagOperationKind.TagSubmittedChangelistFiles
                    });
                }
            },
            commandId: "history.changelist.label.tag");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Copy Submitted Changelist Number",
            AppIconKeys.ActionCopy,
            hasAny,
            () => CopyHistoryChangesAsync(selectedItems),
            commandId: "history.changelist.copy");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Refresh Folder History",
            AppIconKeys.ActionSync,
            true,
            () => RefreshHistoryAsync(historyViewModel),
            commandId: "history.refreshFolder");

        // Add external tools for HistoryGrid context
        AddExternalTools(flyout, ExternalToolContext.HistoryGrid, selectedItems);
    }

    private void AddRevisionGraphActions(
        MenuFlyout flyout,
        RevisionGraphToolViewModel revisionGraphViewModel,
        IReadOnlyList<RevisionGraphNodeViewModel> selectedNodes,
        IReadOnlyList<long> selectedChanges)
    {
        List<HistoryTreeRowViewModel> historyRows = [];
        if (selectedNodes.Count > 0)
        {
            for (int i = 0; i < selectedNodes.Count; i++)
            {
                if (TryCreateHistoryRow(selectedNodes[i], out HistoryTreeRowViewModel? row) && row is not null)
                {
                    historyRows.Add(row);
                }
            }
        }
        else
        {
            for (int i = 0; i < selectedChanges.Count; i++)
            {
                historyRows.Add(new HistoryTreeRowViewModel(new ChangeRecord
                {
                    Change = selectedChanges[i].ToString(System.Globalization.CultureInfo.InvariantCulture)
                }));
            }
        }

        if (historyRows.Count == 0)
        {
            return;
        }

        AddRevisionGraphNodeActions(flyout, revisionGraphViewModel, selectedNodes);
        AddRevisionGraphSubmittedActions(flyout, historyRows);
    }

    private static bool TryCreateHistoryRow(RevisionGraphNodeViewModel node, out HistoryTreeRowViewModel? row)
    {
        row = null;
        if (node.Change <= 0)
        {
            return false;
        }

        long time = node.Node.SubmittedAt.ToUnixTimeSeconds();
        row = new HistoryTreeRowViewModel(new ChangeRecord
        {
            Change = node.Change.ToString(System.Globalization.CultureInfo.InvariantCulture),
            User = node.User,
            Time = time > 0 ? time : 0,
            Desc = node.DescriptionFirstLine
        });
        return true;
    }

    private void AddRevisionGraphNodeActions(
        MenuFlyout flyout,
        RevisionGraphToolViewModel revisionGraphViewModel,
        IReadOnlyList<RevisionGraphNodeViewModel> selectedNodes)
    {
        if (selectedNodes.Count != 1)
        {
            return;
        }

        RevisionGraphNodeViewModel node = selectedNodes[0];
        AddAction(
            flyout,
            "Show Revision in History",
            AppIconKeys.ToolHistory,
            true,
            () =>
            {
                revisionGraphViewModel.SelectedNode = node;
                return revisionGraphViewModel.ShowNodeInHistoryAsync(node);
            },
            commandId: "revisionGraph.node.showInHistory");

        AddSeparator(flyout);
    }

    private void AddRevisionGraphSubmittedActions(
        MenuFlyout flyout,
        IReadOnlyList<HistoryTreeRowViewModel> selectedItems)
    {
        bool hasAny = selectedItems.Count > 0;
        AddAction(
            flyout,
            "View Submitted Changelist",
            AppIconKeys.ActionViewDetails,
            hasAny,
            () => OpenRevisionGraphSubmittedChangesAsync(selectedItems),
            commandId: "history.changelist.view");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Undo Changes...",
            AppIconKeys.ActionRevert,
            CanUndoSubmittedChange(selectedItems),
            async () =>
            {
                if (selectedItems.Count == 1)
                {
                    await _undoWorkflowService.ShowChangeUndoDialogAsync(selectedItems[0].ChangeRecord);
                }
            },
            iconForegroundResourceKey: "AppBrush.Danger",
            foregroundResourceKey: "AppBrush.Danger",
            commandId: "history.changelist.undo");

        AddAction(
            flyout,
            "Tag with Label...",
            AppIconKeys.ToolLabels,
            selectedItems.Count == 1 && !string.IsNullOrWhiteSpace(selectedItems[0].Change),
            async () =>
            {
                if (selectedItems.Count == 1)
                {
                    string changeId = selectedItems[0].Change;
                    IReadOnlyList<DescribeRecord> describe = await _perforceService.DescribeAsync([changeId], int.MaxValue);
                    IReadOnlyList<string> fileSpecs = describe
                        .SelectMany(record => record.Files)
                        .Where(file => !string.IsNullOrWhiteSpace(file.DepotFile) && !string.IsNullOrWhiteSpace(file.Rev))
                        .Select(file => $"{file.DepotFile}@{changeId},{changeId}")
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    await _labelWorkflowService.TagWithLabelAsync(new Workflows.LabelTagSource
                    {
                        SourceDescription = $"Revision graph changelist {changeId}",
                        FileSpecs = fileSpecs,
                        AllowedOperations = [ViewModels.Dialogs.LabelTagOperationKind.TagSubmittedChangelistFiles, ViewModels.Dialogs.LabelTagOperationKind.RemoveSelectedFilesFromLabel],
                        DefaultOperation = ViewModels.Dialogs.LabelTagOperationKind.TagSubmittedChangelistFiles
                    });
                }
            },
            commandId: "history.changelist.label.tag");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Copy Submitted Changelist Number",
            AppIconKeys.ActionCopy,
            hasAny,
            () => CopyHistoryChangesAsync(selectedItems),
            commandId: "history.changelist.copy");

        AddExternalTools(flyout, ExternalToolContext.HistoryGrid, selectedItems);
    }

    private async Task OpenRevisionGraphSubmittedChangesAsync(IReadOnlyList<HistoryTreeRowViewModel> selectedItems)
    {
        foreach (HistoryTreeRowViewModel row in selectedItems)
        {
            await _toolNavigationService.OpenSubmittedChangeAsync(row.ChangeRecord);
        }
    }

    internal static bool CanUndoSubmittedChange(IReadOnlyList<HistoryTreeRowViewModel> selectedItems)
    {
        return selectedItems.Count == 1
            && !string.IsNullOrWhiteSpace(selectedItems[0].ChangeRecord.Change);
    }

    private void AddAction(
        MenuFlyout flyout,
        string header,
        string iconKey,
        bool isEnabled,
        Func<Task> action,
        string? iconForegroundResourceKey = null,
        string? foregroundResourceKey = null,
        string? commandId = null)
    {
        MenuItem item = ContextMenuVisualFactory.CreateMenuItem(
            header,
            ContextMenuVisualFactory.ToMenuIcon(iconKey, iconForegroundResourceKey),
            isEnabled,
            foregroundResourceKey);
        if (!string.IsNullOrWhiteSpace(commandId))
        {
            item.Tag = commandId;
        }

        item.Click += async (_, _) => await SafeRun(action);
        flyout.Items.Add(item);
    }

    private void AddHistoryFileActions(
        MenuFlyout flyout,
        HistoryToolViewModel historyViewModel,
        IReadOnlyList<FileHistoryRowViewModel> selectedItems)
    {
        bool hasOne = selectedItems.Count == 1;
        FileHistoryRowViewModel? selected = hasOne ? selectedItems[0] : null;

        AddAction(
            flyout,
            "Open Changelist Details",
            AppIconKeys.StatusInfoOutline,
            hasOne,
            async () =>
            {
                if (selected != null)
                {
                    await _toolNavigationService.OpenSubmittedChangeByIdAsync(selected.Change);
                }
            },
            commandId: "history.file.openChangeDetails");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Diff Against Previous",
            AppIconKeys.ActionDiff,
            hasOne && selected != null && selected.Revision > 1,
            async () =>
            {
                if (selected == null || selected.Revision <= 1)
                {
                    return;
                }

                string leftSpec = $"{selected.DepotFile}#{selected.Revision - 1}";
                await _diffCoordinatorService.ShowExplicitDiffAsync(leftSpec, selected.RevisionSpec);
            },
            commandId: "history.file.diffPrevious");

        AddAction(
            flyout,
            "Diff Against Workspace",
            AppIconKeys.ActionDiffWorkspace,
            hasOne,
            async () =>
            {
                if (selected != null)
                {
                    await _diffCoordinatorService.ShowWorkspaceDiffAgainstSpecAsync(selected.RevisionSpec);
                }
            },
            commandId: "history.file.diffWorkspace");

        AddAction(
            flyout,
            "Blame This Revision",
            AppIconKeys.EntityBlameDocument,
            hasOne,
            async () =>
            {
                if (selected != null)
                {
                    await _toolNavigationService.ShowBlameAsync(B4U.Perforce.Models.BlameRequest.ForFileSpec(selected.RevisionSpec));
                }
            },
            commandId: "history.file.blameRevision");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Get This Revision",
            AppIconKeys.ActionSync,
            hasOne,
            async () =>
            {
                if (selected != null)
                {
                    await _syncWorkflowService.SyncToRevisionAsync([selected.RevisionSpec]);
                }
            },
            commandId: "history.file.getRevision");

        AddAction(
            flyout,
            "Undo Changes...",
            AppIconKeys.ActionRevert,
            hasOne,
            async () =>
            {
                if (selected != null)
                {
                    await _undoWorkflowService.ShowFileUndoDialogAsync(selected);
                }
            },
            iconForegroundResourceKey: "AppBrush.Danger",
            foregroundResourceKey: "AppBrush.Danger",
            commandId: "history.file.undo");

        AddAction(
            flyout,
            "Tag with Label...",
            AppIconKeys.ToolLabels,
            hasOne,
            async () =>
            {
                if (selected != null)
                {
                    await _labelWorkflowService.TagWithLabelAsync(new Workflows.LabelTagSource
                    {
                        SourceDescription = "History file revision selection",
                        FileSpecs = [selected.RevisionSpec],
                        AllowedOperations = [ViewModels.Dialogs.LabelTagOperationKind.TagExactRevisions, ViewModels.Dialogs.LabelTagOperationKind.RemoveSelectedFilesFromLabel],
                        DefaultOperation = ViewModels.Dialogs.LabelTagOperationKind.TagExactRevisions
                    });
                }
            },
            commandId: "history.file.label.tag");

        AddSeparator(flyout);

        AddAction(
            flyout,
            "Refresh Revision",
            AppIconKeys.ActionSync,
            true,
            () => RefreshHistoryAsync(historyViewModel),
            commandId: "history.refreshRevision");
    }

    private async Task ForEachSelectedPendingAsync(
        IReadOnlyList<ChangelistBrowserEntry> items,
        Func<ChangelistBrowserEntry, Task> action)
    {
        foreach (ChangelistBrowserEntry item in items)
        {
            await action(item);
        }
    }

    private static void AddSeparator(MenuFlyout flyout)
    {
        flyout.Items.Add(new Separator());
    }

    private async Task DeletePendingChangesAsync(
        PendingViewModel pendingViewModel,
        IReadOnlyList<ChangelistBrowserEntry> items)
    {
        foreach (ChangelistBrowserEntry item in items.Where(i => !i.IsDefaultChangelist))
        {
            await pendingViewModel.DeleteChangelist(item);
        }
    }

    private async Task UngroupPendingChangesAsync(
        PendingViewModel pendingViewModel,
        IReadOnlyList<ChangelistBrowserEntry> items)
    {
        foreach (ChangelistBrowserEntry item in items.Where(i => i.IsGrouped))
        {
            await pendingViewModel.UngroupChange(item);
        }
    }

    private async Task OpenSubmittedChangesAsync(
        HistoryToolViewModel historyViewModel,
        IReadOnlyList<HistoryTreeRowViewModel> selectedItems)
    {
        if (selectedItems.Count == 0)
        {
            return;
        }

        if (historyViewModel.BindToSubmittedInstance)
        {
            await _toolNavigationService.OpenSubmittedChangeAsync(selectedItems[0].ChangeRecord, bindToSingleInstance: true);
            return;
        }

        foreach (HistoryTreeRowViewModel row in selectedItems)
        {
            await _toolNavigationService.OpenSubmittedChangeAsync(row.ChangeRecord);
        }
    }

    private async Task CopyHistoryChangesAsync(IReadOnlyList<HistoryTreeRowViewModel> selectedItems)
    {
        string changelists = BuildChangelistNumberClipboardText(selectedItems.Select(r => r.ChangeRecord.Change));
        await _clipboardService.SetTextAsync(changelists);
    }

    private static Task RefreshHistoryAsync(HistoryToolViewModel? historyViewModel)
    {
        if (historyViewModel?.RefreshCommand != null)
        {
            historyViewModel.RefreshCommand.Execute().Subscribe();
        }

        return Task.CompletedTask;
    }

    private Task ViewPendingChangelistAsync(
        PendingViewModel pendingViewModel,
        IReadOnlyList<ChangelistBrowserEntry> selectedItems)
    {
        if (selectedItems.Count != 1)
        {
            return Task.CompletedTask;
        }

        pendingViewModel.LoadSelectedChange(selectedItems[0].Changelist);
        return Task.CompletedTask;
    }

    private Task EditPendingChangelistAsync(
        PendingViewModel pendingViewModel,
        IReadOnlyList<ChangelistBrowserEntry> selectedItems)
    {
        if (selectedItems.Count != 1)
        {
            return Task.CompletedTask;
        }

        pendingViewModel.LoadSelectedChange(selectedItems[0].Changelist);
        pendingViewModel.DetailsPanel.BeginDescriptionEdit();
        return Task.CompletedTask;
    }

    private async Task CopyPendingChangeNumbersAsync(IReadOnlyList<ChangelistBrowserEntry> selectedItems)
    {
        string changelists = BuildChangelistNumberClipboardText(selectedItems.Select(item => item.Changelist.Change));
        await _clipboardService.SetTextAsync(changelists);
    }

    private Task RefreshAllPendingChangelistsAsync(PendingViewModel pendingViewModel)
    {
        return pendingViewModel.RefreshPendingListPassiveAsync();
    }

    private Task RefreshPendingChangelistAsync(
        PendingViewModel pendingViewModel,
        IReadOnlyList<ChangelistBrowserEntry> selectedItems)
    {
        if (selectedItems.Count != 1)
        {
            return Task.CompletedTask;
        }

        string? changeId = selectedItems[0].Changelist.Change;
        if (string.IsNullOrWhiteSpace(changeId))
        {
            return Task.CompletedTask;
        }

        return pendingViewModel.RefreshPendingListPassiveAsync([changeId]);
    }

    internal static string BuildChangelistNumberClipboardText(IEnumerable<string?> changeIds)
    {
        return string.Join(
            Environment.NewLine,
            changeIds
                .Where(changeId => !string.IsNullOrWhiteSpace(changeId))
                .Select(changeId => changeId!.Trim()));
    }

    private async Task SafeRun(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            await _notificationService.NotifyError(ex, "Action failed");
        }
    }

    private void AddExternalTools<T>(MenuFlyout flyout, ExternalToolContext context, IReadOnlyList<T> selectedItems)
    {
        var tools = _externalToolService.GetToolsForContext(context);
        if (tools.Count == 0)
        {
            return;
        }

        flyout.Items.Add(new Separator());

        foreach (var tool in tools)
        {
            var executionContext = BuildExecutionContext(selectedItems);
            var menuItem = new MenuItem
            {
                Header = tool.Name,
                Icon = CreateToolIcon(tool),
                IsEnabled = selectedItems.Count > 0
            };

            menuItem.Click += async (_, _) => await SafeRun(async () =>
            {
                await _externalToolService.ExecuteAsync(tool, executionContext);
            });

            flyout.Items.Add(menuItem);
        }
    }

    private ExternalToolExecutionContext BuildExecutionContext<T>(IReadOnlyList<T> selectedItems)
    {
        var depotFiles = new List<string>();
        var localFiles = new List<string>();
        string? changelistNumber = null;

        foreach (var item in selectedItems)
        {
            switch (item)
            {
                case ChangelistBrowserEntry pendingEntry:
                    changelistNumber ??= pendingEntry.Changelist.Change;
                    break;
                case HistoryTreeRowViewModel historyRow:
                    changelistNumber ??= historyRow.ChangeRecord.Change;
                    break;
            }
        }

        return new ExternalToolExecutionContext
        {
            DepotFiles = depotFiles,
            LocalFiles = localFiles,
            ChangelistNumber = changelistNumber,
            User = _appState.UserInfo?.UserName,
            Port = _connectionManager.ActiveConnection?.Port,
            Client = _appState.UserInfo?.ClientName,
            LocalDirectory = _appState.UserInfo?.ClientRoot
        };
    }

    private Control? CreateToolIcon(ExternalToolDefinition tool)
    {
        // Try custom icon file first
        if (!string.IsNullOrEmpty(tool.IconPath) && File.Exists(tool.IconPath))
        {
            try
            {
                string ext = Path.GetExtension(tool.IconPath).ToLowerInvariant();
                if (ext == ".svg")
                {
                    var svgSource = SvgSource.Load(tool.IconPath, baseUri: null);
                    return new Avalonia.Controls.Image
                    {
                        Source = new SvgImage { Source = svgSource },
                        Width = 16,
                        Height = 16
                    };
                }
                else
                {
                    return new Avalonia.Controls.Image
                    {
                        Source = new Bitmap(tool.IconPath),
                        Width = 16,
                        Height = 16
                    };
                }
            }
            catch
            {
                // Fall through to Material icon
            }
        }

        // Use Material icon as fallback
        if (!string.IsNullOrEmpty(tool.IconKey))
        {
            return new Icon { Value = ThemeResourceResolver.ResolveIcon(tool.IconKey), FontSize = ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeH5, 16) };
        }

        return null;
    }

    private void AddSubmitAction(
        MenuFlyout flyout,
        bool canSubmit,
        IReadOnlyList<ChangelistBrowserEntry> selectedItems)
    {
        var overrideTool = _externalToolService.GetSubmitOverrideTool();
        string header = overrideTool != null
            ? $"Submit via {overrideTool.Name}..."
            : "Submit...";

        MenuItem item = ContextMenuVisualFactory.CreateMenuItem(
            header,
            overrideTool != null ? CreateToolIcon(overrideTool) : ContextMenuVisualFactory.ToMenuIcon(AppIconKeys.EntityCommit, "AppBrush.Danger"),
            canSubmit,
            "AppBrush.Danger");
        item.Tag = "pending.changelist.submit";

        item.Click += async (_, _) => await SafeRun(async () =>
        {
            if (selectedItems.Count == 1)
            {
                await _submitWorkflowService.SubmitPendingChangeAsync(selectedItems[0].Changelist.Change);
            }
        });

        flyout.Items.Add(item);
    }
}
