using System;
using B4U.Perforce;
using Serilog;
using Xunit;

namespace B4U.Tests;

public sealed class ReconcilePreviewParsingTests
{
    [Fact]
    public void ParseStatusPreviewOutput_SkipsBadLines_AndKeepsGoodRecords()
    {
        const string output = """
{"action":"edit","path":"C:\\workspace\\file-a.txt","clientFile":"C:\\workspace\\file-a.txt"}
Translation of file content failed near line 1 file C:\workspace\broken.rc
{"action":"add","path":"C:\\workspace\\file-b.txt","clientFile":"C:\\workspace\\file-b.txt"}
""";

        var results = PerforceServiceExtensions.ParseStatusPreviewOutput(
            output,
            new PerforceService(new LoggerConfiguration().CreateLogger()).SerializerOptions,
            new LoggerConfiguration().CreateLogger());

        Assert.Collection(
            results,
            first =>
            {
                Assert.Equal("edit", first.Action);
                Assert.Equal(@"C:\workspace\file-a.txt", first.LocalPath);
            },
            second =>
            {
                Assert.Equal("add", second.Action);
                Assert.Equal(@"C:\workspace\file-b.txt", second.LocalPath);
            });
    }
}
