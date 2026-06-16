using Avalonia.Controls;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using System.Collections.Generic;

namespace B4U.Services.ContextMenus;

internal sealed class ShelvedFilesContextMenuBuilder : FileContextMenuBuilderBase
{
    public ShelvedFilesContextMenuBuilder(
        IFileContextMenuCommandRelay commandRelay,
        IClipboardService clipboardService,
        INotificationService notificationService)
        : base(commandRelay, clipboardService, notificationService)
    {
    }

    public void Build(MenuFlyout flyout, IReadOnlyList<PendingFileViewModel> fileItems, IReadOnlyList<string> depotFiles)
    {
        AddOpenAction(flyout, depotFiles, isLocal: false);
        AddSeparator(flyout);
        AddShowInNavigatorAction(flyout, depotFiles);
        AddShowInHistoryAction(flyout, depotFiles);
        AddShowInRevisionGraphAction(flyout, depotFiles);
        AddHeadRevisionBlameAction(flyout, depotFiles);
        AddSeparator(flyout);
        AddDiffAgainstWorkspaceFileAction(flyout, fileItems);
        AddDiffAgainstHaveRevisionAction(flyout, fileItems);
        AddDiffAgainstLatestRevisionAction(flyout, depotFiles);
        AddSeparator(flyout);
        AddUnshelveAction(flyout, depotFiles);
        AddDeleteShelvedAction(flyout, depotFiles);
        AddCopyDepotPathsAction(flyout, depotFiles);
        AddCopyLocalPathsAction(flyout, depotFiles);
    }

    private void AddUnshelveAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, depotFiles.Count > 1 ? $"Unshelve {depotFiles.Count} files" : "Unshelve", ToMenuIcon("AppIcon.Action.Shelve"), depotFiles.Count > 0, async () =>
        {
            Models.CommandResult res = await CommandRelay.UnshelveFilesAsync(depotFiles);
            await CommandRelay.ApplyRefreshPlanAsync(res.Refresh);
        });
    }

    private void AddDiffAgainstWorkspaceFileAction(MenuFlyout flyout, IReadOnlyList<PendingFileViewModel> fileItems)
    {
        bool canRun = fileItems.Count >= 1;
        AddAsyncMenuItem(flyout, "Diff against workspace", ToMenuIcon("AppIcon.Action.Diff"), canRun, async () =>
        {
            if (!canRun) return;

            await RunForEachAsync(
                fileItems,
                fileItem => CommandRelay.DiffShelvedFileAgainstWorkspaceAsync(fileItem.DepotFile));
        });
    }

    private void AddDiffAgainstHaveRevisionAction(MenuFlyout flyout, IReadOnlyList<PendingFileViewModel> fileItems)
    {
        bool canRun = fileItems.Count >= 1 && !string.IsNullOrWhiteSpace(fileItems[0].DepotFile);
        AddAsyncMenuItem(flyout, "Diff against have", ToMenuIcon("AppIcon.Action.Diff"), canRun, async () =>
        {
            if (!canRun) return;
            await RunForEachAsync(fileItems, fileItem => CommandRelay.DiffShelvedFileAgainstHaveRevisionAsync(fileItem.DepotFile));
        });
    }

    private void AddDiffAgainstLatestRevisionAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, "Diff against latest", ToMenuIcon("AppIcon.Action.Diff"), depotFiles.Count >= 1, async () =>
        {
            await RunForEachAsync(depotFiles, depotFile => CommandRelay.DiffShelvedFileAgainstHeadRevisionAsync(depotFile));
        });
    }

    private void AddDeleteShelvedAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(
            flyout, 
            depotFiles.Count > 1 ? $"Delete {depotFiles.Count} shelved files" : "Delete shelved file", ToMenuIcon("AppIcon.Action.Delete"), depotFiles.Count > 0, 
            async () =>
            {
                Models.CommandResult res = await CommandRelay.DeleteShelvedFilesAsync(depotFiles);
                await CommandRelay.ApplyRefreshPlanAsync(res.Refresh);
            },
            false,
            "AppBrush.Danger"
        );
    }

    private void AddHeadRevisionBlameAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles) =>
        base.AddBlameAction(flyout, depotFiles, "Blame head revision");
}
