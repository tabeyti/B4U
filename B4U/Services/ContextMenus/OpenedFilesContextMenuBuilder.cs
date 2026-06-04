using Avalonia.Controls;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Services.ContextMenus;

internal sealed class OpenedFilesContextMenuBuilder : FileContextMenuBuilderBase
{
    public OpenedFilesContextMenuBuilder(
        IFileContextMenuCommandRelay commandRelay,
        IClipboardService clipboardService,
        INotificationService notificationService)
        : base(commandRelay, clipboardService, notificationService)
    {
    }

    public void Build(MenuFlyout flyout, IReadOnlyList<PendingFileViewModel> fileItems, IReadOnlyList<string> depotFiles)
    {
        AddOpenAction(flyout, depotFiles, isLocal: true);
        AddSeparator(flyout);
        AddShowInNavigatorAction(flyout, depotFiles);
        AddShowInHistoryAction(flyout, depotFiles);
        AddShowInRevisionGraphAction(flyout, depotFiles);
        AddBlameAction(flyout, depotFiles);
        AddSeparator(flyout);
        AddDiffAgainstHaveRevisionAction(flyout, fileItems);
        AddDiffAgainstShelvedAction(flyout, depotFiles);
        AddDiffAgainstLatestRevisionAction(flyout, depotFiles);
        AddSeparator(flyout);
        AddResolveAction(flyout, fileItems);
        AddTagWithLabelAction(flyout, depotFiles);
        AddMoveToAnotherChangelistAction(flyout, fileItems, depotFiles);
        AddSubmitAction(flyout, fileItems);
        AddRevertAction(flyout, depotFiles);
        AddRevertUnchangedAction(flyout, depotFiles);
        AddShelveAction(flyout, depotFiles);
        AddCopyDepotPathsAction(flyout, depotFiles);
        AddCopyLocalPathsAction(flyout, depotFiles);
    }

