using System.Text.Json;
using B4U.Perforce;
using B4U.Perforce.Models;
using Xunit;

namespace B4U.Tests;

public sealed class PerforceUndoParsingTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
    };

    [Fact]
    public void ParseUndoOutput_TextOpenedLine_AddsFileRecord()
    {
        var result = new UndoResult();

        PerforceServiceExtensions.ParseUndoOutput(
            result,
            "//depot/main/a.txt#7 - opened for integrate\n... undid //depot/main/a.txt#7",
            JsonOptions);

        Assert.True(result.Records.Count >= 1);
        Assert.Equal("//depot/main/a.txt", result.Records[0].DepotFile);
        Assert.Equal("7", result.Records[0].Revision);
        Assert.Equal("integrate", result.Records[0].Action);
    }

    [Fact]
    public void ParseUndoOutput_JsonRecord_AddsFileRecord()
    {
        var result = new UndoResult();

        PerforceServiceExtensions.ParseUndoOutput(
            result,
            "{\"depotFile\":\"//depot/main/a.txt\",\"rev\":\"3\",\"action\":\"integrate\",\"type\":\"text\"}",
            JsonOptions);

        Assert.Single(result.Records);
        Assert.Equal("//depot/main/a.txt", result.Records[0].DepotFile);
        Assert.Equal("3", result.Records[0].Revision);
        Assert.Equal("text", result.Records[0].Type);
    }

    [Fact]
    public void ParseUndoOutput_JsonDataLine_AddsFileRecord()
    {
        var result = new UndoResult();

        PerforceServiceExtensions.ParseUndoOutput(
            result,
            "{\"data\":\"//depot/main/a.txt#3 - opened for integrate\",\"level\":0}",
            JsonOptions);

        Assert.Single(result.Records);
        Assert.Equal("//depot/main/a.txt", result.Records[0].DepotFile);
        Assert.Equal("3", result.Records[0].Revision);
    }

    [Fact]
    public void ParseUndoOutput_ErrorMessage_AddsIssue()
    {
        var result = new UndoResult();

        PerforceServiceExtensions.ParseUndoOutput(
            result,
            "can't undo file already opened",
            JsonOptions);

        PerforceIssue issue = Assert.Single(result.Issues);
        Assert.Equal(PerforceIssueSeverity.Error, issue.Severity);
    }
}
