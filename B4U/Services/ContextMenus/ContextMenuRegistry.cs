using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using B4U.Models.ContextMenus;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using B4U.ViewModels.Tools.Streams;

namespace B4U.Services.ContextMenus;

public sealed class ContextMenuRegistry : IContextMenuRegistry
{
    private readonly IReadOnlyDictionary<ContextMenuContext, IReadOnlyList<ContextMenuCommandDescriptor>> _commandsByContext;

    public ContextMenuRegistry()
    {
        _commandsByContext = BuildCommandsByContext();
    }

    public IReadOnlyList<ContextMenuCommandDescriptor> GetCommands(ContextMenuContext context)
    {
        return _commandsByContext.TryGetValue(context, out IReadOnlyList<ContextMenuCommandDescriptor>? commands)
            ? commands
            : [];
    }

    public bool TryResolveContext(object? contextDataContext, IReadOnlyList<object> selectedItems, out ContextMenuContext context)
    {
        if (contextDataContext is NavToolViewModel)
        {
            if (selectedItems.OfType<WorkspacesTreeItemViewModel>().Any())
            {
                context = ContextMenuContext.NavigatorWorkspace;
                return true;
            }

            context = ContextMenuContext.NavigatorDepot;
            return true;
        }

        if (contextDataContext is OpenedFilesGridViewModel)
        {
            context = ContextMenuContext.PendingOpenedFile;
            return true;
        }

        if (contextDataContext is ShelvedFilesGridViewModel)
        {
            context = ContextMenuContext.PendingShelvedFile;
            return true;
        }

        if (contextDataContext is PendingViewModel)
        {
            context = ContextMenuContext.PendingChangelist;
            return true;
        }

        if (contextDataContext is ChangeDetailsViewModel)
        {
            context = ContextMenuContext.SubmittedChangeFile;
            return true;
        }

        if (contextDataContext is LabelFilesGridViewModel)
        {
            context = ContextMenuContext.LabelFile;
            return true;
        }

        if (contextDataContext is HistoryToolViewModel)
        {
            if (selectedItems.OfType<FileHistoryRowViewModel>().Any())
            {
                context = ContextMenuContext.HistoryFileRevision;
                return true;
            }

            context = ContextMenuContext.HistoryChangelist;
            return true;
        }

        if (contextDataContext is WorkspacesToolViewModel)
        {
            context = ContextMenuContext.WorkspaceRow;
            return true;
        }

        if (contextDataContext is StreamsToolViewModel)
        {
            context = ContextMenuContext.StreamRow;
            return true;
        }

        context = ContextMenuContext.Unknown;
        return false;
    }

    public bool TryResolveCommandId(ContextMenuContext context, MenuItem menuItem, out string commandId)
    {
        if (menuItem.Tag is string tagged && !string.IsNullOrWhiteSpace(tagged))
        {
            commandId = tagged;
            return true;
        }

        string header = menuItem.Header?.ToString() ?? string.Empty;
        ContextMenuCommandDescriptor? descriptor = GetCommands(context)
            .FirstOrDefault(d => string.Equals(d.Header, header, StringComparison.Ordinal));

        if (descriptor != null)
        {
            commandId = descriptor.Id;
            return true;
        }

        commandId = string.Empty;
        return false;
    }

