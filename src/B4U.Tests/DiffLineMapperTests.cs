using B4U.Common;

namespace B4U.Tests;

public sealed class DiffLineMapperTests
{
    [Fact]
    public void EmptyDiffText_ReturnsEmptyMap()
    {
        var result = DiffLineMapper.BuildMap(string.Empty);
        Assert.Empty(result);
    }

    [Fact]
    public void NullDiffText_ReturnsEmptyMap()
    {
        var result = DiffLineMapper.BuildMap(null!);
        Assert.Empty(result);
    }

    [Fact]
    public void EmptyLineInsideChunk_DoesNotThrow()
    {
        // Regression: empty lines after a hunk header caused IndexOutOfRangeException on line[0]
        var diff = "--- a/file.txt\n+++ b/file.txt\n@@ -1,2 +1,2 @@\n context\n\n+added\n";
        var result = DiffLineMapper.BuildMap(diff);

        // The empty line (line 5) should be treated as a header/special marker
        var emptyMapped = result[4]; // 0-indexed: header, header, hunk, context, empty
        Assert.True(emptyMapped.IsHeader);
        Assert.Equal('\0', emptyMapped.Marker);
    }

    [Fact]
    public void NoNewlineAtEndOfFile_MarkerIsTreatedAsHeader()
    {
        var diff = "--- a/file.txt\n+++ b/file.txt\n@@ -1,2 +1,1 @@\n-removed\n\\ No newline at end of file\n context\n";
        var result = DiffLineMapper.BuildMap(diff);

        // "\\ No newline at end of file" should be a header line
        var noNewlineLine = result[3]; // header, header, hunk, removed, backslash
        Assert.Equal('-', noNewlineLine.Marker);

        var backslashLine = result[4];
        Assert.True(backslashLine.IsHeader);
        Assert.Equal('\0', backslashLine.Marker);
    }

    [Fact]
    public void StandardHunk_MapsLineNumbersCorrectly()
    {
        var diff = "--- a/file.txt\n+++ b/file.txt\n@@ -10,3 +10,3 @@\n context\n-old\n+new\n";
        var result = DiffLineMapper.BuildMap(diff);

        // Line 1: --- header
        Assert.True(result[0].IsHeader);
        // Line 2: +++ header
        Assert.True(result[1].IsHeader);
        // Line 3: @@ hunk header
        Assert.True(result[2].IsHeader);

        // Line 4: context (old=10, new=10)
        Assert.Equal(' ', result[3].Marker);
        Assert.Equal(10, result[3].OldLine);
        Assert.Equal(10, result[3].NewLine);

        // Line 5: -old (old=11)
        Assert.Equal('-', result[4].Marker);
        Assert.Equal(11, result[4].OldLine);
        Assert.Null(result[4].NewLine);

        // Line 6: +new (new=11)
        Assert.Equal('+', result[5].Marker);
        Assert.Null(result[5].OldLine);
        Assert.Equal(11, result[5].NewLine);
    }
}
