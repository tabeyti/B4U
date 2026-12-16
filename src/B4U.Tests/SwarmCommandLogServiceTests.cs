using B4U.Models;
using B4U.Services;
using Serilog;
using System;
using System.Collections.Generic;
using B4U.Services.Tools;
using Xunit;

namespace B4U.Tests;

public class SwarmCommandLogServiceTests
{
    private static SwarmCommandLogService CreateService() => new(Log.Logger);

    [Fact]
    public void RecordRequestStart_AddsEntryWithRunningStatus()
    {
        var service = CreateService();

        Guid id = service.RecordRequestStart("GET", "reviews/123", "https://swarm.example.com", "10");

        IReadOnlyList<SwarmCommandLogEntry> snapshot = service.GetEntriesSnapshot();
        Assert.Single(snapshot);
        Assert.Equal(id, snapshot[0].Id);
        Assert.Equal("Running", snapshot[0].Status);
        Assert.Equal("GET", snapshot[0].HttpMethod);
        Assert.Equal("reviews/123", snapshot[0].RequestPath);
        Assert.Equal("https://swarm.example.com", snapshot[0].ServerUrl);
        Assert.True(snapshot[0].IsRunning);
    }

    [Fact]
    public void RecordRequestStart_IncrementsActiveRequestCount()
    {
        var service = CreateService();

        Assert.Equal(0, service.ActiveRequestCount);

        service.RecordRequestStart("GET", "reviews", "https://swarm.example.com", "10");
        Assert.Equal(1, service.ActiveRequestCount);

        service.RecordRequestStart("POST", "comments/reviews/1", "https://swarm.example.com", "10");
        Assert.Equal(2, service.ActiveRequestCount);
    }

    [Fact]
    public void RecordRequestComplete_UpdatesEntryToSuccess()
    {
        var service = CreateService();

        Guid id = service.RecordRequestStart("GET", "reviews/123", "https://swarm.example.com", "10");
        service.RecordRequestComplete(id, 200, 42, "{\"data\":{}}", null);

        IReadOnlyList<SwarmCommandLogEntry> snapshot = service.GetEntriesSnapshot();
        Assert.Single(snapshot);
        Assert.Equal("Success", snapshot[0].Status);
        Assert.Equal(42, snapshot[0].DurationMs);
        Assert.Equal(200, snapshot[0].HttpStatusCode);
        Assert.False(snapshot[0].IsRunning);
    }

    [Fact]
    public void RecordRequestComplete_DecrementsActiveRequestCount()
    {
        var service = CreateService();

        Guid id1 = service.RecordRequestStart("GET", "reviews", "https://swarm.example.com", "10");
        Guid id2 = service.RecordRequestStart("GET", "comments/reviews/1", "https://swarm.example.com", "10");
        Assert.Equal(2, service.ActiveRequestCount);

        service.RecordRequestComplete(id1, 200, 10, null, null);
        Assert.Equal(1, service.ActiveRequestCount);

        service.RecordRequestComplete(id2, 200, 20, null, null);
        Assert.Equal(0, service.ActiveRequestCount);
    }

    [Fact]
    public void RecordRequestComplete_ErrorMessage_SetsErrorStatus()
    {
        var service = CreateService();

        Guid id = service.RecordRequestStart("POST", "reviews", "https://swarm.example.com", "10");
        service.RecordRequestComplete(id, null, 100, null, "Connection refused");

        IReadOnlyList<SwarmCommandLogEntry> snapshot = service.GetEntriesSnapshot();
        Assert.Single(snapshot);
        Assert.Equal("Error", snapshot[0].Status);
        Assert.Contains("Connection refused", snapshot[0].DetailText);
    }

    [Fact]
    public void RecordRequestComplete_HttpStatus4xx_SetsWarningStatus()
    {
        var service = CreateService();

        Guid id = service.RecordRequestStart("GET", "reviews/999", "https://swarm.example.com", "10");
        service.RecordRequestComplete(id, 404, 15, "{\"error\":\"not found\"}", null);

        IReadOnlyList<SwarmCommandLogEntry> snapshot = service.GetEntriesSnapshot();
        Assert.Single(snapshot);
        Assert.Equal("Warning", snapshot[0].Status);
        Assert.Equal(404, snapshot[0].HttpStatusCode);
    }

