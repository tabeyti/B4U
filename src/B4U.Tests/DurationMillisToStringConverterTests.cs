using B4U.Converters;

namespace B4U.Tests;

public sealed class DurationMillisToStringConverterTests
{
    [Fact]
    public void Convert_ReturnsMillisForSubSecondDurations()
    {
        DurationMillisToStringConverter converter = new();

        object? result = converter.Convert(
            250L,
            typeof(string),
            parameter: null,
            culture: System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal("250 millis", result);
    }

    [Fact]
    public void Convert_ReturnsSecondsForSecondDurations()
    {
        DurationMillisToStringConverter converter = new();

        object? result = converter.Convert(
            1250L,
            typeof(string),
            parameter: null,
            culture: System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal("1 secs", result);
    }

    [Fact]
    public void Convert_ReturnsMinutesForLongerDurations()
    {
        DurationMillisToStringConverter converter = new();

        object? result = converter.Convert(
            61000L,
            typeof(string),
            parameter: null,
            culture: System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal("1 mins", result);
    }
}
