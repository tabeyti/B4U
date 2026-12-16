using B4U.Configuration;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using Serilog;

namespace B4U.Tests;

/// <summary>
/// Tests for AutoRefreshService settings and state management.
/// </summary>
public sealed class AutoRefreshServiceTests : IDisposable
{
    private readonly AutoRefreshService _service;
    private readonly UserSettings _userSettings;

    public AutoRefreshServiceTests()
    {
        var logger = new LoggerConfiguration().CreateLogger();
        _userSettings = new UserSettings(Path.GetTempFileName());
        _service = new AutoRefreshService(logger, _userSettings, new NoOpRefreshCoordinator());
    }

    public void Dispose()
    {
        _service.Dispose();
        if (File.Exists(_userSettings.FilePath))
        {
            File.Delete(_userSettings.FilePath);
        }
    }

    [Fact]
    public void IsEnabled_ReflectsUserSettings()
    {
        _userSettings.AutoRefresh.IsEnabled = true;
        Assert.True(_service.IsEnabled);

        _userSettings.AutoRefresh.IsEnabled = false;
        Assert.False(_service.IsEnabled);
    }

    [Fact]
    public void IntervalMinutes_ReflectsUserSettings()
    {
        _userSettings.AutoRefresh.IntervalMinutes = 5;
        Assert.Equal(5, _service.IntervalMinutes);

        _userSettings.AutoRefresh.IntervalMinutes = 10;
        Assert.Equal(10, _service.IntervalMinutes);
    }

    [Fact]
    public void UpdateSettings_UpdatesUserSettings()
    {
        _service.UpdateSettings(true, 3);

        Assert.True(_userSettings.AutoRefresh.IsEnabled);
        Assert.Equal(3, _userSettings.AutoRefresh.IntervalMinutes);
    }

    [Fact]
    public void UpdateSettings_ClampsIntervalToMinimum()
    {
        _service.UpdateSettings(true, 0);

        Assert.Equal(AutoRefreshSettings.MinIntervalMinutes, _userSettings.AutoRefresh.IntervalMinutes);
    }

    [Fact]
    public void UpdateSettings_ClampsIntervalToMaximum()
    {
        _service.UpdateSettings(true, 100);

        Assert.Equal(AutoRefreshSettings.MaxIntervalMinutes, _userSettings.AutoRefresh.IntervalMinutes);
    }

    [Fact]
    public void UpdateSettings_RaisesSettingsChangedEvent()
    {
        bool eventRaised = false;
        _service.SettingsChanged += (_, _) => eventRaised = true;

        _service.UpdateSettings(true, 5);

        Assert.True(eventRaised);
    }

    [Fact]
    public void UpdateSettings_DoesNotRaiseEventWhenSettingsUnchanged()
    {
        _userSettings.AutoRefresh.IsEnabled = true;
        _userSettings.AutoRefresh.IntervalMinutes = 5;

        bool eventRaised = false;
        _service.SettingsChanged += (_, _) => eventRaised = true;

        _service.UpdateSettings(true, 5);

        Assert.False(eventRaised);
    }

    [Fact]
    public void IsRefreshing_DefaultsToFalse()
    {
        Assert.False(_service.IsRefreshing);
    }

    [Fact]
    public void Start_DoesNotThrowWhenDisabled()
    {
        _userSettings.AutoRefresh.IsEnabled = false;

        var exception = Record.Exception(() => _service.Start());

        Assert.Null(exception);
    }

    [Fact]
    public void Stop_DoesNotThrowWhenNotStarted()
    {
        var exception = Record.Exception(() => _service.Stop());

        Assert.Null(exception);
    }

    [Fact]
    public void RefreshNow_DoesNotThrowWhenPendingViewModelNull()
    {
        var exception = Record.Exception(() => _service.RefreshNow());

        Assert.Null(exception);
    }

    [Fact]
    public void Dispose_CanBeCalledMultipleTimes()
    {
        _service.Dispose();
        var exception = Record.Exception(() => _service.Dispose());

        Assert.Null(exception);
    }
}

internal sealed class NoOpRefreshCoordinator : IRefreshCoordinator
{
    public Task RefreshPendingGridsAsync(string changeId) => Task.CompletedTask;
    public Task RefreshPendingListAsync(IReadOnlyCollection<string> changeIds) => Task.CompletedTask;
    public Task ApplyRefreshPlanAsync(B4U.Models.RefreshPlan? plan) => Task.CompletedTask;
    public Task RefreshPendingStatusesAsync(IReadOnlyCollection<string> changeIds) => Task.CompletedTask;
    public Task RefreshOpenedAsync(string changeId) => Task.CompletedTask;
    public Task RefreshShelvedAsync(string changeId) => Task.CompletedTask;
    public Task RefreshVisibleToolsAsync() => Task.CompletedTask;
}

/// <summary>
/// Tests for AutoRefreshSettings defaults and constraints.
/// </summary>
public sealed class AutoRefreshSettingsTests
{
    [Fact]
    public void DefaultIntervalMinutes_IsOne()
    {
        Assert.Equal(1, AutoRefreshSettings.DefaultIntervalMinutes);
    }

    [Fact]
    public void MinIntervalMinutes_IsOne()
    {
        Assert.Equal(1, AutoRefreshSettings.MinIntervalMinutes);
    }

    [Fact]
    public void MaxIntervalMinutes_IsSixty()
    {
        Assert.Equal(60, AutoRefreshSettings.MaxIntervalMinutes);
    }

    [Fact]
    public void NewInstance_HasCorrectDefaults()
    {
        var settings = new AutoRefreshSettings();

        Assert.False(settings.IsEnabled);
        Assert.Equal(AutoRefreshSettings.DefaultIntervalMinutes, settings.IntervalMinutes);
    }
}