    [Fact]
    public void RecordRequestComplete_HttpStatus5xx_SetsErrorStatus()
    {
        var service = CreateService();

        Guid id = service.RecordRequestStart("GET", "reviews", "https://swarm.example.com", "10");
        service.RecordRequestComplete(id, 500, 200, "Internal Server Error", null);

        IReadOnlyList<SwarmCommandLogEntry> snapshot = service.GetEntriesSnapshot();
        Assert.Single(snapshot);
        Assert.Equal("Error", snapshot[0].Status);
    }

    [Fact]
    public void Clear_RemovesAllEntriesAndResetsActiveCount()
    {
        var service = CreateService();

        service.RecordRequestStart("GET", "reviews", "https://swarm.example.com", "10");
        service.RecordRequestStart("POST", "comments/reviews/1", "https://swarm.example.com", "10");
        Assert.Equal(2, service.ActiveRequestCount);
        Assert.Equal(2, service.GetEntriesSnapshot().Count);

        service.Clear();

        Assert.Equal(0, service.ActiveRequestCount);
        Assert.Empty(service.GetEntriesSnapshot());
    }

    [Fact]
    public void EntryAdded_EventFired_OnStart()
    {
        var service = CreateService();
        SwarmCommandLogEntry? received = null;
        service.EntryAdded += (_, entry) => received = entry;

        service.RecordRequestStart("GET", "reviews", "https://swarm.example.com", "10");

        Assert.NotNull(received);
        Assert.Equal("Running", received!.Status);
    }

    [Fact]
    public void EntryUpdated_EventFired_OnComplete()
    {
        var service = CreateService();
        SwarmCommandLogEntry? received = null;
        service.EntryUpdated += (_, entry) => received = entry;

        Guid id = service.RecordRequestStart("GET", "reviews", "https://swarm.example.com", "10");
        service.RecordRequestComplete(id, 200, 50, null, null);

        Assert.NotNull(received);
        Assert.Equal("Success", received!.Status);
    }

    [Fact]
    public void ActiveRequestsChanged_EventFired_OnStartAndComplete()
    {
        var service = CreateService();
        int changeCount = 0;
        service.ActiveRequestsChanged += (_, _) => changeCount++;

        Guid id = service.RecordRequestStart("GET", "reviews", "https://swarm.example.com", "10");
        Assert.Equal(1, changeCount);

        service.RecordRequestComplete(id, 200, 10, null, null);
        Assert.Equal(2, changeCount);
    }

    [Fact]
    public void Cleared_EventFired_OnClear()
    {
        var service = CreateService();
        bool cleared = false;
        service.Cleared += (_, _) => cleared = true;

        service.RecordRequestStart("GET", "reviews", "https://swarm.example.com", "10");
        service.Clear();

        Assert.True(cleared);
    }

    [Fact]
    public void DetailText_ContainsResponseBody_WhenProvided()
    {
        var service = CreateService();

        Guid id = service.RecordRequestStart("GET", "reviews/1", "https://swarm.example.com", "10");
        service.RecordRequestComplete(id, 200, 10, "{\"reviews\":[]}", null);

        IReadOnlyList<SwarmCommandLogEntry> snapshot = service.GetEntriesSnapshot();
        Assert.Contains("Response:", snapshot[0].DetailText);
        Assert.Contains("{\"reviews\":[]}", snapshot[0].DetailText);
    }

    [Fact]
    public void CommandText_CombinesMethodAndPath()
    {
        var entry = new SwarmCommandLogEntry
        {
            HttpMethod = "POST",
            RequestPath = "comments/reviews/42"
        };

        Assert.Equal("POST comments/reviews/42", entry.CommandText);
    }
}