    private void AddShelveAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, depotFiles.Count > 1 ? $"Shelve {depotFiles.Count} files" : "Shelve", ToMenuIcon("AppIcon.Action.Shelve"), depotFiles.Count > 0, async () =>
        {
            Models.CommandResult res = await CommandRelay.ShelveFilesAsync(depotFiles);
            await CommandRelay.ApplyRefreshPlanAsync(res.Refresh);
        });
    }

    private void AddRevertAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, depotFiles.Count > 1 ? $"Revert {depotFiles.Count} files" : "Revert", ToMenuIcon("AppIcon.Action.Revert"), depotFiles.Count > 0, async () =>
        {
            Models.CommandResult res = await CommandRelay.RevertFilesAsync(depotFiles);
            await CommandRelay.ApplyRefreshPlanAsync(res.Refresh);
        });
    }

    private void AddRevertUnchangedAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(
            flyout,
            "Revert If Unchanged",
            ToMenuIcon("AppIcon.Action.RevertUnchanged"),
            depotFiles.Count > 0,
            async () =>
            {
                Models.CommandResult res = await CommandRelay.RevertUnchangedFilesAsync(depotFiles);
                await CommandRelay.ApplyRefreshPlanAsync(res.Refresh);
            });
    }

    private void AddMoveToAnotherChangelistAction(
        MenuFlyout flyout,
        IReadOnlyList<PendingFileViewModel> fileItems,
        IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(
            flyout,
            "Move to Another Changelist...",
            ToMenuIcon("AppIcon.Action.Move"),
            depotFiles.Count > 0,
            async () =>
            {
                string? sourceChangeId = fileItems
                    .Select(item => item.Change)
                    .FirstOrDefault(changeId => !string.IsNullOrWhiteSpace(changeId));
                string? preferredChangeId = fileItems
                    .Select(item => item.Change)
                    .Where(changeId => !string.IsNullOrWhiteSpace(changeId))
                    .Distinct(System.StringComparer.OrdinalIgnoreCase)
                    .Count() == 1
                        ? sourceChangeId
                        : CommandRelay.GetSelectedPendingChangeId();
                string? targetChangeId = await CommandRelay.PickPendingChangelistAsync(
                    "Move to Another Changelist",
                    "Move",
                    preferredChangeId);

                if (string.IsNullOrWhiteSpace(targetChangeId)
                    || string.Equals(sourceChangeId, targetChangeId, System.StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                Models.CommandResult res = await CommandRelay.ReopenFilesToChangeAsync(depotFiles, targetChangeId);
                await CommandRelay.ApplyRefreshPlanAsync(res.Refresh);
            });
    }

    private void AddSubmitAction(MenuFlyout flyout, IReadOnlyList<PendingFileViewModel> fileItems)
    {
        IReadOnlyList<string> changeIds = fileItems
            .Select(item => item.Change)
            .Where(changeId => !string.IsNullOrWhiteSpace(changeId))
            .Distinct(System.StringComparer.OrdinalIgnoreCase)
            .ToList();
        bool hasSingleNumberedChange = changeIds.Count == 1
            && !string.Equals(changeIds[0], PendingChangeViewModel.DefaultChangeId, System.StringComparison.OrdinalIgnoreCase);

        AddAsyncMenuItem(
            flyout,
            "Submit...",
            ToMenuIcon("AppIcon.Entity.Commit", "AppBrush.Danger"),
            hasSingleNumberedChange,
            async () =>
            {
                if (hasSingleNumberedChange)
                {
                    await CommandRelay.SubmitPendingChangeAsync(changeIds[0]);
                }
            },
            foregroundResourceKey: "AppBrush.Danger");
    }

    // TODO: Needs to be updated to use the helper
    private void AddResolveAction(MenuFlyout flyout, IReadOnlyList<PendingFileViewModel> fileItems)
    {
        List<PendingFileViewModel> unresolvedItems = fileItems.Where(file => file.IsUnresolved).ToList();
        bool canResolve = unresolvedItems.Count > 0 && unresolvedItems.Count == fileItems.Count;
        IReadOnlyList<string> depotFiles = unresolvedItems.Select(file => file.DepotFile).Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(System.StringComparer.OrdinalIgnoreCase).ToList();
        string? changeId = unresolvedItems.Select(file => file.Change).FirstOrDefault(id => !string.IsNullOrWhiteSpace(id));

        MenuItem item = new()
        {
            Header = depotFiles.Count > 1 ? $"Resolve {depotFiles.Count} files" : "Resolve...",
            Icon = ToMenuIcon("AppIcon.Action.Resolve"),
            IsEnabled = canResolve
        };

        item.Click += async (_, _) => await SafeRun(async () =>
        {
            if (depotFiles.Count == 0)
            {
                return;
            }

            await CommandRelay.ShowResolveToolForFilesAsync(depotFiles, changeId);
        });
        flyout.Items.Add(item);
    }

    private void AddDiffAgainstShelvedAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, "Diff against shelved", ToMenuIcon("AppIcon.Action.Diff"), depotFiles.Count >= 1, async () =>
        {
            await RunForEachAsync(depotFiles, depotFile => CommandRelay.DiffOpenedFileAgainstShelvedAsync(depotFile));
        });
    }

    private void AddDiffAgainstHaveRevisionAction(MenuFlyout flyout, IReadOnlyList<PendingFileViewModel> fileItems)
    {
        AddAsyncMenuItem(flyout, "Diff against have", ToMenuIcon("AppIcon.Action.Diff"), fileItems.Count >= 1, async () =>
        {
            await RunForEachAsync(fileItems.Select(file => Models.DiffRequest.ForPendingFile(file.DepotFile, file.Action)).ToList(), CommandRelay.ShowDiffRequestAsync);
        });
    }

    private void AddDiffAgainstLatestRevisionAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, "Diff against latest", ToMenuIcon("AppIcon.Action.Diff"), depotFiles.Count >= 1, async () =>
        {
            await RunForEachAsync(depotFiles, depotFile => CommandRelay.DiffAgainstLatestRevisionAsync(depotFile));
        });
    }

    private void AddTagWithLabelAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(
            flyout,
            "Tag with Label...",
            ToMenuIcon("AppIcon.Tool.Labels"),
            depotFiles.Count > 0,
            async () => await CommandRelay.ShowTagWithLabelForDepotPathsAsync(depotFiles, workspaceRevisions: true));
    }
}
