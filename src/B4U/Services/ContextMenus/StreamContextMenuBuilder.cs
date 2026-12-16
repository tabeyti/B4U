using System.Collections.Generic;
using Avalonia.Controls;
using B4U.Common;
using B4U.Perforce.Records;
using B4U.ViewModels.Tools.Streams;

namespace B4U.Services.ContextMenus;

internal sealed class StreamContextMenuBuilder
{
    public void Build(MenuFlyout flyout, StreamsToolViewModel viewModel, StreamRecord? stream)
    {
        AddCommandItem(
            flyout,
            "View Stream",
            "streams.view",
            AppIconKeys.ActionViewDetails,
            stream != null,
            viewModel.ViewStreamSpecCommand,
            stream);

        AddCommandItem(
            flyout,
            "Copy Stream Location",
            "streams.copyPath",
            AppIconKeys.ActionCopy,
            stream != null,
            viewModel.CopyStreamLocationCommand,
            stream);

        AddSeparator(flyout);

        AddCommandItem(
            flyout,
            "Work in this Stream",
            "streams.workInStream",
            AppIconKeys.ActionSwitch,
            stream != null && !stream.IsCurrentWorkspaceStream,
            viewModel.WorkInStreamCommand,
            stream);

        AddCommandItem(
            flyout,
            "New Workspace",
            "streams.newWorkspace",
            AppIconKeys.EntityWorkspace,
            stream != null,
            viewModel.NewWorkspaceForStreamCommand,
            stream);

        AddCommandItem(
            flyout,
            "Create New Stream from Selection",
            "streams.createFrom",
            AppIconKeys.ActionAdd,
            stream != null,
            viewModel.CreateStreamFromCommand,
            stream);

        AddSeparator(flyout);

        AddCommandItem(
            flyout,
            "Edit Stream",
            "streams.edit",
            AppIconKeys.ActionEdit,
            stream != null,
            viewModel.EditStreamSpecCommand,
            stream);

        bool canPrivateEdit = stream != null && !stream.Type.Contains("task", System.StringComparison.OrdinalIgnoreCase);
        AddCommandItem(
            flyout,
            "Check Out Stream",
            "streams.checkout",
            AppIconKeys.ActionCheckout,
            canPrivateEdit,
            viewModel.CheckOutStreamCommand,
            stream);

        AddCommandItem(
            flyout,
            "Check Out and Edit Stream",
            "streams.checkoutEdit",
            AppIconKeys.ActionEditOutline,
            canPrivateEdit,
            viewModel.CheckOutAndEditStreamCommand,
            stream);

        AddCommandItem(
            flyout,
            "Check Out and Convert Stream to noinherit",
            "streams.checkoutNoInherit",
            AppIconKeys.ActionSwitch,
            canPrivateEdit,
            viewModel.CheckOutAndConvertToNoInheritCommand,
            stream);

        AddSeparator(flyout);

        AddCommandItem(
            flyout,
            "Show in Depot Tree",
            "streams.showInDepotTree",
            AppIconKeys.ActionShowInNavigator,
            stream != null,
            viewModel.ShowInDepotTreeCommand,
            stream);

        AddCommandItem(
            flyout,
            "Show in Stream Graph",
            "streams.showInGraph",
            AppIconKeys.ToolRevisionGraph,
            stream != null,
            viewModel.ShowInStreamGraphCommand,
            stream);
    }

    private static void AddCommandItem(
        MenuFlyout flyout,
        string header,
        string commandId,
        string iconKey,
        bool isEnabled,
        System.Windows.Input.ICommand command,
        StreamRecord? stream)
    {
        MenuItem item = ContextMenuVisualFactory.CreateMenuItem(
            header,
            ContextMenuVisualFactory.ToMenuIcon(iconKey),
            isEnabled);
        item.Tag = commandId;
        item.Command = command;
        item.CommandParameter = stream;
        flyout.Items.Add(item);
    }

    private static void AddSeparator(MenuFlyout flyout)
    {
        flyout.Items.Add(new Separator());
    }
}
