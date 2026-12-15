using Avalonia.Controls;
using B4U.Views.Dialogs;

namespace B4U.Tests;

public sealed class PasswordDialogViewTests
{
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void PasswordField_IsMaskedBeforeAttachingToWindow()
    {
        var view = new PasswordDialogView();
        TextBox field = Assert.IsType<TextBox>(view.FindControl<TextBox>("PerforcePassword"));

        Assert.NotEqual('\0', field.PasswordChar);
        Assert.False(field.RevealPassword);
    }
}
