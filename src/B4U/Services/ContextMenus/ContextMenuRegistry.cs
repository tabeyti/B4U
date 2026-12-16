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
            [ContextMenuContext.NavigatorDepot] = NavigatorCommands(ContextMenuContext.NavigatorDepot, includeCheckoutAndOpen: true, includeMarkForAdd: false),
            [ContextMenuContext.NavigatorWorkspace] = NavigatorCommands(ContextMenuContext.NavigatorWorkspace, includeCheckoutAndOpen: false, includeMarkForAdd: true),
            [ContextMenuContext.PendingOpenedFile] = PendingOpenedFileCommands(),
            [ContextMenuContext.PendingShelvedFile] = PendingShelvedFileCommands(),
            [ContextMenuContext.PendingChangelist] =
            [
                D("pending.changelist.view", ContextMenuContext.PendingChangelist, "View Pending Changelist"),
                D("pending.changelist.edit", ContextMenuContext.PendingChangelist, "Edit Pending Changelist"),
                D("pending.changelist.submit", ContextMenuContext.PendingChangelist, "Submit..."),
                D("pending.changelist.createReview", ContextMenuContext.PendingChangelist, "Create Review"),
                D("pending.changelist.showCodeReview", ContextMenuContext.PendingChangelist, "Show Code Review"),
                D("pending.changelist.resolve", ContextMenuContext.PendingChangelist, "Resolve..."),
                D("pending.changelist.shelveAll", ContextMenuContext.PendingChangelist, "Shelve all files"),
                D("pending.changelist.moveAllFilesToChangelist", ContextMenuContext.PendingChangelist, "Move All Files to Another Changelist..."),
                D("pending.changelist.revertUnchangedAll", ContextMenuContext.PendingChangelist, "Revert all unchanged files"),
                D("pending.changelist.revertAll", ContextMenuContext.PendingChangelist, "Revert all files"),
                D("pending.changelist.deleteShelvedAll", ContextMenuContext.PendingChangelist, "Delete all shelved files"),
                D("pending.refreshChangelist", ContextMenuContext.PendingChangelist, "Refresh Pending Changelist"),
                D("pending.refreshAll", ContextMenuContext.PendingChangelist, "Refresh All Pending Changelists"),
                D("pending.changelist.copyNumber", ContextMenuContext.PendingChangelist, "Copy Pending Changelist Number"),
                D("pending.changelist.delete", ContextMenuContext.PendingChangelist, "Delete changelist"),
                D("pending.changelist.ungroup", ContextMenuContext.PendingChangelist, "Ungroup change")
            ],
            [ContextMenuContext.HistoryChangelist] =
            [
                D("history.changelist.view", ContextMenuContext.HistoryChangelist, "View Submitted Changelist"),
                D("history.changelist.bookmark", ContextMenuContext.HistoryChangelist, "Add Bookmark"),
                D("history.changelist.undo", ContextMenuContext.HistoryChangelist, "Undo Changes..."),
                D("history.changelist.label.tag", ContextMenuContext.HistoryChangelist, "Tag with Label..."),
                D("history.changelist.copy", ContextMenuContext.HistoryChangelist, "Copy Submitted Changelist Number"),
                D("history.refreshFolder", ContextMenuContext.HistoryChangelist, "Refresh Folder History")
            ],
            [ContextMenuContext.HistoryFileRevision] =
            [
                D("history.file.openChangeDetails", ContextMenuContext.HistoryFileRevision, "Open Changelist Details"),
                D("history.file.diffPrevious", ContextMenuContext.HistoryFileRevision, "Diff Against Previous"),
                D("history.file.diffWorkspace", ContextMenuContext.HistoryFileRevision, "Diff Against Workspace"),
                D("history.file.blameRevision", ContextMenuContext.HistoryFileRevision, "Blame This Revision"),
                D("history.file.getRevision", ContextMenuContext.HistoryFileRevision, "Get This Revision"),
                D("history.file.undo", ContextMenuContext.HistoryFileRevision, "Undo Changes..."),
                D("history.file.label.tag", ContextMenuContext.HistoryFileRevision, "Tag with Label..."),
                D("history.refreshRevision", ContextMenuContext.HistoryFileRevision, "Refresh Revision")
            ],
            [ContextMenuContext.SubmittedChangeFile] =
            [
                D("submitted.file.open", ContextMenuContext.SubmittedChangeFile, "Open"),
                ..ShowInCommands(ContextMenuContext.SubmittedChangeFile, "submitted.file"),
                D("submitted.file.blameAtRevision", ContextMenuContext.SubmittedChangeFile, "Blame at revision"),
                D("submitted.file.diffPrevious", ContextMenuContext.SubmittedChangeFile, "Diff against previous"),
                D("submitted.file.diffWorkspace", ContextMenuContext.SubmittedChangeFile, "Diff against workspace"),
                D("submitted.file.openDiffNewTab", ContextMenuContext.SubmittedChangeFile, "Open diff in new tab"),
                D("submitted.file.diffLatest", ContextMenuContext.SubmittedChangeFile, "Diff against latest revision"),
                D("submitted.file.label.tag", ContextMenuContext.SubmittedChangeFile, "Tag with Label..."),
                ..CopyPathCommands(ContextMenuContext.SubmittedChangeFile, "submitted.file")
            ],
            [ContextMenuContext.LabelFile] =
            [
                ..ShowInCommands(ContextMenuContext.LabelFile, "labels.file"),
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

    private static IReadOnlyList<ContextMenuCommandDescriptor> NavigatorCommands(
        ContextMenuContext context,
        bool includeCheckoutAndOpen,
        bool includeMarkForAdd)
    {
        List<ContextMenuCommandDescriptor> commands =
        [
            D("navigator.checkout", context, "Checkout")
        ];

        if (includeCheckoutAndOpen)
        {
            commands.Add(D("navigator.checkoutAndOpen", context, "Checkout and Open"));
        }

        if (includeMarkForAdd)
        {
            commands.Add(D("navigator.markForAdd", context, "Mark for Add"));
        }

        commands.AddRange(
        [
            D("navigator.markForDelete", context, "Mark for Delete"),
            D("navigator.revert", context, "Revert"),
            D("navigator.removeFromWorkspace", context, "Remove from Workspace"),
            D("navigator.getLatest", context, "Get Latest"),
            D("navigator.getRevision", context, "Get Revision..."),
            D("navigator.reconcile", context, "Reconcile..."),
            D("navigator.submit", context, "Submit..."),
            D("navigator.label.tag", context, "Tag with Label..."),
            D("navigator.refreshSelection", context, "Refresh Selection"),
            D("navigator.open", context, "Open"),
            D("navigator.showInHistory", context, "Show in History"),
            D("navigator.showInRevisionGraph", context, "Show in Revision Graph"),
            D("navigator.showInSwarm", context, "Show in Swarm"),
            D("navigator.blame", context, "Blame"),
            D("navigator.diffLatest", context, "Diff against latest revision"),
            D("navigator.bookmark", context, "Add Bookmark"),
            ..CopyPathCommands(context, "navigator")
        ]);

        return commands;
    }

    private static IReadOnlyList<ContextMenuCommandDescriptor> PendingOpenedFileCommands()
    {
        return
        [
            D("pending.opened.open", ContextMenuContext.PendingOpenedFile, "Open"),
            ..ShowInCommands(ContextMenuContext.PendingOpenedFile, "pending.opened"),
            D("pending.opened.blame", ContextMenuContext.PendingOpenedFile, "Blame"),
            D("pending.opened.diffHave", ContextMenuContext.PendingOpenedFile, "Diff against have"),
            D("pending.opened.diffShelved", ContextMenuContext.PendingOpenedFile, "Diff against shelved"),
            D("pending.opened.diffLatest", ContextMenuContext.PendingOpenedFile, "Diff against latest"),
            D("pending.opened.resolve", ContextMenuContext.PendingOpenedFile, "Resolve..."),
            D("pending.opened.getLatest", ContextMenuContext.PendingOpenedFile, "Get Latest"),
            D("pending.opened.label.tag", ContextMenuContext.PendingOpenedFile, "Tag with Label..."),
            D("pending.opened.moveToChangelist", ContextMenuContext.PendingOpenedFile, "Move to Another Changelist..."),
            D("pending.opened.submit", ContextMenuContext.PendingOpenedFile, "Submit..."),
            D("pending.opened.revert", ContextMenuContext.PendingOpenedFile, "Revert"),
            D("pending.opened.revertIfUnchanged", ContextMenuContext.PendingOpenedFile, "Revert If Unchanged"),
            D("pending.opened.shelve", ContextMenuContext.PendingOpenedFile, "Shelve"),
            ..CopyPathCommands(ContextMenuContext.PendingOpenedFile, "pending.opened")
        ];
    }

    private static IReadOnlyList<ContextMenuCommandDescriptor> PendingShelvedFileCommands()
    {
        return
        [
            D("pending.shelved.open", ContextMenuContext.PendingShelvedFile, "Open"),
            ..ShowInCommands(ContextMenuContext.PendingShelvedFile, "pending.shelved"),
            D("pending.shelved.blame", ContextMenuContext.PendingShelvedFile, "Blame head revision"),
            D("pending.shelved.diffWorkspace", ContextMenuContext.PendingShelvedFile, "Diff against workspace"),
            D("pending.shelved.diffHave", ContextMenuContext.PendingShelvedFile, "Diff against have"),
            D("pending.shelved.diffLatest", ContextMenuContext.PendingShelvedFile, "Diff against latest"),
            D("pending.shelved.unshelve", ContextMenuContext.PendingShelvedFile, "Unshelve"),
            D("pending.shelved.delete", ContextMenuContext.PendingShelvedFile, "Delete shelved file"),
            ..CopyPathCommands(ContextMenuContext.PendingShelvedFile, "pending.shelved")
        ];
    }

    private static ContextMenuCommandDescriptor[] ShowInCommands(ContextMenuContext context, string idPrefix)
    {
        return
        [
            D($"{idPrefix}.showInNavigator", context, "Show in Navigator"),
            D($"{idPrefix}.showInHistory", context, "Show in History"),
            D($"{idPrefix}.showInRevisionGraph", context, "Show in Revision Graph")
        ];
    }

    private static ContextMenuCommandDescriptor[] CopyPathCommands(ContextMenuContext context, string idPrefix)
    {
        return
        [
            D($"{idPrefix}.copyDepotPath", context, "Copy depot path"),
            D($"{idPrefix}.copyDepotPaths", context, "Copy depot paths"),
            D($"{idPrefix}.copyLocalPath", context, "Copy local path"),
            D($"{idPrefix}.copyLocalPaths", context, "Copy local paths")
        ];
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
