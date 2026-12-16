using B4U.Perforce.Records;
using B4U.State;
using ReactiveUI;
using System.Reactive.Linq;

namespace B4U.Tests;

/// <summary>
/// Tests for AppState reactive property changes.
/// Verifies that state changes propagate correctly through the reactive system.
/// </summary>
public sealed class AppStateTests
{
    [Fact]
    public void ActiveChangeRecord_WhenSet_NotifiesSubscribers()
    {
        var appState = new AppState();
        ChangeRecord? received = null;

        appState.WhenAnyValue(x => x.ActiveChangeRecord)
            .Subscribe(c => received = c);

        var change = new ChangeRecord { Change = "12345", User = "testuser" };
        appState.ActiveChangeRecord = change;

        Assert.NotNull(received);
        Assert.Equal("12345", received.Change);
        Assert.Equal("testuser", received.User);
    }

    [Fact]
    public void CurrentDepotPath_DefaultsToRoot()
    {
        var appState = new AppState();

        Assert.Equal("/", appState.CurrentDepotPath);
    }

    [Fact]
    public void CurrentLocalPath_WhenSet_NotifiesSubscribers()
    {
        var appState = new AppState();
        string? received = null;

        appState.WhenAnyValue(x => x.CurrentLocalPath)
            .Subscribe(path => received = path);

        appState.CurrentLocalPath = @"D:\workspace\file.txt";

        Assert.Equal(@"D:\workspace\file.txt", received);
    }

    [Fact]
    public void MultipleProperties_CanBeObservedTogether()
    {
        var appState = new AppState();
        int notificationCount = 0;

        appState.WhenAnyValue(
            x => x.ActiveChangeRecord,
            x => x.ActiveFileRecord,
            (change, file) => new { change, file })
            .Subscribe(_ => notificationCount++);

        // Initial subscription fires once
        Assert.Equal(1, notificationCount);

        appState.ActiveChangeRecord = new ChangeRecord { Change = "999" };
        Assert.Equal(2, notificationCount);

        appState.ActiveFileRecord = new FStatRecord { DepotFile = "//depot/test.cs" };
        Assert.Equal(3, notificationCount);
    }
}
