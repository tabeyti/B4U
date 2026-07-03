using System.Text.Json;
using B4U.Perforce.Parsing;
using Serilog;

namespace B4U.Tests;

public sealed class PerforceJsonRecordParserTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
    };

    private static readonly ILogger Logger = new LoggerConfiguration().CreateLogger();

    [Fact]
    public void ParseRecords_ValidRecords_ReturnsAll()
    {
        const string output = """
{"name":"alpha","include":true}
{"name":"beta","include":false}
""";

        IReadOnlyList<TestRecord> records = PerforceJsonRecordParser.ParseRecords<TestRecord>(
            output,
            JsonOptions,
            Logger,
            "ParseRecords_ValidRecords_ReturnsAll");

        Assert.Equal(2, records.Count);
        Assert.Equal("alpha", records[0].Name);
        Assert.Equal("beta", records[1].Name);
    }

    [Fact]
    public void ParseRecords_EmptyOutput_ReturnsEmpty()
    {
        IReadOnlyList<TestRecord> records = PerforceJsonRecordParser.ParseRecords<TestRecord>(
            "  \r\n\t",
            JsonOptions,
            Logger,
            "ParseRecords_EmptyOutput_ReturnsEmpty");

        Assert.Empty(records);
    }

    [Fact]
    public void ParseRecords_MalformedLine_SkipsInvalidAndKeepsValid()
    {
        const string output = """
{"name":"alpha","include":true}
{not-json
{"name":"beta","include":true}
""";

        IReadOnlyList<TestRecord> records = PerforceJsonRecordParser.ParseRecords<TestRecord>(
            output,
            JsonOptions,
            Logger,
            "ParseRecords_MalformedLine_SkipsInvalidAndKeepsValid");

        Assert.Equal(2, records.Count);
        Assert.Equal("alpha", records[0].Name);
        Assert.Equal("beta", records[1].Name);
    }

    [Fact]
    public void ParseRecords_JsonStringLine_SkipsWithoutDeserializingAsRecord()
    {
        const string output = """
{"name":"alpha","include":true}
"//depot/main/file.cs - can't change from change 389 - use 'reopen'"
{"name":"beta","include":true}
""";

        IReadOnlyList<TestRecord> records = PerforceJsonRecordParser.ParseRecords<TestRecord>(
            output,
            JsonOptions,
            Logger,
            "ParseRecords_JsonStringLine_SkipsWithoutDeserializingAsRecord");

        Assert.Equal(2, records.Count);
        Assert.Equal("alpha", records[0].Name);
        Assert.Equal("beta", records[1].Name);
    }

    [Fact]
    public void ParseRecords_JsonElementRecords_SkipsNonObjectsAndKeepsValidRecords()
    {
        IReadOnlyList<JsonElement> elements =
        [
            CreateElement("""{"name":"alpha","include":true}"""),
            CreateElement("\"//depot/main/file.cs - informational message\""),
            CreateElement("""{"name":"beta","include":true}""")
        ];

        IReadOnlyList<TestRecord> records = PerforceJsonRecordParser.ParseRecords<TestRecord>(
            elements,
            JsonOptions,
            Logger,
            "ParseRecords_JsonElementRecords_SkipsNonObjectsAndKeepsValidRecords");

        Assert.Equal(2, records.Count);
        Assert.Equal("alpha", records[0].Name);
        Assert.Equal("beta", records[1].Name);
    }

    [Fact]
    public void ParseJsonElements_MalformedLine_SkipsInvalidAndKeepsValid()
    {
        const string output = """
{"name":"alpha","include":true}
{not-json
{"name":"beta","include":true}
""";

        IReadOnlyList<JsonElement> elements = PerforceJsonRecordParser.ParseJsonElements(
            output,
            Logger,
            "ParseJsonElements_MalformedLine_SkipsInvalidAndKeepsValid");

        Assert.Equal(2, elements.Count);
        Assert.Equal("alpha", elements[0].GetProperty("name").GetString());
        Assert.Equal("beta", elements[1].GetProperty("name").GetString());
    }

    [Fact]
    public void ParseRecords_StringRecords_ReturnsNonEmptyLines()
    {
        const string output = "first\n\nsecond\r\n  \nthird";

        IReadOnlyList<string> records = PerforceJsonRecordParser.ParseRecords<string>(
            output,
            JsonOptions,
            Logger,
            "ParseRecords_StringRecords_ReturnsNonEmptyLines");

        Assert.Equal(["first", "second", "third"], records);
    }

    [Fact]
    public void ParseRecords_Filter_AppliesPredicate()
    {
        const string output = """
{"name":"alpha","include":true}
{"name":"beta","include":false}
{"name":"gamma","include":true}
""";

        IReadOnlyList<TestRecord> records = PerforceJsonRecordParser.ParseRecords<TestRecord>(
            output,
            JsonOptions,
            Logger,
            "ParseRecords_Filter_AppliesPredicate",
            element => element.TryGetProperty("include", out JsonElement include) && include.GetBoolean());

        Assert.Equal(2, records.Count);
        Assert.Equal("alpha", records[0].Name);
        Assert.Equal("gamma", records[1].Name);
    }

    [Fact]
    public void ParseSingle_ReturnsFirstMatchingRecord()
    {
        const string output = """
{"name":"alpha","include":false}
{"name":"beta","include":true}
{"name":"gamma","include":true}
""";

        TestRecord? record = PerforceJsonRecordParser.ParseSingle<TestRecord>(
            output,
            JsonOptions,
            Logger,
            "ParseSingle_ReturnsFirstMatchingRecord",
            element => element.TryGetProperty("include", out JsonElement include) && include.GetBoolean());

        Assert.NotNull(record);
        Assert.Equal("beta", record!.Name);
    }

    private static JsonElement CreateElement(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private sealed class TestRecord
    {
        public string Name { get; set; } = string.Empty;
        public bool Include { get; set; }
    }
}
