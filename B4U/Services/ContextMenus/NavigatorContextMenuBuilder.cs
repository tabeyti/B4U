using Avalonia.Controls;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.Services.ContextMenus;

internal sealed class NavigatorContextMenuBuilder : FileContextMenuBuilderBase
{
    private readonly ISelectionPathResolver _selectionPathResolver;

    public NavigatorContextMenuBuilder(
        IFileContextMenuCommandRelay commandRelay,
        ISelectionPathResolver selectionPathResolver,
        IClipboardService clipboardService,
        INotificationService notificationService)
        : base(commandRelay, clipboardService, notificationService)
    {
        _selectionPathResolver = selectionPathResolver;
    }

    public void BuildForDepot(MenuFlyout flyout, IReadOnlyList<NavTreeItemViewModel> selectedItems)
    {
        AddNavigatorActions(flyout, CreateDepotNavigatorAdapter(selectedItems));
    }

    public void BuildForWorkspace(MenuFlyout flyout, IReadOnlyList<WorkspacesTreeItemViewModel> selectedItems)
    {
        AddNavigatorActions(flyout, CreateWorkspaceNavigatorAdapter(selectedItems));
    }

    private void AddNavigatorActions<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddNavigatorCheckoutAction(flyout, adapter);
        AddNavigatorCheckoutAndOpenAction(flyout, adapter);
        AddNavigatorMarkForAddAction(flyout, adapter);
        AddNavigatorMarkForDeleteAction(flyout, adapter);
        AddNavigatorRevertAction(flyout, adapter);
        AddNavigatorRemoveFromWorkspaceAction(flyout, adapter);
        AddNavigatorGetLatestAction(flyout, adapter);
        AddNavigatorGetRevisionAction(flyout, adapter);
        AddNavigatorReconcileAction(flyout, adapter);
        AddNavigatorSubmitAction(flyout, adapter);
        AddNavigatorTagWithLabelAction(flyout, adapter);
        AddNavigatorRefreshSelectionAction(flyout, adapter);
        AddSeparator(flyout);
        AddNavigatorOpenAction(flyout, adapter);
        AddNavigatorShowInHistoryAction(flyout, adapter);
        AddNavigatorShowInRevisionGraphAction(flyout, adapter);
        AddNavigatorShowInSwarmAction(flyout, adapter);
        AddNavigatorBlameAction(flyout, adapter);
        AddNavigatorDiffLatestAction(flyout, adapter);
        AddNavigatorBookmarkAction(flyout, adapter);
        AddNavigatorCopyDepotPathsAction(flyout, adapter);
        AddNavigatorCopyLocalPathsAction(flyout, adapter);
    }

    private NavigatorSelectionAdapter<NavTreeItemViewModel> CreateDepotNavigatorAdapter(IReadOnlyList<NavTreeItemViewModel> selectedItems)
    {
        return new NavigatorSelectionAdapter<NavTreeItemViewModel>(
            selectedItems,
            supportsSelectedCheckoutTarget: true,
            supportsCheckoutAndOpen: true,
            supportsMarkForAdd: false,
            canShowInRevisionGraph: items => items.Count == 1 && !items[0].IsDirectory,
            getCheckoutPathsAsync: items => Task.FromResult(_selectionPathResolver.CollectDepotNavigatorPaths(
                items,
                recursiveDirectories: true,
                includeItem: item => item.IsDirectory || !item.IsCheckedOut)),
            getMarkForAddPathsAsync: _ => Task.FromResult<IReadOnlyList<string>>([]),
            getMarkForDeletePathsAsync: items => Task.FromResult(_selectionPathResolver.CollectDepotNavigatorPaths(items, recursiveDirectories: true)),
            getRevertableItems: items => items.Where(item => !item.IsDirectory && item.IsCheckedOut).ToList(),
            getRevertPathsAsync: items => Task.FromResult(_selectionPathResolver.CollectDepotNavigatorPaths(
                items,
                recursiveDirectories: false,
                includeDirectories: false)),
            getRemoveFromWorkspacePathsAsync: items => Task.FromResult(_selectionPathResolver.CollectDepotNavigatorPaths(items, recursiveDirectories: true)),
            getSyncPathsAsync: items => Task.FromResult(_selectionPathResolver.CollectDepotNavigatorPaths(items, recursiveDirectories: true)),
            getOpenTargetsAsync: items => Task.FromResult(_selectionPathResolver.CollectDepotNavigatorPaths(
                items,
                recursiveDirectories: false,
                includeDirectories: true)),
            getHistoryPathsAsync: items => Task.FromResult(_selectionPathResolver.CollectDepotNavigatorPaths(
                items,
                recursiveDirectories: false,
                includeDirectories: true)),
            getDiffPathsAsync: items => Task.FromResult(_selectionPathResolver.CollectDepotNavigatorPaths(
                items,
                recursiveDirectories: false,
                includeDirectories: false)),
            getSwarmPathsAsync: items => Task.FromResult(_selectionPathResolver.CollectDepotNavigatorPaths(items, recursiveDirectories: false)),
            getBookmarkAsync: items =>
            {
                if (items.Count != 1 || string.IsNullOrWhiteSpace(items[0].Path))
                {
                    return Task.FromResult<NavigatorBookmarkTarget?>(null);
                }

                return Task.FromResult<NavigatorBookmarkTarget?>(new NavigatorBookmarkTarget(items[0].Path, items[0].IsDirectory));
            },
            getCopyDepotPathsAsync: items => Task.FromResult(_selectionPathResolver.CollectDepotNavigatorPaths(items, recursiveDirectories: false)),
            getCopyLocalPathsAsync: items => CommandRelay.GetLocalPathsAsync(_selectionPathResolver.CollectDepotNavigatorPaths(items, recursiveDirectories: false)),
            getReconcilePathsAsync: items => CommandRelay.GetLocalPathsAsync(_selectionPathResolver.CollectDepotNavigatorPaths(items, recursiveDirectories: true)),
            openAsync: async path =>
            {
                IReadOnlyList<string> localPaths = await CommandRelay.GetLocalPathsAsync([path]);
                if (localPaths.Count == 1 && Directory.Exists(localPaths[0]))
                {
                    await CommandRelay.OpenFolderInExplorerAsync(localPaths[0]);
                }
                else
                {
                    await CommandRelay.OpenFileInEditorAsync(path, isLocal: false);
                }
            },
            addBookmarkAsync: target => target.IsDirectory
                ? CommandRelay.AddFolderBookmarkAsync(target.DepotPath)
                : CommandRelay.AddFileBookmarkAsync(target.DepotPath),
            markCheckedOut: MarkCheckedOut,
            markReverted: items =>
            {
                foreach (NavTreeItemViewModel item in items)
                {
                    item.IsCheckedOut = false;
                }
            },
            missingDepotPathWarningTitle: null,
            missingDepotPathsMessage: null,
            missingSingleDepotPathMessage: null,
            revertPluralLabel: "files");
    }

    private NavigatorSelectionAdapter<WorkspacesTreeItemViewModel> CreateWorkspaceNavigatorAdapter(IReadOnlyList<WorkspacesTreeItemViewModel> selectedItems)
    {
        return new NavigatorSelectionAdapter<WorkspacesTreeItemViewModel>(
            selectedItems,
            supportsSelectedCheckoutTarget: false,
            supportsCheckoutAndOpen: false,
            supportsMarkForAdd: true,
            canShowInRevisionGraph: items => items.Count == 1 && !items[0].IsDirectory,
            getCheckoutPathsAsync: items => _selectionPathResolver.ResolveWorkspaceDepotPathsAsync(
                items,
                recursiveDirectories: true,
                includeItem: item => item.IsDirectory || !item.IsCheckedOut),
            getMarkForAddPathsAsync: items => Task.FromResult(_selectionPathResolver.CollectWorkspaceLocalPaths(
                items,
                recursiveDirectories: true,
                includeDirectories: true)),
            getMarkForDeletePathsAsync: items => _selectionPathResolver.ResolveWorkspaceDepotPathsAsync(items, recursiveDirectories: true),
            getRevertableItems: items => items.Where(item => item.IsDirectory || item.IsCheckedOut).ToList(),
            getRevertPathsAsync: items => _selectionPathResolver.ResolveWorkspaceDepotPathsAsync(items, recursiveDirectories: true),
            getRemoveFromWorkspacePathsAsync: items => _selectionPathResolver.ResolveWorkspaceDepotPathsAsync(items, recursiveDirectories: true),
            getSyncPathsAsync: items => _selectionPathResolver.ResolveWorkspaceDepotPathsAsync(items, recursiveDirectories: true),
            getOpenTargetsAsync: items => Task.FromResult(_selectionPathResolver.CollectWorkspaceLocalPaths(items, includeDirectories: true)),
            getHistoryPathsAsync: items => _selectionPathResolver.ResolveWorkspaceDepotPathsAsync(
                items,
                recursiveDirectories: false,
                includeDirectories: true),
            getDiffPathsAsync: items => _selectionPathResolver.ResolveWorkspaceDepotPathsAsync(
                items,
                recursiveDirectories: false,
                includeDirectories: false),
            getSwarmPathsAsync: items => _selectionPathResolver.ResolveWorkspaceDepotPathsAsync(
                items,
                recursiveDirectories: false,
                includeDirectories: false),
            getBookmarkAsync: async items =>
            {
                if (items.Count != 1)
                {
                    return null;
                }

                IReadOnlyList<string> depotPaths = await _selectionPathResolver.ResolveWorkspaceDepotPathsAsync([items[0]], recursiveDirectories: false);
                return depotPaths.Count == 1
                    ? new NavigatorBookmarkTarget(depotPaths[0], items[0].IsDirectory)
                    : null;
            },
            getCopyDepotPathsAsync: items => _selectionPathResolver.ResolveWorkspaceDepotPathsAsync(items, recursiveDirectories: false),
            getCopyLocalPathsAsync: items => Task.FromResult(_selectionPathResolver.CollectWorkspaceLocalPaths(items)),
            getReconcilePathsAsync: items => Task.FromResult(_selectionPathResolver.CollectWorkspaceLocalPaths(items, recursiveDirectories: true, includeDirectories: true)),
            openAsync: path => Directory.Exists(path)
                ? CommandRelay.OpenFolderInExplorerAsync(path)
                : CommandRelay.OpenLocalPathInEditorAsync(path),
            addBookmarkAsync: target => target.IsDirectory
                ? CommandRelay.AddFolderBookmarkAsync(target.DepotPath)
                : CommandRelay.AddFileBookmarkAsync(target.DepotPath),
            markCheckedOut: items => MarkWorkspaceCheckedOut(items, true),
            markReverted: items =>
            {
                MarkWorkspaceCheckedOut(items, false);
                MarkWorkspaceNeedsResolve(items, false);
            },
            missingDepotPathWarningTitle: "Navigator",
            missingDepotPathsMessage: "No mapped depot paths found for the selected workspace items.",
            missingSingleDepotPathMessage: "No mapped depot path found for the selected workspace item.",
            revertPluralLabel: "items");
    }

    private void AddNavigatorCheckoutAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Checkout",
            ToMenuIcon("AppIcon.Action.Checkout"),
            adapter.SelectedItems.Count > 0,
            async () => await RunNavigatorCheckoutAsync(adapter, changeId: null));

        if (!adapter.SupportsSelectedCheckoutTarget)
        {
            return;
        }

        string? selectedChangeId = CommandRelay.GetSelectedPendingChangeId();
        if (string.IsNullOrWhiteSpace(selectedChangeId)
            || string.Equals(selectedChangeId, "default", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        AddAsyncMenuItem(
            flyout,
            $"Checkout to {selectedChangeId}",
            icon: null,
            isEnabled: adapter.SelectedItems.Count > 0,
            async () => await RunNavigatorCheckoutAsync(adapter, selectedChangeId));
    }

    private async Task RunNavigatorCheckoutAsync<TItem>(NavigatorSelectionAdapter<TItem> adapter, string? changeId)
    {
        IReadOnlyList<string> checkoutPaths = await adapter.GetCheckoutPathsAsync(adapter.SelectedItems);
        if (checkoutPaths.Count == 0)
        {
            await NotifyMissingDepotPathsAsync(adapter, singular: false);
            return;
        }

        Models.CommandResult result = await CommandRelay.CheckoutFilesAsync(checkoutPaths, changeId);
        await CommandRelay.ApplyRefreshPlanAsync(result.Refresh);
        if (result.Success)
        {
            adapter.MarkCheckedOut(adapter.SelectedItems);
        }
    }

    private void AddNavigatorCheckoutAndOpenAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        if (!adapter.SupportsCheckoutAndOpen)
        {
            return;
        }

        AddAsyncMenuItem(
            flyout,
            "Checkout and Open",
            ToMenuIcon("AppIcon.Action.Checkout"),
            adapter.SelectedItems.Count == 1,
            async () =>
            {
                IReadOnlyList<string> openPaths = await adapter.GetDiffPathsAsync(adapter.SelectedItems);
                if (openPaths.Count != 1)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: true);
                    return;
                }

                string? selectedChangeId = CommandRelay.GetSelectedPendingChangeId();
                if (string.Equals(selectedChangeId, "default", StringComparison.OrdinalIgnoreCase))
                {
                    selectedChangeId = null;
                }

                Models.CommandResult result = await CommandRelay.CheckoutFilesAsync(openPaths, selectedChangeId);
                await CommandRelay.ApplyRefreshPlanAsync(result.Refresh);
                if (!result.Success)
                {
                    return;
                }

                adapter.MarkCheckedOut(adapter.SelectedItems);
                await CommandRelay.OpenFileInEditorAsync(openPaths[0], isLocal: false);
            });
    }

    private void AddNavigatorMarkForAddAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Mark for Add",
            ToMenuIcon("AppIcon.Action.Add"),
            adapter.SupportsMarkForAdd && adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> localPaths = await adapter.GetMarkForAddPathsAsync(adapter.SelectedItems);
                if (localPaths.Count == 0)
                {
                    await NotificationService.NotifyWarning("No local workspace paths found for mark for add.", "Navigator");
                    return;
                }

                Models.CommandResult result = await CommandRelay.MarkForAddAsync(localPaths);
                await CommandRelay.ApplyRefreshPlanAsync(result.Refresh);
                if (result.Success)
                {
                    adapter.MarkCheckedOut(adapter.SelectedItems);
                }
            });
    }

    private void AddNavigatorMarkForDeleteAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Mark for Delete",
            ToMenuIcon("AppIcon.Action.Delete"),
            adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> deletePaths = await adapter.GetMarkForDeletePathsAsync(adapter.SelectedItems);
                if (deletePaths.Count == 0)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: adapter.SelectedItems.Count == 1);
                    return;
                }

                Models.CommandResult result = await CommandRelay.MarkForDeleteAsync(deletePaths);
                await CommandRelay.ApplyRefreshPlanAsync(result.Refresh);
                if (result.Success)
                {
                    adapter.MarkCheckedOut(adapter.SelectedItems);
                }
            });
    }

    private void AddNavigatorRevertAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        IReadOnlyList<TItem> revertableItems = adapter.GetRevertableItems(adapter.SelectedItems);
        AddAsyncMenuItem(
            flyout,
            revertableItems.Count > 1 ? $"Revert {revertableItems.Count} {adapter.RevertPluralLabel}" : "Revert",
            ToMenuIcon("AppIcon.Action.Revert"),
            revertableItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> revertPaths = await adapter.GetRevertPathsAsync(revertableItems);
                if (revertPaths.Count == 0)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: false);
                    return;
                }

                Models.CommandResult result = await CommandRelay.RevertFilesAsync(revertPaths);
                await CommandRelay.ApplyRefreshPlanAsync(result.Refresh);
                if (result.Success)
                {
                    adapter.MarkReverted(revertableItems);
                }
            });
    }

    private void AddNavigatorReconcileAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Reconcile...",
            ToMenuIcon("AppIcon.Action.Resolve"),
            adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> localPaths = await adapter.GetReconcilePathsAsync(adapter.SelectedItems);
                if (localPaths.Count == 0)
                {
                    await NotificationService.NotifyWarning(
                        "No local workspace paths found for the selected Nav items.",
                        "Reconcile");
                    return;
                }

                await CommandRelay.ShowReconcileDialogAsync(localPaths, CommandRelay.GetSelectedPendingChangeId());
            });
    }

    private void AddNavigatorRemoveFromWorkspaceAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Remove from Workspace",
            ToMenuIcon("AppIcon.Action.Remove"),
            adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> removePaths = await adapter.GetRemoveFromWorkspacePathsAsync(adapter.SelectedItems);
                if (removePaths.Count == 0)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: false);
                    return;
                }

                Models.CommandResult result = await CommandRelay.RemoveFromWorkspaceAsync(removePaths);
                await CommandRelay.ApplyRefreshPlanAsync(result.Refresh);
            });
    }

    private void AddNavigatorGetLatestAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Get Latest",
            ToMenuIcon("AppIcon.Action.Sync", "AppBrush.Success"),
            adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> syncPaths = await adapter.GetSyncPathsAsync(adapter.SelectedItems);
                if (syncPaths.Count == 0)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: false);
                    return;
                }

                await CommandRelay.SyncToHeadAsync(syncPaths);
            });
    }

    private void AddNavigatorGetRevisionAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Get Revision...",
            ToMenuIcon("AppIcon.Action.ShowInHistory"),
            adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> syncPaths = await adapter.GetSyncPathsAsync(adapter.SelectedItems);
                if (syncPaths.Count == 0)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: false);
                    return;
                }

                await CommandRelay.ShowGetRevisionDialogAsync(syncPaths, isFromHistory: false);
            });
    }

    private void AddNavigatorOpenAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Open",
            ToMenuIcon("AppIcon.Action.Open"),
            adapter.SelectedItems.Count == 1,
            async () =>
            {
                IReadOnlyList<string> openTargets = await adapter.GetOpenTargetsAsync(adapter.SelectedItems);
                if (openTargets.Count == 1)
                {
                    await adapter.OpenAsync(openTargets[0]);
                }
            });
    }

    private void AddNavigatorSubmitAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Submit...",
            ToMenuIcon("AppIcon.Entity.Commit", "AppBrush.Danger"),
            adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> submitPaths = await adapter.GetSyncPathsAsync(adapter.SelectedItems);
                if (submitPaths.Count == 0)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: false);
                    return;
                }

                string? changeId = await CommandRelay.TryGetSinglePendingNumberedChangelistForDepotPathsAsync(submitPaths);
                if (string.IsNullOrWhiteSpace(changeId))
                {
                    await NotificationService.NotifyWarning(
                        "Submit from Navigator requires the selection to map to exactly one numbered pending changelist.",
                        "Submit");
                    return;
                }

                await CommandRelay.SubmitPendingChangeAsync(changeId);
            },
            foregroundResourceKey: "AppBrush.Danger");
    }

    private void AddNavigatorTagWithLabelAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Tag with Label...",
            ToMenuIcon("AppIcon.Tool.Labels"),
            adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> specs = await adapter.GetSyncPathsAsync(adapter.SelectedItems);
                if (specs.Count == 0)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: adapter.SelectedItems.Count == 1);
                    return;
                }

                await CommandRelay.ShowTagWithLabelForDepotPathsAsync(specs, workspaceRevisions: false);
            });
    }

    private void AddNavigatorRefreshSelectionAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Refresh Selection",
            ToMenuIcon("AppIcon.Action.Sync"),
            adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> refreshPaths = await adapter.GetSyncPathsAsync(adapter.SelectedItems);
                if (refreshPaths.Count == 0)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: false);
                    return;
                }

                await CommandRelay.ApplyRefreshPlanAsync(new Models.RefreshPlan().AddNavDepotFiles(refreshPaths));
            });
    }

    private void AddNavigatorShowInHistoryAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Show in History",
            ToMenuIcon("AppIcon.Action.ShowInHistory"),
            adapter.SelectedItems.Count == 1,
            async () =>
            {
                IReadOnlyList<string> historyPaths = await adapter.GetHistoryPathsAsync(adapter.SelectedItems);
                if (historyPaths.Count == 1)
                {
                    await CommandRelay.ShowInHistoryAsync(historyPaths[0]);
                }
            });
    }

    private void AddNavigatorShowInRevisionGraphAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Show in Revision Graph",
            ToMenuIcon("AppIcon.Tool.RevisionGraph"),
            adapter.CanShowInRevisionGraph(adapter.SelectedItems),
            async () =>
            {
                IReadOnlyList<string> graphPaths = await adapter.GetDiffPathsAsync(adapter.SelectedItems);
                if (graphPaths.Count == 1)
                {
                    await CommandRelay.ShowInRevisionGraphAsync(graphPaths[0]);
                }
            });
    }

    private void AddNavigatorShowInSwarmAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Show in Swarm",
            ToMenuIcon("AppIcon.Entity.Review"),
            adapter.SelectedItems.Count == 1,
            async () =>
            {
                IReadOnlyList<string> swarmPaths = await adapter.GetSwarmPathsAsync(adapter.SelectedItems);
                if (swarmPaths.Count == 1)
                {
                    await CommandRelay.ShowInSwarmAsync(swarmPaths[0]);
                }
            });
    }

    private void AddNavigatorBlameAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Blame",
            ToMenuIcon("AppIcon.Tool.Blame"),
            adapter.SelectedItems.Count == 1,
            async () =>
            {
                IReadOnlyList<string> paths = await adapter.GetDiffPathsAsync(adapter.SelectedItems);
                if (paths.Count == 1)
                {
                    await CommandRelay.ShowBlameAsync(B4U.Perforce.Models.BlameRequest.ForFileSpec(paths[0]));
                }
            });
    }

    private void AddNavigatorDiffLatestAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Diff against latest revision",
            ToMenuIcon("AppIcon.Action.Diff"),
            adapter.SelectedItems.Count == 1,
            async () =>
            {
                IReadOnlyList<string> diffPaths = await adapter.GetDiffPathsAsync(adapter.SelectedItems);
                if (diffPaths.Count == 1)
                {
                    await CommandRelay.DiffAgainstLatestRevisionAsync(diffPaths[0]);
                }
            });
    }

    private void AddNavigatorBookmarkAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            "Add Bookmark",
            ToMenuIcon("AppIcon.Action.BookmarkAdd"),
            adapter.SelectedItems.Count == 1,
            async () =>
            {
                NavigatorBookmarkTarget? bookmark = await adapter.GetBookmarkAsync(adapter.SelectedItems);
                if (bookmark == null)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: true);
                    return;
                }

                await adapter.AddBookmarkAsync(bookmark);
            });
    }

    private void AddNavigatorCopyDepotPathsAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            adapter.SelectedItems.Count > 1 ? "Copy depot paths" : "Copy depot path",
            ToMenuIcon("AppIcon.Action.Copy"),
            adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> depotPaths = await adapter.GetCopyDepotPathsAsync(adapter.SelectedItems);
                if (depotPaths.Count == 0)
                {
                    await NotifyMissingDepotPathsAsync(adapter, singular: adapter.SelectedItems.Count == 1);
                    return;
                }

                await ClipboardService.SetTextAsync(string.Join(Environment.NewLine, depotPaths));
            },
            insertSeparatorBefore: flyout.Items.Count > 0);
    }

    private void AddNavigatorCopyLocalPathsAction<TItem>(MenuFlyout flyout, NavigatorSelectionAdapter<TItem> adapter)
    {
        AddAsyncMenuItem(
            flyout,
            adapter.SelectedItems.Count > 1 ? "Copy local paths" : "Copy local path",
            ToMenuIcon("AppIcon.Action.Copy"),
            adapter.SelectedItems.Count > 0,
            async () =>
            {
                IReadOnlyList<string> localPaths = await adapter.GetCopyLocalPathsAsync(adapter.SelectedItems);
                if (localPaths.Count > 0)
                {
                    await ClipboardService.SetTextAsync(string.Join(Environment.NewLine, localPaths));
                }
                else
                {
                    await NotificationService.NotifyWarning("No local paths found for the selected files.", "Copy Local Paths");
                }
            });
    }

    private Task NotifyMissingDepotPathsAsync<TItem>(NavigatorSelectionAdapter<TItem> adapter, bool singular)
    {
        if (string.IsNullOrWhiteSpace(adapter.MissingDepotPathsMessage)
            || string.IsNullOrWhiteSpace(adapter.MissingDepotPathWarningTitle))
        {
            return Task.CompletedTask;
        }

        string message = singular && !string.IsNullOrWhiteSpace(adapter.MissingSingleDepotPathMessage)
            ? adapter.MissingSingleDepotPathMessage
            : adapter.MissingDepotPathsMessage;
        return NotificationService.NotifyWarning(message, adapter.MissingDepotPathWarningTitle);
    }

    private static void MarkCheckedOut(IReadOnlyList<NavTreeItemViewModel> selectedItems)
    {
        foreach (NavTreeItemViewModel item in selectedItems)
        {
            MarkCheckedOutRecursive(item);
        }
    }

    private static void MarkCheckedOutRecursive(NavTreeItemViewModel item)
    {
        if (!item.IsDirectory)
        {
            item.IsCheckedOut = true;
        }

        if (!item.HasLoadedChildren)
        {
            return;
        }

        foreach (NavTreeItemViewModel child in item.Children)
        {
            MarkCheckedOutRecursive(child);
        }
    }

    private static void MarkWorkspaceCheckedOut(IReadOnlyList<WorkspacesTreeItemViewModel> selectedItems, bool isCheckedOut)
    {
        foreach (WorkspacesTreeItemViewModel selectedItem in selectedItems)
        {
            if (!selectedItem.IsDirectory)
            {
                selectedItem.IsCheckedOut = isCheckedOut;
            }
        }
    }

    private static void MarkWorkspaceNeedsResolve(IReadOnlyList<WorkspacesTreeItemViewModel> selectedItems, bool isNeedsResolve)
    {
        foreach (WorkspacesTreeItemViewModel selectedItem in selectedItems)
        {
            if (!selectedItem.IsDirectory)
            {
                selectedItem.IsNeedsResolve = isNeedsResolve;
            }
        }
    }

    private sealed class NavigatorSelectionAdapter<TItem>
    {
        public NavigatorSelectionAdapter(
            IReadOnlyList<TItem> selectedItems,
            bool supportsSelectedCheckoutTarget,
            bool supportsCheckoutAndOpen,
            bool supportsMarkForAdd,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getCheckoutPathsAsync,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getMarkForAddPathsAsync,
            Func<IReadOnlyList<TItem>, bool> canShowInRevisionGraph,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getMarkForDeletePathsAsync,
            Func<IReadOnlyList<TItem>, IReadOnlyList<TItem>> getRevertableItems,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getRevertPathsAsync,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getRemoveFromWorkspacePathsAsync,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getSyncPathsAsync,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getOpenTargetsAsync,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getHistoryPathsAsync,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getDiffPathsAsync,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getSwarmPathsAsync,
            Func<IReadOnlyList<TItem>, Task<NavigatorBookmarkTarget?>> getBookmarkAsync,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getCopyDepotPathsAsync,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getCopyLocalPathsAsync,
            Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> getReconcilePathsAsync,
            Func<string, Task> openAsync,
            Func<NavigatorBookmarkTarget, Task> addBookmarkAsync,
            Action<IReadOnlyList<TItem>> markCheckedOut,
            Action<IReadOnlyList<TItem>> markReverted,
            string? missingDepotPathWarningTitle,
            string? missingDepotPathsMessage,
            string? missingSingleDepotPathMessage,
            string revertPluralLabel)
        {
            SelectedItems = selectedItems;
            SupportsSelectedCheckoutTarget = supportsSelectedCheckoutTarget;
            SupportsCheckoutAndOpen = supportsCheckoutAndOpen;
            SupportsMarkForAdd = supportsMarkForAdd;
            GetCheckoutPathsAsync = getCheckoutPathsAsync;
            GetMarkForAddPathsAsync = getMarkForAddPathsAsync;
            CanShowInRevisionGraph = canShowInRevisionGraph;
            GetMarkForDeletePathsAsync = getMarkForDeletePathsAsync;
            GetRevertableItems = getRevertableItems;
            GetRevertPathsAsync = getRevertPathsAsync;
            GetRemoveFromWorkspacePathsAsync = getRemoveFromWorkspacePathsAsync;
            GetSyncPathsAsync = getSyncPathsAsync;
            GetOpenTargetsAsync = getOpenTargetsAsync;
            GetHistoryPathsAsync = getHistoryPathsAsync;
            GetDiffPathsAsync = getDiffPathsAsync;
            GetSwarmPathsAsync = getSwarmPathsAsync;
            GetBookmarkAsync = getBookmarkAsync;
            GetCopyDepotPathsAsync = getCopyDepotPathsAsync;
            GetCopyLocalPathsAsync = getCopyLocalPathsAsync;
            GetReconcilePathsAsync = getReconcilePathsAsync;
            OpenAsync = openAsync;
            AddBookmarkAsync = addBookmarkAsync;
            MarkCheckedOut = markCheckedOut;
            MarkReverted = markReverted;
            MissingDepotPathWarningTitle = missingDepotPathWarningTitle;
            MissingDepotPathsMessage = missingDepotPathsMessage;
            MissingSingleDepotPathMessage = missingSingleDepotPathMessage;
            RevertPluralLabel = revertPluralLabel;
        }

        public IReadOnlyList<TItem> SelectedItems { get; }
        public bool SupportsSelectedCheckoutTarget { get; }
        public bool SupportsCheckoutAndOpen { get; }
        public bool SupportsMarkForAdd { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetCheckoutPathsAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetMarkForAddPathsAsync { get; }
        public Func<IReadOnlyList<TItem>, bool> CanShowInRevisionGraph { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetMarkForDeletePathsAsync { get; }
        public Func<IReadOnlyList<TItem>, IReadOnlyList<TItem>> GetRevertableItems { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetRevertPathsAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetRemoveFromWorkspacePathsAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetSyncPathsAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetOpenTargetsAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetHistoryPathsAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetDiffPathsAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetSwarmPathsAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<NavigatorBookmarkTarget?>> GetBookmarkAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetCopyDepotPathsAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetCopyLocalPathsAsync { get; }
        public Func<IReadOnlyList<TItem>, Task<IReadOnlyList<string>>> GetReconcilePathsAsync { get; }
        public Func<string, Task> OpenAsync { get; }
        public Func<NavigatorBookmarkTarget, Task> AddBookmarkAsync { get; }
        public Action<IReadOnlyList<TItem>> MarkCheckedOut { get; }
        public Action<IReadOnlyList<TItem>> MarkReverted { get; }
        public string? MissingDepotPathWarningTitle { get; }
        public string? MissingDepotPathsMessage { get; }
        public string? MissingSingleDepotPathMessage { get; }
        public string RevertPluralLabel { get; }
    }

    private sealed record NavigatorBookmarkTarget(string DepotPath, bool IsDirectory);
}
