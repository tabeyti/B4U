using B4U.Services;
using System.IO;

namespace B4U.Tests;

public sealed class DocumentationServiceTests
{
    [Theory]
    [InlineData("docs/index.html", "https://tabeyti.github.io/B4U/docs/")]
    [InlineData("docs/README.md", "https://tabeyti.github.io/B4U/docs/")]
    [InlineData("docs/b4u-vs-p4v.html", "https://tabeyti.github.io/B4U/docs/b4u-vs-p4v/")]
    [InlineData("docs/tools/README.html", "https://tabeyti.github.io/B4U/docs/tools/")]
    [InlineData("docs/tools/command-log.html", "https://tabeyti.github.io/B4U/docs/tools/command-log/")]
    [InlineData("docfx/index.html", "https://tabeyti.github.io/B4U/docs/")]
    [InlineData("docfx/articles/tools/README.md", "https://tabeyti.github.io/B4U/docs/tools/")]
    public void ResolveTarget_MapsDocumentationRoutesToPublicSite(string target, string expected)
    {
        string actual = DocumentationService.ResolveTarget(target);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ResolveTarget_PreservesAbsoluteHttpUrl()
    {
        const string target = "https://example.com/docs/page/";

        string actual = DocumentationService.ResolveTarget(target);

        Assert.Equal(target, actual);
    }

    [Fact]
    public void ResolveTarget_DoesNotMapUnqualifiedRelativePathToPublicDocs()
    {
        string actual = DocumentationService.ResolveTarget("notes/readme.txt");

        Assert.False(actual.StartsWith("https://tabeyti.github.io/B4U/docs/", StringComparison.Ordinal));
        Assert.EndsWith(Path.Combine("notes", "readme.txt"), actual);
    }
}
