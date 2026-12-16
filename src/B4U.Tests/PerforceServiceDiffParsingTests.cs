using B4U.Perforce;
using B4U.Perforce.Parsing;

namespace B4U.Tests;

public sealed class PerforceServiceDiffParsingTests
{
    [Fact]
    public void ParseDiffFiles_ParsesSingleFileAndChunk()
    {
        const string diffText = """
--- //depot/main/foo.cs	2026-03-09 12:00:00 +0000
+++ C:\ws\foo.cs	2026-03-09 12:00:00 +0000
@@ -1,3 +1,3 @@
 using System;
-class OldName {}
+class NewName {}
""";

        var results = PerforceDiffParser.ParseDiffFiles(diffText, 8);

        var file = Assert.Single(results);
        Assert.False(file.IsDiff2);
        Assert.Equal(".cs", file.Extension);
        Assert.Equal("//depot/main/foo.cs", file.LeftFile);
        Assert.Equal(@"C:\ws\foo.cs", file.RightFile);
        Assert.Equal(8, file.NumContextLines);

        var chunk = Assert.Single(file.Chunks);
        Assert.NotNull(chunk.RangeInfo);
        Assert.Equal(1, chunk.RangeInfo!.OldStart);
        Assert.Equal(3, chunk.RangeInfo.OldCount);
        Assert.Equal(1, chunk.RangeInfo.NewStart);
        Assert.Equal(3, chunk.RangeInfo.NewCount);
        Assert.Contains("-class OldName {}", chunk.Text, StringComparison.Ordinal);
        Assert.Contains("+class NewName {}", chunk.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ParseDiff2Files_IgnoresIdenticalBlocksAndParsesDiffBlock()
    {
        const string diff2Text = """
==== //depot/main/same.txt#1 (text) - //client/main/same.txt#1 (text) ==== identical
==== //depot/main/code.cs#5 (text) - //client/main/code.cs#6 (text) ====
@@ -10,2 +10,3 @@
 line one
-line two
+line two changed
+line three
""";

        var results = PerforceDiffParser.ParseDiff2Files(diff2Text, 5);

        var file = Assert.Single(results);
        Assert.True(file.IsDiff2);
        Assert.Equal(".cs", file.Extension);
        Assert.Equal("//depot/main/code.cs#5", file.LeftFile);
        Assert.Equal("//client/main/code.cs#6", file.RightFile);
        Assert.Equal(5, file.NumContextLines);

        var chunk = Assert.Single(file.Chunks);
        Assert.NotNull(chunk.RangeInfo);
        Assert.Equal(10, chunk.RangeInfo!.OldStart);
        Assert.Equal(2, chunk.RangeInfo.OldCount);
        Assert.Equal(10, chunk.RangeInfo.NewStart);
        Assert.Equal(3, chunk.RangeInfo.NewCount);
    }

    [Theory]
    [InlineData("//depot/main/file.cs#4", ".cs")]
    [InlineData("//depot/main/file.txt@12345", ".txt")]
    [InlineData("//depot/main/noext", "")]
    public void GetDepotExtension_HandlesRevisionsAndChanges(string depotPath, string expectedExtension)
    {
        var extension = PerforceDiffParser.GetDepotExtension(depotPath);
        Assert.Equal(expectedExtension, extension);
    }
}

