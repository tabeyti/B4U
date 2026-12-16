using B4U.Common;

namespace B4U.Tests;

public sealed class DiffDisplayTextBuilderTests
{
    [Fact]
    public void Build_RemovesHiddenMarkersAtSelectedLineStarts()
    {
        const string diff = "@@ -1,2 +1,2 @@\n-old\n+new\n same";

        string result = DiffDisplayTextBuilder.Build(diff, 0, diff.Length);

        Assert.Equal("@@ -1,2 +1,2 @@\nold\nnew\nsame", result);
    }

    [Fact]
    public void Build_PreservesMarkerCharactersWhenSelectionStartsInsideLine()
    {
        const string diff = "+sum = left + right";
        int selectionStart = diff.IndexOf('+', 1);

        string result = DiffDisplayTextBuilder.Build(diff, selectionStart, diff.Length - selectionStart);

        Assert.Equal("+ right", result);
    }

    [Fact]
    public void Build_RemovesMarkersFromSubsequentCompleteLinesOnly()
    {
        const string diff = "+first\n-second";

        string result = DiffDisplayTextBuilder.Build(diff, 2, diff.Length - 2);

        Assert.Equal("irst\nsecond", result);
    }
}
