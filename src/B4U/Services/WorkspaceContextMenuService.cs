using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using B4U.Common;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.Services.ContextMenus;
using B4U.ViewModels.Tools;

namespace B4U.Services;

public sealed class WorkspaceContextMenuService : IWorkspaceContextMenuService
{
    private readonly IContextMenuComposer _composer;

    public WorkspaceContextMenuService(IContextMenuComposer composer)
    {
        _composer = composer;
    }

    public MenuFlyout BuildFor(object? contextDataContext, IReadOnlyList<object> selectedItems)
    {
        MenuFlyout flyout = new()
        {
            Placement = PlacementMode.Pointer
        };

        if (contextDataContext is WorkspacesToolViewModel workspacesViewModel)
        {
            WorkspaceRecord? selectedWorkspace = selectedItems.OfType<WorkspaceRecord>().FirstOrDefault();

            MenuItem switchItem = ContextMenuVisualFactory.CreateMenuItem(
                "Switch to Workspace",
                ContextMenuVisualFactory.ToMenuIcon(AppIconKeys.ActionSwitch),
                selectedWorkspace != null && workspacesViewModel.CanSwitchToWorkspace(selectedWorkspace));
            switchItem.Command = workspacesViewModel.SwitchToWorkspaceCommand;
            switchItem.CommandParameter = selectedWorkspace;
            flyout.Items.Add(switchItem);

            flyout.Items.Add(new Separator());

            MenuItem detailsItem = ContextMenuVisualFactory.CreateMenuItem(
                "Workspace Details",
                ContextMenuVisualFactory.ToMenuIcon(AppIconKeys.ActionViewDetails),
                selectedWorkspace != null);
            detailsItem.Command = workspacesViewModel.OpenWorkspaceDetailsCommand;
            detailsItem.CommandParameter = selectedWorkspace;
            flyout.Items.Add(detailsItem);

            flyout.Items.Add(new Separator());

            MenuItem refreshAllItem = ContextMenuVisualFactory.CreateMenuItem(
                "Refresh All Workspaces",
                ContextMenuVisualFactory.ToMenuIcon(AppIconKeys.ActionSync),
                workspacesViewModel.RefreshCommand != null);
            refreshAllItem.Command = workspacesViewModel.RefreshCommand;
            flyout.Items.Add(refreshAllItem);

            MenuItem refreshWorkspaceItem = ContextMenuVisualFactory.CreateMenuItem(
                "Refresh Workspace",
                ContextMenuVisualFactory.ToMenuIcon(AppIconKeys.ActionSync),
                selectedWorkspace != null && workspacesViewModel.RefreshCommand != null);
            refreshWorkspaceItem.Command = workspacesViewModel.RefreshCommand;
            flyout.Items.Add(refreshWorkspaceItem);
        }

        if (flyout.Items.Count == 0)
        {
            flyout.Items.Add(new MenuItem
            {
                Header = "No actions available",
                IsEnabled = false
            });
        }

        _composer.Apply(flyout, contextDataContext, selectedItems);
        return flyout;
    }
}
