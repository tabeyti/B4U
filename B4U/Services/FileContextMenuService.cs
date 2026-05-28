using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Dock.Model.ReactiveUI.Controls;
using B4U.Common;
using B4U.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.Services.ContextMenus;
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
/// Provides a reusable, context-aware file actions context menu that adapts
/// to the current view with multi-selection support.
/// </summary>
public class FileContextMenuService : IFileContextMenuService
{
    private readonly IFileContextMenuCommandRelay _commandRelay;
    private readonly IClipboardService _clipboardService;
    private readonly INotificationService _notificationService;
    private readonly IExternalToolService _externalToolService;
    private readonly ConnectionManager _connectionManager;
    private readonly NavigatorContextMenuBuilder _navigatorBuilder;
    private readonly OpenedFilesContextMenuBuilder _openedFilesBuilder;
    private readonly ShelvedFilesContextMenuBuilder _shelvedFilesBuilder;
    private readonly SubmittedFilesContextMenuBuilder _submittedFilesBuilder;
    private readonly LabelFilesContextMenuBuilder _labelFilesBuilder;
    private readonly FileContextMenuSelectionFactory _selectionFactory;
    private readonly IContextMenuComposer _contextMenuComposer;

    public FileContextMenuService(
        IFileContextMenuCommandRelay commandRelay,
        ISelectionPathResolver selectionPathResolver,
        IClipboardService clipboardService,
        INotificationService notificationService,
        IExternalToolService externalToolService,
        ConnectionManager connectionManager,
        IContextMenuComposer contextMenuComposer)
    {
        _commandRelay = commandRelay;
        _clipboardService = clipboardService;
        _notificationService = notificationService;
        _externalToolService = externalToolService;
        _connectionManager = connectionManager;
        _contextMenuComposer = contextMenuComposer;
        _navigatorBuilder = new NavigatorContextMenuBuilder(commandRelay, selectionPathResolver, clipboardService, notificationService);
        _openedFilesBuilder = new OpenedFilesContextMenuBuilder(commandRelay, clipboardService, notificationService);
        _shelvedFilesBuilder = new ShelvedFilesContextMenuBuilder(commandRelay, clipboardService, notificationService);
        _submittedFilesBuilder = new SubmittedFilesContextMenuBuilder(commandRelay, clipboardService, notificationService);
        _labelFilesBuilder = new LabelFilesContextMenuBuilder(commandRelay, clipboardService, notificationService);
        _selectionFactory = new FileContextMenuSelectionFactory();
    }

