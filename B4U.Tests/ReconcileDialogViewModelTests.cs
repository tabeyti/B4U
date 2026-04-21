using B4U.Perforce.Records;
using B4U.ViewModels.Dialogs;
using Xunit;

namespace B4U.Tests;

public sealed class ReconcileDialogViewModelTests
{
    [Theory]
    [InlineData("shader.cpp")]
    [InlineData("move/add")]
    [InlineData("C:\\workspace\\src")]
    [InlineData("text")]
    public void MatchesTextFilter_RecognizesCommonReconcileFields(string filter)
    {
        var item = new ReconcilePreviewItem(new ReconcilePreviewRecord
        {
            Action = "move/add",
            Path = @"C:\workspace\src\shader.cpp",
            DepotFile = "//depot/main/src/shader.cpp",
            Type = "text"
        });

        Assert.True(ReconcileDialogViewModel.MatchesTextFilter(item, filter));
    }
}
