using System;
using System.IO;
using B4U.Configuration;
using B4U.Models;
using B4U.Models.TimeLapse;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using Avalonia.Controls.Notifications;
using ReactiveUI;
using Serilog;

namespace B4U.Tests;

public sealed class ToolPreferenceServiceTests
{
    [Fact]
    public void RegisteredPreference_RestoresOnlyWhenToolIsEnabled()
    {
        using TestSettingsFile settingsFile = TestSettingsFile.Create();
        UserSettings settings = new(settingsFile.Path);
        var service = new ToolPreferenceService(settings, CreateLogger());
        service.SetValue("TestTool", nameof(PreferenceToolViewModel.Count), 7);

        var disabledTool = new PreferenceToolViewModel(service);

        Assert.Equal(1, disabledTool.Count);

        service.SetEnabled("TestTool", true);
        var enabledTool = new PreferenceToolViewModel(service);

        Assert.Equal(7, enabledTool.Count);
    }

    [Fact]
    public void ToggleToolPreferencePersistence_StoresCurrentValues()
    {
        using TestSettingsFile settingsFile = TestSettingsFile.Create();
        UserSettings settings = new(settingsFile.Path);
        var service = new ToolPreferenceService(settings, CreateLogger());
        var tool = new PreferenceToolViewModel(service)
        {
            Count = 12,
            Mode = PreferenceMode.Second
        };

        tool.ToggleToolPreferencePersistence();

        Assert.True(service.IsEnabled("TestTool"));
        Assert.True(service.TryGetValue("TestTool", nameof(PreferenceToolViewModel.Count), out int count));
        Assert.Equal(12, count);
        Assert.True(service.TryGetValue("TestTool", nameof(PreferenceToolViewModel.Mode), out PreferenceMode mode));
        Assert.Equal(PreferenceMode.Second, mode);
    }

    [Fact]
    public void RegisteredPreference_SavesChangesAfterOptIn()
    {
        using TestSettingsFile settingsFile = TestSettingsFile.Create();
        UserSettings settings = new(settingsFile.Path);
        var service = new ToolPreferenceService(settings, CreateLogger());
        var tool = new PreferenceToolViewModel(service);

        tool.ToggleToolPreferencePersistence();
        tool.Count = 24;

        Assert.True(service.TryGetValue("TestTool", nameof(PreferenceToolViewModel.Count), out int count));
        Assert.Equal(24, count);
    }

    [Fact]
    public void LoadJsonBackedSettings_RestoresPersistedToolPreferenceValues()
    {
        using TestSettingsFile settingsFile = TestSettingsFile.Create();
        File.WriteAllText(
            settingsFile.Path,
            """
            {
              "ToolPreferences": {
                "Time-lapse": {
                  "IsEnabled": true,
                  "Values": {
                    "ShowAging": false,
                    "MaxRevisions": 123
                  }
                }
              }
            }
            """);

        UserSettings settings = new(settingsFile.Path);
        int loadedCount = settings.LoadJsonBackedSettings();
        var service = new ToolPreferenceService(settings, CreateLogger());

        Assert.Equal(1, loadedCount);
        Assert.True(service.IsEnabled("Time-lapse"));
        Assert.True(service.TryGetValue("Time-lapse", "ShowAging", out bool showAging));
        Assert.False(showAging);
        Assert.True(service.TryGetValue("Time-lapse", "MaxRevisions", out int maxRevisions));
        Assert.Equal(123, maxRevisions);
    }

