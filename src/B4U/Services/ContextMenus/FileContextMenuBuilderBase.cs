using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using B4U.Models;
using B4U.Perforce.Models;
using B4U.Services.Base;

namespace B4U.Services.ContextMenus;

internal abstract class FileContextMenuBuilderBase
{
    protected FileContextMenuBuilderBase(
        IFileContextMenuCommandRelay commandRelay,
        IClipboardService clipboardService,
        INotificationService notificationService)
    {
        CommandRelay = commandRelay;
        ClipboardService = clipboardService;
        NotificationService = notificationService;
    }

    protected IFileContextMenuCommandRelay CommandRelay { get; }

    protected IClipboardService ClipboardService { get; }

    protected INotificationService NotificationService { get; }

    protected void AddSeparator(MenuFlyout flyout)
    {
        flyout.Items.Add(new Separator());
    }

    protected void AddAsyncMenuItem(
        MenuFlyout flyout,
        string header,
        object? icon,
        bool isEnabled,
        Func<Task> onClick,
        bool insertSeparatorBefore = false,
        string? foregroundResourceKey = null)
    {
        if (insertSeparatorBefore)
        {
            AddSeparator(flyout);
        }

        MenuItem item = ContextMenuVisualFactory.CreateMenuItem(header, icon, isEnabled, foregroundResourceKey);

        item.Click += async (_, _) => await SafeRun(onClick);
        flyout.Items.Add(item);
    }

    protected async Task SafeRun(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            await NotificationService.NotifyError(ex, "Action failed");
        }
    }

    protected static Control ToMenuIcon(string key, string? foregroundResourceKey = null) =>
        ContextMenuVisualFactory.ToMenuIcon(key, foregroundResourceKey);

    protected string GetSubmitMenuHeader()
    {
        ExternalToolDefinition? overrideTool = CommandRelay.GetSubmitOverrideTool();
        return overrideTool != null
            ? $"Submit via {overrideTool.Name}..."
            : "Submit...";
    }

    protected object? GetSubmitMenuIcon()
    {
        ExternalToolDefinition? overrideTool = CommandRelay.GetSubmitOverrideTool();
        return overrideTool != null
            ? ContextMenuVisualFactory.CreateExternalToolIcon(overrideTool)
            : ToMenuIcon("AppIcon.Entity.Commit", "AppBrush.Danger");
    }

    protected void AddOpenAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles, bool isLocal)
    {
        AddAsyncMenuItem(flyout, "Open", ToMenuIcon("AppIcon.Action.Open"), depotFiles.Count == 1, async () =>
        {
            if (depotFiles.Count > 0)
            {
                await CommandRelay.OpenFileInEditorAsync(depotFiles[0], isLocal);
            }
        });
    }

    protected void AddShowInNavigatorAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, "Show in Navigator", ToMenuIcon("AppIcon.Action.ShowInNavigator"), depotFiles.Count == 1, async () =>
        {
            if (depotFiles.Count > 0)
            {
                await CommandRelay.ShowInNavigatorAsync(depotFiles[0]);
            }
        });
    }

    protected void AddShowInHistoryAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, "Show in History", ToMenuIcon("AppIcon.Action.ShowInHistory"), depotFiles.Count == 1, async () =>
        {
            if (depotFiles.Count > 0)
            {
                await CommandRelay.ShowInHistoryAsync(depotFiles[0]);
            }
        });
    }

    protected void AddShowInRevisionGraphAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(flyout, "Show in Revision Graph", ToMenuIcon("AppIcon.Tool.RevisionGraph"), depotFiles.Count == 1, async () =>
        {
            if (depotFiles.Count == 1)
            {
                await CommandRelay.ShowInRevisionGraphAsync(depotFiles[0]);
            }
        });
    }

    protected void AddShowInActions(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddShowInNavigatorAction(flyout, depotFiles);
        AddShowInHistoryAction(flyout, depotFiles);
        AddShowInRevisionGraphAction(flyout, depotFiles);
    }

    protected void AddBlameAction(
        MenuFlyout flyout,
        IReadOnlyList<string> depotFiles,
        string header = "Blame")
    {
        AddAsyncMenuItem(flyout, header, ToMenuIcon("AppIcon.Tool.Blame"), depotFiles.Count == 1, async () =>
        {
            if (depotFiles.Count == 1)
            {
                await CommandRelay.ShowBlameAsync(BlameRequest.ForFileSpec(depotFiles[0]));
            }
        });
    }

    protected void AddCopyDepotPathsAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(
            flyout,
            depotFiles.Count > 1 ? "Copy depot paths" : "Copy depot path",
            ToMenuIcon("AppIcon.Action.Copy"),
            depotFiles.Count > 0,
            async () => await ClipboardService.SetTextAsync(string.Join(Environment.NewLine, depotFiles)),
            insertSeparatorBefore: flyout.Items.Count > 0);
    }

    protected void AddCopyLocalPathsAction(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        AddAsyncMenuItem(
            flyout,
            depotFiles.Count > 1 ? "Copy local paths" : "Copy local path",
            ToMenuIcon("AppIcon.Action.Copy"),
            depotFiles.Count > 0,
            async () =>
            {
                IReadOnlyList<string> localPaths = await CommandRelay.GetLocalPathsAsync(depotFiles);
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

    protected void AddDiffEachDepotFileAction(
        MenuFlyout flyout,
        string header,
        IReadOnlyList<string> depotFiles,
        Func<string, Task> action)
    {
        AddAsyncMenuItem(flyout, header, ToMenuIcon("AppIcon.Action.Diff"), depotFiles.Count >= 1, async () =>
        {
            await RunForEachAsync(depotFiles, action);
        });
    }

    protected void AddTagWithLabelForDepotPathsAction(
        MenuFlyout flyout,
        IReadOnlyList<string> depotFiles,
        bool workspaceRevisions)
    {
        AddAsyncMenuItem(
            flyout,
            "Tag with Label...",
            ToMenuIcon("AppIcon.Tool.Labels"),
            depotFiles.Count > 0,
            async () => await CommandRelay.ShowTagWithLabelForDepotPathsAsync(depotFiles, workspaceRevisions));
    }

    protected static async Task RunForEachAsync<TValue>(
        IReadOnlyList<TValue> values,
        Func<TValue, Task> action)
    {
        Task[] tasks = values.Select(action).ToArray();
        await Task.WhenAll(tasks);
    }
}
