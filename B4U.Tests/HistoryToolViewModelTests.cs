using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels.Tools;
using Serilog;

namespace B4U.Tests;

public sealed class HistoryToolViewModelTests
{
    [Fact]
    public async Task BecomingVisible_WithActiveFileRecord_RefreshesCurrentHistory()
    {
        var appState = new AppState
        {
            ActiveFileRecord = new FStatRecord
            {
                DepotFile = "//depot/main/file.txt"
            }
        };

        var viewModel = CreateViewModel(appState);
        int refreshCount = 0;
        viewModel.LoadHistoryOverride = _ =>
        {
            refreshCount++;
            return Task.CompletedTask;
        };

        viewModel.IsActive = true;
        await WaitForAsync(() => refreshCount == 1);
    }

    [Fact]
    public async Task BecomingVisible_PrefersPendingRecord_AndClearsItAfterRefresh()
    {
        var appState = new AppState();
        var pendingRecord = new FStatRecord
        {
            DepotFile = "//depot/main/pending.txt"
        };

        var viewModel = CreateViewModel(appState);
        string? refreshedDepotFile = null;
        viewModel.LoadHistoryOverride = record =>
        {
            refreshedDepotFile = record.DepotFile;
            return Task.CompletedTask;
        };

        appState.ActiveFileRecord = pendingRecord;
        viewModel.IsActive = false;
        appState.ActiveFileRecord = null;
        viewModel.IsSelected = true;

        await WaitForAsync(() => refreshedDepotFile != null);
        Assert.Equal("//depot/main/pending.txt", refreshedDepotFile);

        viewModel.LoadHistoryOverride = _ => throw new InvalidOperationException("Should not refresh again without a current target.");
        viewModel.IsSelected = false;
        viewModel.IsSelected = true;
        await Task.Delay(100);
    }

    [Fact]
    public async Task BecomingVisible_WithExternalChangelistResults_PrefersHistoryOwnedLoader()
    {
        var appState = new AppState
        {
            ActiveFileRecord = new FStatRecord
            {
                DepotFile = "//depot/main/file.txt"
            }
        };

        var viewModel = CreateViewModel(appState);
        int activeFileRefreshCount = 0;
        int externalRefreshCount = 0;
        viewModel.LoadHistoryOverride = _ =>
        {
            activeFileRefreshCount++;
            return Task.CompletedTask;
        };

        await viewModel.ShowChangelistResultsAsync(
            [new ChangeRecord { Change = "100" }],
            () =>
            {
                externalRefreshCount++;
                return Task.FromResult<IReadOnlyList<ChangeRecord>>(
                    [new ChangeRecord { Change = "200", User = "tester", Desc = "External" }]);
            });

        viewModel.IsActive = true;

        await WaitForAsync(() => externalRefreshCount == 1);
        Assert.Equal(0, activeFileRefreshCount);
        Assert.Single(viewModel.HistoryItems);
        Assert.Equal("200", viewModel.HistoryItems[0].Change);
    }

    private static HistoryToolViewModel CreateViewModel(AppState appState)
    {
        return new HistoryToolViewModel(
            new LoggerConfiguration().CreateLogger(),
            new PerforceService(new LoggerConfiguration().CreateLogger()),
            appState,
            new UserSettings(System.IO.Path.GetTempFileName()),
            null!,
            null!);
    }

    private static async Task WaitForAsync(Func<bool> condition, int timeoutMs = 1000, int pollMs = 25)
    {
        int elapsed = 0;
        while (!condition())
        {
            if (elapsed >= timeoutMs)
            {
                throw new TimeoutException("Condition was not met within the timeout.");
            }

            await Task.Delay(pollMs);
            elapsed += pollMs;
        }
    }
}
