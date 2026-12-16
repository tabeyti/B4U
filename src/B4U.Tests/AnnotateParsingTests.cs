using System.Text.Json;
using System.Text.Json.Serialization;
using B4U.Perforce;

namespace B4U.Tests;

public sealed class AnnotateParsingTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    [Fact]
    public void ParseAnnotateRecords_PreservesLeadingWhitespaceAndEmptyData()
    {
        string output = """
{"depotFile":"//depot/main/a.cs","line":"1","change":"100","user":"amy","time":"1700000000","data":"    first\r\n"}
{"depotFile":"//depot/main/a.cs","line":"2","change":"101","user":"ben","time":"1700000001","data":""}
""";

        var records = PerforceServiceExtensions.ParseAnnotateRecords(output, SerializerOptions);

        Assert.Equal(2, records.Count);
        Assert.Equal("    first", records[0].Data);
        Assert.Equal(string.Empty, records[1].Data);
        Assert.Equal("100", records[0].Change);
        Assert.Equal("ben", records[1].User);
    }

    [Fact]
    public void ParseAnnotateRecords_UsesLowerBeforeUpperWhenChangeIsMissing()
    {
        string output = """
{"upper":"42","lower":"40","data":"from upper"}
{"lower":"41","data":"from lower"}
""";

        var records = PerforceServiceExtensions.ParseAnnotateRecords(output, SerializerOptions);

        Assert.Equal("40", records[0].Change);
        Assert.Equal("41", records[1].Change);
    }

    [Fact]
    public void ParseAnnotateRecords_SkipsFileHeaderRecordsWithoutData()
    {
        string output = """
{"action":"edit","change":"378","depotFile":"//depot/main/a.cs","rev":"4","time":"1438401857","type":"text"}
{"client":"seed","data":"line\r\n","lower":"375","time":"2014/03/14 18:13:41","upper":"378","user":"tim-sweeney"}
""";

        var records = PerforceServiceExtensions.ParseAnnotateRecords(output, SerializerOptions);

        Assert.Single(records);
        Assert.Equal("375", records[0].Change);
        Assert.Equal("tim-sweeney", records[0].User);
        Assert.Equal("line", records[0].Data);
        Assert.True(records[0].Time > 0);
    }

    [Fact]
    public void ParseAnnotateRecords_IgnoresMalformedLines()
    {
        string output = """
{"change":"1","data":"ok"}
not-json
{"change":"2","data":"still ok"}
""";

        var records = PerforceServiceExtensions.ParseAnnotateRecords(output, SerializerOptions);

        Assert.Equal(2, records.Count);
        Assert.Equal("ok", records[0].Data);
        Assert.Equal("still ok", records[1].Data);
    }
}