    [Fact]
    public void TimeLapseTool_UsesStablePreferenceIdAndRestoresEnabledPreferences()
    {
        using TestSettingsFile settingsFile = TestSettingsFile.Create();
        File.WriteAllText(
            settingsFile.Path,
            """
            {
              "ToolPreferences": {
                "TimeLapse": {
                  "IsEnabled": true,
                  "Values": {
                    "ShowAging": false,
                    "MaxRevisions": 123
                  }
                }
              }
            }
            """);

        UserSettings settings = new(settingsFile.Path);
        settings.LoadJsonBackedSettings();
        var service = new ToolPreferenceService(settings, CreateLogger());

        var viewModel = new TimeLapseToolViewModel(
            CreateLogger(),
            new StubTimeLapseService(),
            new AppState(),
            new StubToolNavigationService(),
            new StubDiffCoordinatorService(),
            new StubClipboardService(),
            new StubNotificationService(),
            service);

        Assert.Equal("TimeLapse", viewModel.Id);
        Assert.Equal("Time-lapse", viewModel.Title);
        Assert.True(viewModel.IsPreferencePersistenceEnabled);
        Assert.False(viewModel.ShowAging);
        Assert.Equal(123, viewModel.MaxRevisions);
    }

    private static ILogger CreateLogger() => new LoggerConfiguration().CreateLogger();

    private sealed class PreferenceToolViewModel : ToolViewModelBase
    {
        private int _count = 1;
        private PreferenceMode _mode = PreferenceMode.First;

        public int Count
        {
            get => _count;
            set => this.RaiseAndSetIfChanged(ref _count, value);
        }

        public PreferenceMode Mode
        {
            get => _mode;
            set => this.RaiseAndSetIfChanged(ref _mode, value);
        }

        public PreferenceToolViewModel(IToolPreferenceService toolPreferenceService)
        {
            Id = Title = "TestTool";
            InitializeToolPreferences(toolPreferenceService);
            RegisterToolPreference(nameof(Count), nameof(Count), () => Count, value => Count = value);
            RegisterToolPreference(nameof(Mode), nameof(Mode), () => Mode, value => Mode = value);
        }
    }

    private enum PreferenceMode
    {
        First,
        Second
    }

    private sealed class TestSettingsFile : IDisposable
    {
        private TestSettingsFile(string path)
        {
            Path = path;
        }

        public string Path { get; }

        public static TestSettingsFile Create()
        {
            return new TestSettingsFile(System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"b4u-tool-preferences-{Guid.NewGuid():N}.json"));
        }

        public void Dispose()
        {
            if (File.Exists(Path))
            {
                File.Delete(Path);
            }
        }
    }

    private sealed class StubTimeLapseService : ITimeLapseService
    {
        public Task<TimeLapseIndex> LoadIndexAsync(
            string depotFile,
            int maxRevisions,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new TimeLapseIndex(depotFile, [], [], new Dictionary<string, TimeLapseRevisionMetadata>()));
        }
    }

    private sealed class StubToolNavigationService : IToolNavigationService
    {
        public Task ShowInNavigatorAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInHistoryAsync(string depotFile) => Task.CompletedTask;
        public Task ShowInRevisionGraphAsync(string depotFile) => Task.CompletedTask;
        public Task ShowUserInHistoryAsync(string user) => Task.CompletedTask;
        public Task ShowUserInWorkspacesAsync(string user) => Task.CompletedTask;
        public Task ShowUserInUsersAsync(string user) => Task.CompletedTask;
        public Task ShowWorkspaceDetailsAsync(string workspace) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(string changeNumber, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeAsync(ChangeRecord changeRecord, bool bindToSingleInstance = false) => Task.CompletedTask;
        public Task OpenSubmittedChangeByIdAsync(long changeId) => Task.CompletedTask;
        public Task ShowBlameAsync(BlameRequest request) => Task.CompletedTask;
        public Task ShowInSwarmAsync(string depotPath) => Task.CompletedTask;
        public Task OpenReviewAsync(int reviewId) => Task.CompletedTask;
    }

    private sealed class StubDiffCoordinatorService : IDiffCoordinatorService
    {
        public Task ShowDiffRequestAsync(DiffRequest request, bool usePreviewTab = false) => Task.CompletedTask;
        public Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowDiffAsync(FileDiff diff, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowWorkspaceDiffAgainstSpecAsync(string depotSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public void InvalidateDiffsForFiles(IReadOnlyList<string> depotFiles)
        {
        }
    }

    private sealed class StubClipboardService : IClipboardService
    {
        public Task<bool> SetTextAsync(string text) => Task.FromResult(true);
    }

    private sealed class StubNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public Interaction<Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }
}