    private static IReadOnlyDictionary<ContextMenuContext, IReadOnlyList<ContextMenuCommandDescriptor>> BuildCommandsByContext()
    {
        return new Dictionary<ContextMenuContext, IReadOnlyList<ContextMenuCommandDescriptor>>
        {
            [ContextMenuContext.NavigatorDepot] =
            [
                D("navigator.checkout", ContextMenuContext.NavigatorDepot, "Checkout"),
                D("navigator.checkoutAndOpen", ContextMenuContext.NavigatorDepot, "Checkout and Open"),
                D("navigator.markForDelete", ContextMenuContext.NavigatorDepot, "Mark for Delete"),
                D("navigator.revert", ContextMenuContext.NavigatorDepot, "Revert"),
                D("navigator.removeFromWorkspace", ContextMenuContext.NavigatorDepot, "Remove from Workspace"),
                D("navigator.getLatest", ContextMenuContext.NavigatorDepot, "Get Latest"),
                D("navigator.getRevision", ContextMenuContext.NavigatorDepot, "Get Revision..."),
                D("navigator.reconcile", ContextMenuContext.NavigatorDepot, "Reconcile..."),
                D("navigator.submit", ContextMenuContext.NavigatorDepot, "Submit..."),
                D("navigator.label.tag", ContextMenuContext.NavigatorDepot, "Tag with Label..."),
                D("navigator.refreshSelection", ContextMenuContext.NavigatorDepot, "Refresh Selection"),
                D("navigator.open", ContextMenuContext.NavigatorDepot, "Open"),
                D("navigator.showInHistory", ContextMenuContext.NavigatorDepot, "Show in History"),
                D("navigator.showInRevisionGraph", ContextMenuContext.NavigatorDepot, "Show in Revision Graph"),
                D("navigator.showInSwarm", ContextMenuContext.NavigatorDepot, "Show in Swarm"),
                D("navigator.blame", ContextMenuContext.NavigatorDepot, "Blame"),
                D("navigator.diffLatest", ContextMenuContext.NavigatorDepot, "Diff against latest revision"),
                D("navigator.bookmark", ContextMenuContext.NavigatorDepot, "Add Bookmark"),
                D("navigator.copyDepotPath", ContextMenuContext.NavigatorDepot, "Copy depot path"),
                D("navigator.copyDepotPaths", ContextMenuContext.NavigatorDepot, "Copy depot paths"),
                D("navigator.copyLocalPath", ContextMenuContext.NavigatorDepot, "Copy local path"),
                D("navigator.copyLocalPaths", ContextMenuContext.NavigatorDepot, "Copy local paths")
            ],
            [ContextMenuContext.NavigatorWorkspace] =
            [
                D("navigator.checkout", ContextMenuContext.NavigatorWorkspace, "Checkout"),
                D("navigator.markForAdd", ContextMenuContext.NavigatorWorkspace, "Mark for Add"),
                D("navigator.markForDelete", ContextMenuContext.NavigatorWorkspace, "Mark for Delete"),
                D("navigator.revert", ContextMenuContext.NavigatorWorkspace, "Revert"),
                D("navigator.removeFromWorkspace", ContextMenuContext.NavigatorWorkspace, "Remove from Workspace"),
                D("navigator.getLatest", ContextMenuContext.NavigatorWorkspace, "Get Latest"),
                D("navigator.getRevision", ContextMenuContext.NavigatorWorkspace, "Get Revision..."),
                D("navigator.reconcile", ContextMenuContext.NavigatorWorkspace, "Reconcile..."),
                D("navigator.submit", ContextMenuContext.NavigatorWorkspace, "Submit..."),
                D("navigator.label.tag", ContextMenuContext.NavigatorWorkspace, "Tag with Label..."),
                D("navigator.refreshSelection", ContextMenuContext.NavigatorWorkspace, "Refresh Selection"),
                D("navigator.open", ContextMenuContext.NavigatorWorkspace, "Open"),
                D("navigator.showInHistory", ContextMenuContext.NavigatorWorkspace, "Show in History"),
                D("navigator.showInRevisionGraph", ContextMenuContext.NavigatorWorkspace, "Show in Revision Graph"),
                D("navigator.showInSwarm", ContextMenuContext.NavigatorWorkspace, "Show in Swarm"),
                D("navigator.blame", ContextMenuContext.NavigatorWorkspace, "Blame"),
                D("navigator.diffLatest", ContextMenuContext.NavigatorWorkspace, "Diff against latest revision"),
                D("navigator.bookmark", ContextMenuContext.NavigatorWorkspace, "Add Bookmark"),
                D("navigator.copyDepotPath", ContextMenuContext.NavigatorWorkspace, "Copy depot path"),
                D("navigator.copyDepotPaths", ContextMenuContext.NavigatorWorkspace, "Copy depot paths"),
                D("navigator.copyLocalPath", ContextMenuContext.NavigatorWorkspace, "Copy local path"),
                D("navigator.copyLocalPaths", ContextMenuContext.NavigatorWorkspace, "Copy local paths")
            ],
            [ContextMenuContext.PendingOpenedFile] =
            [
                D("pending.opened.open", ContextMenuContext.PendingOpenedFile, "Open"),
                D("pending.opened.showInNavigator", ContextMenuContext.PendingOpenedFile, "Show in Navigator"),
                D("pending.opened.showInHistory", ContextMenuContext.PendingOpenedFile, "Show in History"),
                D("pending.opened.showInRevisionGraph", ContextMenuContext.PendingOpenedFile, "Show in Revision Graph"),
                D("pending.opened.blame", ContextMenuContext.PendingOpenedFile, "Blame"),
                D("pending.opened.diffHave", ContextMenuContext.PendingOpenedFile, "Diff against have"),
                D("pending.opened.diffShelved", ContextMenuContext.PendingOpenedFile, "Diff against shelved"),
                D("pending.opened.diffLatest", ContextMenuContext.PendingOpenedFile, "Diff against latest"),
                D("pending.opened.resolve", ContextMenuContext.PendingOpenedFile, "Resolve..."),
                D("pending.opened.label.tag", ContextMenuContext.PendingOpenedFile, "Tag with Label..."),
                D("pending.opened.moveToChangelist", ContextMenuContext.PendingOpenedFile, "Move to Another Changelist..."),
                D("pending.opened.submit", ContextMenuContext.PendingOpenedFile, "Submit..."),
                D("pending.opened.revert", ContextMenuContext.PendingOpenedFile, "Revert"),
                D("pending.opened.revertIfUnchanged", ContextMenuContext.PendingOpenedFile, "Revert If Unchanged"),
                D("pending.opened.shelve", ContextMenuContext.PendingOpenedFile, "Shelve"),
                D("pending.opened.copyDepotPath", ContextMenuContext.PendingOpenedFile, "Copy depot path"),
                D("pending.opened.copyDepotPaths", ContextMenuContext.PendingOpenedFile, "Copy depot paths"),
                D("pending.opened.copyLocalPath", ContextMenuContext.PendingOpenedFile, "Copy local path"),
                D("pending.opened.copyLocalPaths", ContextMenuContext.PendingOpenedFile, "Copy local paths")
            ],
            [ContextMenuContext.PendingShelvedFile] =
            [
                D("pending.shelved.open", ContextMenuContext.PendingShelvedFile, "Open"),
                D("pending.shelved.showInNavigator", ContextMenuContext.PendingShelvedFile, "Show in Navigator"),
                D("pending.shelved.showInHistory", ContextMenuContext.PendingShelvedFile, "Show in History"),
                D("pending.shelved.showInRevisionGraph", ContextMenuContext.PendingShelvedFile, "Show in Revision Graph"),
                D("pending.shelved.blame", ContextMenuContext.PendingShelvedFile, "Blame head revision"),
                D("pending.shelved.diffWorkspace", ContextMenuContext.PendingShelvedFile, "Diff against workspace"),
                D("pending.shelved.diffHave", ContextMenuContext.PendingShelvedFile, "Diff against have"),
                D("pending.shelved.diffLatest", ContextMenuContext.PendingShelvedFile, "Diff against latest"),
                D("pending.shelved.unshelve", ContextMenuContext.PendingShelvedFile, "Unshelve"),
                D("pending.shelved.delete", ContextMenuContext.PendingShelvedFile, "Delete shelved file"),
                D("pending.shelved.copyDepotPath", ContextMenuContext.PendingShelvedFile, "Copy depot path"),
                D("pending.shelved.copyDepotPaths", ContextMenuContext.PendingShelvedFile, "Copy depot paths"),
                D("pending.shelved.copyLocalPath", ContextMenuContext.PendingShelvedFile, "Copy local path"),
                D("pending.shelved.copyLocalPaths", ContextMenuContext.PendingShelvedFile, "Copy local paths")
            ],
            [ContextMenuContext.PendingChangelist] =
            [
                D("pending.changelist.view", ContextMenuContext.PendingChangelist, "View Pending Changelist"),
                D("pending.changelist.copyNumber", ContextMenuContext.PendingChangelist, "Copy Pending Changelist Number"),
                D("pending.changelist.edit", ContextMenuContext.PendingChangelist, "Edit Pending Changelist"),
                D("pending.refreshAll", ContextMenuContext.PendingChangelist, "Refresh All Pending Changelists"),
                D("pending.refreshChangelist", ContextMenuContext.PendingChangelist, "Refresh Pending Changelist"),
                D("pending.changelist.shelveAll", ContextMenuContext.PendingChangelist, "Shelve all files"),
                D("pending.changelist.deleteShelvedAll", ContextMenuContext.PendingChangelist, "Delete all shelved files"),
                D("pending.changelist.revertAll", ContextMenuContext.PendingChangelist, "Revert all files"),
                D("pending.changelist.revertUnchangedAll", ContextMenuContext.PendingChangelist, "Revert all unchanged files"),
                D("pending.changelist.moveAllFilesToChangelist", ContextMenuContext.PendingChangelist, "Move All Files to Another Changelist..."),
                D("pending.changelist.createReview", ContextMenuContext.PendingChangelist, "Create Review"),
                D("pending.changelist.showCodeReview", ContextMenuContext.PendingChangelist, "Show Code Review"),
                D("pending.changelist.resolve", ContextMenuContext.PendingChangelist, "Resolve..."),
                D("pending.changelist.submit", ContextMenuContext.PendingChangelist, "Submit..."),
                D("pending.changelist.delete", ContextMenuContext.PendingChangelist, "Delete changelist"),
                D("pending.changelist.ungroup", ContextMenuContext.PendingChangelist, "Ungroup change")
            ],
            [ContextMenuContext.HistoryChangelist] =
            [
                D("history.changelist.view", ContextMenuContext.HistoryChangelist, "View Submitted Changelist"),
                D("history.changelist.undo", ContextMenuContext.HistoryChangelist, "Undo Changes..."),
                D("history.changelist.label.tag", ContextMenuContext.HistoryChangelist, "Tag with Label..."),
                D("history.changelist.copy", ContextMenuContext.HistoryChangelist, "Copy Submitted Changelist Number"),
                D("history.refreshFolder", ContextMenuContext.HistoryChangelist, "Refresh Folder History")
            ],
            [ContextMenuContext.HistoryFileRevision] =
            [
                D("history.file.getRevision", ContextMenuContext.HistoryFileRevision, "Get This Revision"),
                D("history.file.undo", ContextMenuContext.HistoryFileRevision, "Undo Changes..."),
                D("history.file.label.tag", ContextMenuContext.HistoryFileRevision, "Tag with Label..."),
                D("history.file.openChangeDetails", ContextMenuContext.HistoryFileRevision, "Open Changelist Details"),
                D("history.file.diffPrevious", ContextMenuContext.HistoryFileRevision, "Diff Against Previous"),
                D("history.file.diffWorkspace", ContextMenuContext.HistoryFileRevision, "Diff Against Workspace"),
                D("history.file.blameRevision", ContextMenuContext.HistoryFileRevision, "Blame This Revision"),
                D("history.refreshRevision", ContextMenuContext.HistoryFileRevision, "Refresh Revision")
            ],
            [ContextMenuContext.SubmittedChangeFile] =
            [
                D("submitted.file.open", ContextMenuContext.SubmittedChangeFile, "Open"),
                D("submitted.file.showInNavigator", ContextMenuContext.SubmittedChangeFile, "Show in Navigator"),
                D("submitted.file.showInHistory", ContextMenuContext.SubmittedChangeFile, "Show in History"),
                D("submitted.file.showInRevisionGraph", ContextMenuContext.SubmittedChangeFile, "Show in Revision Graph"),
                D("submitted.file.blameAtRevision", ContextMenuContext.SubmittedChangeFile, "Blame at revision"),
                D("submitted.file.diffPrevious", ContextMenuContext.SubmittedChangeFile, "Diff against previous"),
                D("submitted.file.diffWorkspace", ContextMenuContext.SubmittedChangeFile, "Diff against workspace"),
                D("submitted.file.label.tag", ContextMenuContext.SubmittedChangeFile, "Tag with Label..."),
                D("submitted.file.openDiffNewTab", ContextMenuContext.SubmittedChangeFile, "Open diff in new tab"),
                D("submitted.file.diffLatest", ContextMenuContext.SubmittedChangeFile, "Diff against latest revision"),
                D("submitted.file.copyDepotPath", ContextMenuContext.SubmittedChangeFile, "Copy depot path"),
                D("submitted.file.copyDepotPaths", ContextMenuContext.SubmittedChangeFile, "Copy depot paths"),
                D("submitted.file.copyLocalPath", ContextMenuContext.SubmittedChangeFile, "Copy local path"),
                D("submitted.file.copyLocalPaths", ContextMenuContext.SubmittedChangeFile, "Copy local paths")
            ],
            [ContextMenuContext.LabelFile] =
            [
                D("labels.file.showInNavigator", ContextMenuContext.LabelFile, "Show in Navigator"),
                D("labels.file.showInHistory", ContextMenuContext.LabelFile, "Show in History"),
                D("labels.file.showInRevisionGraph", ContextMenuContext.LabelFile, "Show in Revision Graph"),
                D("labels.file.diffWorkspace", ContextMenuContext.LabelFile, "Diff against workspace"),
                D("labels.file.copyDepotPath", ContextMenuContext.LabelFile, "Copy depot path"),
                D("labels.file.copyDepotPaths", ContextMenuContext.LabelFile, "Copy depot paths"),
                D("labels.file.copyRevisionSpec", ContextMenuContext.LabelFile, "Copy revision spec"),
                D("labels.file.copyRevisionSpecs", ContextMenuContext.LabelFile, "Copy revision specs")
            ],
            [ContextMenuContext.WorkspaceRow] =
            [
                D("workspace.switch", ContextMenuContext.WorkspaceRow, "Switch to Workspace"),
                D("workspace.details", ContextMenuContext.WorkspaceRow, "Workspace Details"),
                D("workspace.refreshAll", ContextMenuContext.WorkspaceRow, "Refresh All Workspaces"),
                D("workspace.refreshWorkspace", ContextMenuContext.WorkspaceRow, "Refresh Workspace")
            ],
            [ContextMenuContext.StreamRow] =
            [
                D("streams.view", ContextMenuContext.StreamRow, "View Stream", importance: ContextMenuCommandImportance.Core),
                D("streams.copyPath", ContextMenuContext.StreamRow, "Copy Stream Location", importance: ContextMenuCommandImportance.Core),
                D("streams.workInStream", ContextMenuContext.StreamRow, "Work in this Stream", importance: ContextMenuCommandImportance.Core),
                D("streams.newWorkspace", ContextMenuContext.StreamRow, "New Workspace", importance: ContextMenuCommandImportance.Core),
                D("streams.createFrom", ContextMenuContext.StreamRow, "Create New Stream from Selection", importance: ContextMenuCommandImportance.Core),
                D("streams.edit", ContextMenuContext.StreamRow, "Edit Stream", importance: ContextMenuCommandImportance.Core),
                D("streams.checkout", ContextMenuContext.StreamRow, "Check Out Stream", importance: ContextMenuCommandImportance.Core),
                D("streams.checkoutEdit", ContextMenuContext.StreamRow, "Check Out and Edit Stream", importance: ContextMenuCommandImportance.Core),
                D("streams.checkoutNoInherit", ContextMenuContext.StreamRow, "Check Out and Convert Stream to noinherit", importance: ContextMenuCommandImportance.Useful),
                D("streams.showInDepotTree", ContextMenuContext.StreamRow, "Show in Depot Tree", importance: ContextMenuCommandImportance.Useful),
                D("streams.showInGraph", ContextMenuContext.StreamRow, "Show in Stream Graph", importance: ContextMenuCommandImportance.Useful)
            ]
        };
    }

    private static ContextMenuCommandDescriptor D(
        string id,
        ContextMenuContext context,
        string header,
        ContextMenuCommandImportance importance = ContextMenuCommandImportance.Useful,
        bool defaultVisible = true)
    {
        return new ContextMenuCommandDescriptor
        {
            Id = id,
            Context = context,
            Header = header,
            Importance = importance,
            DefaultVisible = defaultVisible
        };
    }
}