    public MenuFlyout BuildFor(object? contextDataContext, IReadOnlyList<object> selectedItems)
    {
        MenuFlyout flyout = new()
        {
            Placement = PlacementMode.Pointer
        };

        FileContextMenuSelection selection = _selectionFactory.Create(contextDataContext, selectedItems);

        switch (selection)
        {
            case NavigatorWorkspaceSelection workspaceSelection:
                _navigatorBuilder.BuildForWorkspace(flyout, workspaceSelection.SelectedItems);
                break;

            case NavigatorDepotSelection depotSelection:
                _navigatorBuilder.BuildForDepot(flyout, depotSelection.SelectedItems);
                break;

            case OpenedFilesSelection openedSelection:
                _openedFilesBuilder.Build(flyout, openedSelection.FileItems, openedSelection.DepotFiles);
                break;

            case ShelvedFilesSelection shelvedSelection:
                _shelvedFilesBuilder.Build(flyout, shelvedSelection.FileItems, shelvedSelection.DepotFiles);
                break;

            case SubmittedFilesSelection submittedSelection:
                _submittedFilesBuilder.Build(
                    flyout,
                    submittedSelection.DescribedFiles,
                    submittedSelection.DepotFiles,
                    submittedSelection.ChangeDetailsViewModel);
                break;

            case LabelFilesSelection labelSelection:
                _labelFilesBuilder.Build(flyout, labelSelection.Files, labelSelection.DepotFiles);
                break;

            default:
                AddCopyDepotPaths(flyout, selection.DepotFiles);
                break;
        }

        AddExternalTools(flyout, selection.ExternalToolContext, selection.DepotFiles, selection.NavPaths, selection.FileItems);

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

    private void AddExternalTools(
        MenuFlyout flyout,
        ExternalToolContext context,
        IReadOnlyList<string> depotFiles,
        IReadOnlyList<string> navPaths,
        IReadOnlyList<PendingFileViewModel> fileItems)
    {
        IReadOnlyList<ExternalToolDefinition> tools = _externalToolService.GetToolsForContext(context);
        if (tools.Count == 0)
        {
            return;
        }

        flyout.Items.Add(new Separator());

        foreach (ExternalToolDefinition tool in tools)
        {
            MenuItem menuItem = new()
            {
                Header = tool.Name,
                IsEnabled = true,
                Icon = CreateToolIcon(tool)
            };

            ExternalToolDefinition capturedTool = tool;
            menuItem.Click += async (_, _) => await SafeRun(async () =>
            {
                await ExecuteExternalToolAsync(capturedTool, depotFiles, navPaths, fileItems);
            });

            flyout.Items.Add(menuItem);
        }
    }

    private static object? CreateToolIcon(ExternalToolDefinition tool)
    {
        if (!string.IsNullOrEmpty(tool.IconPath) && File.Exists(tool.IconPath))
        {
            try
            {
                Bitmap bitmap = new(tool.IconPath);
                return new Image { Source = bitmap, Width = 16, Height = 16 };
            }
            catch
            {
                SvgImage svgImage = new()
                {
                    Source = SvgSource.Load(tool.IconPath, baseUri: null)
                };
                return new Image { Source = svgImage, Width = 16, Height = 16 };
            }
        }

        if (!string.IsNullOrEmpty(tool.IconKey))
        {
            return new Icon { Value = ThemeResourceResolver.ResolveIcon(tool.IconKey), FontSize = ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeH5, 16) };
        }

        return null;
    }

    private async Task ExecuteExternalToolAsync(
        ExternalToolDefinition tool,
        IReadOnlyList<string> depotFiles,
        IReadOnlyList<string> navPaths,
        IReadOnlyList<PendingFileViewModel> fileItems)
    {
        IReadOnlyList<string> allDepotFiles = depotFiles.Count > 0 ? depotFiles : navPaths;
        IReadOnlyList<string> localFiles = await _commandRelay.GetLocalPathsAsync(allDepotFiles);

        var activeConnection = _connectionManager.ActiveConnection;
        ExternalToolExecutionContext context = new()
        {
            DepotFiles = allDepotFiles,
            LocalFiles = localFiles,
            DepotDirectory = allDepotFiles.FirstOrDefault()?.Contains('/') == true
                ? string.Join("/", allDepotFiles.First().Split('/').SkipLast(1))
                : null,
            LocalDirectory = localFiles.FirstOrDefault() != null
                ? Path.GetDirectoryName(localFiles.First())
                : null,
            ChangelistNumber = fileItems.FirstOrDefault()?.Change,
            Revision = fileItems.FirstOrDefault()?.Rev,
            User = activeConnection?.User,
            Port = activeConnection?.Port,
            Client = activeConnection?.Client
        };

        ExternalToolResult result = await _externalToolService.ExecuteAsync(tool, context);

        if (result.Success)
        {
            if (tool.RefreshAfterExecution)
            {
                await _commandRelay.ApplyRefreshPlanAsync(new RefreshPlan().AddOpened("default").AddPendingList("default"));
            }
        }
        else
        {
            await _notificationService.NotifyError(
                result.ErrorMessage ?? result.StandardError ?? "Unknown error",
                $"External tool '{tool.Name}' failed");
        }
    }

    private void AddCopyDepotPaths(MenuFlyout flyout, IReadOnlyList<string> depotFiles)
    {
        MenuItem item = ContextMenuVisualFactory.CreateMenuItem(
            depotFiles.Count > 1 ? "Copy depot paths" : "Copy depot path",
            ContextMenuVisualFactory.ToMenuIcon("AppIcon.Action.Copy"),
            depotFiles.Count > 0);

        item.Click += async (_, _) => await SafeRun(async () =>
            await _clipboardService.SetTextAsync(string.Join(Environment.NewLine, depotFiles)));
        flyout.Items.Add(item);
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
}
