using Avalonia.Controls;
using B4U.Services.Base;
using System;
using System.Threading.Tasks;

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
}
