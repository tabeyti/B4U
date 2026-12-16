using System.Text.Json;
using System.Text.Json.Serialization;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;

namespace B4U.Tests;

/// <summary>
/// Tests for parsing p4 changes output used by ChangesAsync.
/// </summary>
public sealed class ChangesAsyncParsingTests
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    [Fact]
    public void ParseChangeRecords_ParsesMultipleChanges()
    {
        string output = """
{"change":"12345","time":"1700000000","user":"alice","client":"alice-ws","desc":"First change description"}
{"change":"12346","time":"1700000100","user":"bob","client":"bob-ws","desc":"Second change description"}
{"change":"12347","time":"1700000200","user":"charlie","client":"charlie-ws","desc":"Third change"}
""";

        var records = PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            output,
            SerializerOptions,
            Serilog.Log.Logger,
            nameof(ParseChangeRecords_ParsesMultipleChanges));

        Assert.Equal(3, records.Count);
        
        Assert.Equal("12345", records[0].Change);
        Assert.Equal("alice", records[0].User);
        Assert.Equal("alice-ws", records[0].Client);
        Assert.Equal("First change description", records[0].Desc);
        Assert.Equal(1700000000, records[0].Time);
        
        Assert.Equal("12346", records[1].Change);
        Assert.Equal("bob", records[1].User);
        
        Assert.Equal("12347", records[2].Change);
        Assert.Equal("charlie", records[2].User);
    }

    [Fact]
    public void ParseChangeRecords_HandlesEmptyOutput()
    {
        string output = "";

        var records = PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            output,
            SerializerOptions,
            Serilog.Log.Logger,
            nameof(ParseChangeRecords_HandlesEmptyOutput));

        Assert.Empty(records);
    }

    [Fact]
    public void ParseChangeRecords_HandlesNullOutput()
    {
        string? output = null;

        var records = PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            output,
            SerializerOptions,
            Serilog.Log.Logger,
            nameof(ParseChangeRecords_HandlesNullOutput));

        Assert.Empty(records);
    }

    [Fact]
    public void ParseChangeRecords_IgnoresMalformedLines()
    {
        string output = """
{"change":"100","time":"1700000000","user":"alice","desc":"Good record"}
not-json-at-all
{"change":"101","time":"1700000100","user":"bob","desc":"Another good record"}
""";

        var records = PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            output,
            SerializerOptions,
            Serilog.Log.Logger,
            nameof(ParseChangeRecords_IgnoresMalformedLines));

        Assert.Equal(2, records.Count);
        Assert.Equal("100", records[0].Change);
        Assert.Equal("101", records[1].Change);
    }

    [Fact]
    public void ParseChangeRecords_ParsesMultilineDescription()
    {
        string output = """
{"change":"200","time":"1700000000","user":"dev","desc":"Line one\nLine two\nLine three"}
""";

        var records = PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            output,
            SerializerOptions,
            Serilog.Log.Logger,
            nameof(ParseChangeRecords_ParsesMultilineDescription));

        Assert.Single(records);
        Assert.Contains("Line one", records[0].Desc);
        Assert.Contains("Line two", records[0].Desc);
    }

    [Fact]
    public void ParseChangeRecords_HandlesOptionalShelvedField()
    {
        string output = """
{"change":"300","time":"1700000000","user":"dev","desc":"Has shelved","shelved":""}
{"change":"301","time":"1700000100","user":"dev","desc":"No shelved"}
""";

        var records = PerforceJsonRecordParser.ParseRecords<ChangeRecord>(
            output,
            SerializerOptions,
            Serilog.Log.Logger,
            nameof(ParseChangeRecords_HandlesOptionalShelvedField));

        Assert.Equal(2, records.Count);
        Assert.True(records[0].HasShelvedFiles);
        Assert.False(records[1].HasShelvedFiles);
    }

    [Fact]
    public void ChangeRecord_DateTime_ConvertsFromUnixTime()
    {
        var record = new ChangeRecord
        {
            Change = "123",
            Time = 1700000000,
            User = "test",
            Desc = "Test"
        };

        Assert.Equal(new DateTime(2023, 11, 14, 22, 13, 20, DateTimeKind.Utc), record.DateTime);
    }
}
