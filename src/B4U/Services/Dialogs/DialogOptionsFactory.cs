using Ursa.Controls;

namespace B4U.Services.Dialogs;

internal static class DialogOptionsFactory
{
    public static DialogOptions CreateDialogOptions(string? title = null, bool canResize = false, bool canDragMove = false)
    {
        return new DialogOptions
        {
            Title = title,
            Mode = DialogMode.None,
            Button = DialogButton.None,
            CanResize = canResize,
            CanDragMove = canDragMove,
            StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
        };
    }

    public static OverlayDialogOptions CreateCenteredOverlayOptions(string title)
    {
        return new OverlayDialogOptions
        {
            Title = title,
            HorizontalAnchor = HorizontalPosition.Center,
            VerticalAnchor = VerticalPosition.Center,
            CanLightDismiss = true,
            CanDragMove = true,
            IsCloseButtonVisible = true
        };
    }
}
