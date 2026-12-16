using System;
using System.Collections.Generic;
using B4U.Perforce.Records;
using B4U.Services.Tools;
using B4U.Models.TimeLapse;
using B4U.ViewModels.Tools;
using Xunit;

namespace B4U.Tests;

public sealed class TimeLapseServiceTests
{
    [Fact]
    public void BuildMetadata_UsesFileLogAndAnnotateFallbackWithoutChangeHydration()
    {
        var fileLog = new FileLogRecord
        {
            Changes = [1001, 1002],
            Times = [100, 200],
            Users = ["alice", "bob"],
            Descriptions = ["First change", "Second change"]
        };

        var annotateRecords = new List<AnnotateLineRecord>
        {
            new()
            {
                Change = "1002",
                User = "ignored",
                Time = 999
            },
            new()
            {
                Change = "999",
                User = "carol",
                Time = 300
            }
        };

        var metadata = TimeLapseService.BuildMetadata(fileLog, 2, annotateRecords);

        Assert.Equal(3, metadata.Count);
        Assert.Equal("alice", metadata["1001"].User);
        Assert.Equal("First change", metadata["1001"].Description);
        Assert.Equal("bob", metadata["1002"].User);
        Assert.Equal("Second change", metadata["1002"].Description);
        Assert.Equal("carol", metadata["999"].User);
        Assert.Equal(string.Empty, metadata["999"].Description);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(300).LocalDateTime, metadata["999"].SubmittedAt);
    }

    [Fact]
    public void FilterLinesForRevision_UsesAnnotateLowerUpperLifetime()
    {
        TimeLapseLine[] lines =
        [
            new(1, "100", 100, 300, "alice", null, "early", false, 0),
            new(2, "200", 200, 300, "bob", null, "deleted at 300", true, 0.5),
            new(3, "350", 350, 400, "carol", null, "late", false, 1)
        ];

        IReadOnlyList<TimeLapseLine> at250 = TimeLapseToolViewModel.FilterLinesForRevision(lines, 250);
        IReadOnlyList<TimeLapseLine> at300 = TimeLapseToolViewModel.FilterLinesForRevision(lines, 300);
        IReadOnlyList<TimeLapseLine> at350 = TimeLapseToolViewModel.FilterLinesForRevision(lines, 350);

        Assert.Equal(["early", "deleted at 300"], at250.Select(line => line.Text));
        Assert.Equal(["early"], at300.Select(line => line.Text));
        Assert.Equal(["late"], at350.Select(line => line.Text));
    }
}
