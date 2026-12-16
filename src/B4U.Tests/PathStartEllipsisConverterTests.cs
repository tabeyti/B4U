using B4U.Converters;

namespace B4U.Tests;

public sealed class PathStartEllipsisConverterTests
{
    [Fact]
    public void Convert_ReturnsOriginalTextWhenItFits()
    {
        PathStartEllipsisConverter converter = new();

        object? result = converter.Convert(
            "C:\\src\\B4U\\file.txt",
            typeof(string),
            64,
            System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal("C:\\src\\B4U\\file.txt", result);
    }

    [Fact]
    public void Convert_TrimsFromStartAndKeepsFilename()
    {
        PathStartEllipsisConverter converter = new();

        object? result = converter.Convert(
            "C:\\src\\B4U\\some\\very\\long\\directory\\file.txt",
            typeof(string),
            16,
            System.Globalization.CultureInfo.InvariantCulture);

        string trimmed = Assert.IsType<string>(result);
        Assert.StartsWith("...", trimmed);
        Assert.EndsWith("file.txt", trimmed);
        Assert.DoesNotContain("C:\\src", trimmed);
    }

    [Fact]
    public void Convert_TrimsFromStartAndKeepsProgressSuffix()
    {
        PathStartEllipsisConverter converter = new();

        object? result = converter.Convert(
            "C:\\src\\B4U\\some\\very\\long\\directory\\file.txt (12.3 MB/s)",
            typeof(string),
            28,
            System.Globalization.CultureInfo.InvariantCulture);

        string trimmed = Assert.IsType<string>(result);
        Assert.StartsWith("...", trimmed);
        Assert.EndsWith("file.txt (12.3 MB/s)", trimmed);
    }
}
