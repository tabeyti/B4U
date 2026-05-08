using Avalonia.Controls;
using DynamicData;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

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
        AddBlameAction(flyout, depotFiles);
        AddSeparator(flyout);
        AddDiffAgainstHaveRevisionAction(flyout, fileItems);
        AddDiffAgainstShelvedAction(flyout, depotFiles);
        AddDiffAgainstLatestRevisionAction(flyout, depotFiles);
        AddSeparator(flyout);
        AddResolveAction(flyout, fileItems);
        AddMoveToAnotherChangelistAction(flyout, fileItems, depotFiles);
        AddSubmitAction(flyout, fileItems);
        AddRevertAction(flyout, depotFiles);
        AddRevertUnchangedAction(flyout, depotFiles);
        AddShelveAction(flyout, depotFiles);
        AddCopyDepotPaths(flyout, depotFiles);
        AddCopyLocalPaths(flyout, depotFiles);
    }

    private void AddShelveAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, depotFiles.Count > 1 ? $"Shelve {depotFiles.Count} files" : "Shelve", ToMenuIcon("AppIcon.Action.Shelve"), depotFiles.Count > 0, async () =>
        {
            Models.CommandResult res = await CommandRelay.ShelveFilesAsync(depotFiles);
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
        AddAsyncMenuItem(flyout, "Blame", ToMenuIcon("AppIcon.Action.ShowInHistory"), depotFiles.Count == 1, async () =>
        {
            if (depotFiles.Count == 1)
            {
                await CommandRelay.ShowBlameAsync(B4U.Perforce.Models.BlameRequest.ForFileSpec(depotFiles[0]));
            }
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
            var tasks = new List<Task>();
            foreach (var depotFile in depotFiles)
            {
                tasks.Add(CommandRelay.DiffOpenedFileAgainstShelvedAsync(depotFile));
            }
            await Task.WhenAll(tasks);
        });
    }

    private void AddDiffAgainstHaveRevisionAction(MenuFlyout flyout, IReadOnlyList<PendingFileViewModel> fileItems)
    {
        AddAsyncMenuItem(flyout, "Diff against have", ToMenuIcon("AppIcon.Action.Diff"), fileItems.Count >= 1, async () =>
        {
            var tasks = new List<Task>();
            foreach (var file in fileItems)
            {
                tasks.Add(CommandRelay.ShowDiffRequestAsync(Models.DiffRequest.ForPendingFile(file.DepotFile, file.Action)));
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
                tasks.Add(CommandRelay.DiffAgainstLatestRevisionAsync(depotFile));
            }
            await Task.WhenAll(tasks);
        });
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
