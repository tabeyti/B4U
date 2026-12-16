using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using B4U.Services;
using B4U.ViewModels.Dialogs.Base;
using Serilog;
using Ursa.Controls;

namespace B4U.Tests;

public sealed class DialogEscapeTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Escape_CancelsOnlyWhenUnhandledAndIdle(bool overlay)
    {
        var viewModel = new ConfirmationDialogViewModel(Log.Logger, new NotificationService());
        UserControl view = DialogService.CreateDialogView<UserControl>(viewModel);
        var button = new Button();
        view.Content = button;

        var window = overlay
            ? new Window { Content = new CustomDialogControl { Content = view, Template = ContentTemplate() } }
            : new CustomDialogWindow { Content = view, Template = ContentTemplate() };
        window.Show();
        window.Activate();

        try
        {
            Assert.True(button.Focus());
            button.KeyDown += ConsumeEscape;
            SendEscape();
            Assert.Null(viewModel.DialogResult);
            button.KeyDown -= ConsumeEscape;

            viewModel.IsWorking = true;
            SendEscape();
            Assert.Null(viewModel.DialogResult);

            viewModel.IsWorking = false;
            SendEscape();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Assert.False(viewModel.DialogResult);
        }
        finally
        {
            window.Close();
        }

        void SendEscape() => window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
    }

    private static void ConsumeEscape(object? sender, KeyEventArgs args) => args.Handled = true;

    private static FuncControlTemplate<ContentControl> ContentTemplate() =>
        new((host, scope) => new ContentPresenter { Name = "PART_ContentPresenter", Content = host.Content }
            .RegisterInNameScope(scope));
}
