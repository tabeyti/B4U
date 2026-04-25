using B4U.Perforce.Records;
using B4U.ViewModels.Dialogs;
using Xunit;

namespace B4U.Tests;

public sealed class ChangeUndoDialogViewModelTests
{
    [Theory]
    [InlineData("shader.cpp")]
    [InlineData("integrate")]
    [InlineData("//depot/main/src")]
    [InlineData("opened for integrate")]
    [InlineData("text")]
    public void MatchesTextFilter_RecognizesCommonUndoFields(string filter)
    {
        var item = new ChangeUndoPreviewItem(new UndoPreviewRecord
        {
            DepotFile = "//depot/main/src/shader.cpp",
            Revision = "7",
            Action = "integrate",
            Type = "text",
            Message = "opened for integrate"
        });

        Assert.True(ChangeUndoDialogViewModel.MatchesTextFilter(item, filter));
    }

    [Theory]
    [InlineData(FileUndoMode.SingleRevision, 7, 7, "//depot/main/src/shader.cpp#7,#7")]
    [InlineData(FileUndoMode.RevisionRange, 3, 7, "//depot/main/src/shader.cpp#3,#7")]
    [InlineData(FileUndoMode.SelectedToHead, 7, 7, "//depot/main/src/shader.cpp#7,#head")]
    public void BuildFileUndoSourceSpec_FormatsPerforceUndoRevisionSpec(
        FileUndoMode mode,
        long startRevision,
        long endRevision,
        string expected)
    {
        string actual = ChangeUndoDialogViewModel.BuildFileUndoSourceSpec(
            "//depot/main/src/shader.cpp",
            7,
            mode,
            startRevision,
            endRevision);

        Assert.Equal(expected, actual);
    }
}
