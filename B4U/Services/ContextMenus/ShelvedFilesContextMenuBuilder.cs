using Avalonia.Controls;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using System.Collections.Generic;
using System.Threading.Tasks;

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
        AddBlameAction(flyout, depotFiles);
        AddSeparator(flyout);
        AddDiffAgainstWorkspaceFileAction(flyout, fileItems);
        AddDiffAgainstHaveRevisionAction(flyout, fileItems);
        AddDiffAgainstLatestRevisionAction(flyout, depotFiles);
        AddSeparator(flyout);
        AddUnshelveAction(flyout, depotFiles);
        AddDeleteShelvedAction(flyout, depotFiles);
        AddCopyDepotPaths(flyout, depotFiles);
        AddCopyLocalPaths(flyout, depotFiles);
    }

    private void AddUnshelveAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, depotFiles.Count > 1 ? $"Unshelve {depotFiles.Count} files" : "Unshelve", ToMenuIcon("AppIcon.Action.Shelve"), depotFiles.Count > 0, async () =>
        {
            Models.CommandResult res = await CommandRelay.UnshelveFilesAsync(depotFiles);
            await CommandRelay.ApplyRefreshPlanAsync(res.Refresh);
        });
    }

    private void AddOpenAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles, bool isLocal)
    {
        AddAsyncMenuItem(flyout, "Open", ToMenuIcon("AppIcon.Action.Open"), depotFiles.Count == 1, async () =>
        {
            if (depotFiles.Count > 0)
            {
                await CommandRelay.OpenFileInEditorAsync(depotFiles[0], isLocal);
            }
        });
    }

    private void AddShowInNavigatorAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, "Show in Navigator", ToMenuIcon("AppIcon.Action.ShowInNavigator"), depotFiles.Count == 1, async () =>
        {
            if (depotFiles.Count > 0)
            {
                await CommandRelay.ShowInNavigatorAsync(depotFiles[0]);
            }
        });
    }

    private void AddShowInHistoryAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, "Show in History", ToMenuIcon("AppIcon.Action.ShowInHistory"), depotFiles.Count == 1, async () =>
        {
            if (depotFiles.Count > 0)
            {
                await CommandRelay.ShowInHistoryAsync(depotFiles[0]);
            }
        });
    }

    private void AddBlameAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, "Blame head revision", ToMenuIcon("AppIcon.Action.ShowInHistory"), depotFiles.Count == 1, async () =>
        {
            if (depotFiles.Count == 1)
            {
                await CommandRelay.ShowBlameAsync(B4U.Perforce.Models.BlameRequest.ForFileSpec(depotFiles[0]));
            }
        });
    }

    private void AddDiffAgainstWorkspaceFileAction(MenuFlyout flyout, IReadOnlyList<PendingFileViewModel> fileItems)
    {
        bool canRun = fileItems.Count == 1 && !string.IsNullOrWhiteSpace(fileItems[0].DepotFile);
        AddAsyncMenuItem(flyout, "Diff against workspace", ToMenuIcon("AppIcon.Action.Diff"), canRun, async () =>
        {
            if (!canRun) return;

            await CommandRelay.DiffShelvedFileAgainstWorkspaceAsync(fileItems[0].DepotFile);
        });
    }

    private void AddDiffAgainstHaveRevisionAction(MenuFlyout flyout, IReadOnlyList<PendingFileViewModel> fileItems)
    {
        bool canRun = fileItems.Count >= 1 && !string.IsNullOrWhiteSpace(fileItems[0].DepotFile);
        AddAsyncMenuItem(flyout, "Diff against have", ToMenuIcon("AppIcon.Action.Diff"), canRun, async () =>
        {
            if (!canRun) return;
            var tasks = new List<Task>();
            foreach (var fileItem in fileItems)
            {
                tasks.Add(CommandRelay.DiffShelvedFileAgainstHaveRevisionAsync(fileItem.DepotFile));
            }
            await Task.WhenAll(tasks);
        });
    }

    private void AddDiffAgainstLatestRevisionAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, "Diff against latest", ToMenuIcon("AppIcon.Action.Diff"), depotFiles.Count >= 1, async () =>
        {
            var tasks = new List<Task>();
            foreach (var depotFile in depotFiles)
            {
                tasks.Add(CommandRelay.DiffShelvedFileAgainstHeadRevisionAsync(depotFile));
            }
            await Task.WhenAll(tasks);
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

    private void AddCopyDepotPaths(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, depotFiles.Count > 1 ? "Copy depot paths" : "Copy depot path", ToMenuIcon("AppIcon.Action.Copy"), depotFiles.Count > 0, async () =>
            await ClipboardService.SetTextAsync(string.Join(System.Environment.NewLine, depotFiles)), insertSeparatorBefore: flyout.Items.Count > 0);
    }

    private void AddCopyLocalPaths(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, depotFiles.Count > 1 ? "Copy local paths" : "Copy local path", ToMenuIcon("AppIcon.Action.Copy"), depotFiles.Count > 0, async () =>
        {
            IReadOnlyList<string> localPaths = await CommandRelay.GetLocalPathsAsync(depotFiles);
            if (localPaths.Count > 0)
            {
                await ClipboardService.SetTextAsync(string.Join(System.Environment.NewLine, localPaths));
            }
            else
            {
                await NotificationService.NotifyWarning("No local paths found for the selected files.", "Copy Local Paths");
            }
        });
    }
}
