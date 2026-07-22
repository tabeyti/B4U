using B4U.ViewModels;
using B4U.Models;
using System.Collections.Generic;
using ReactiveUI.SourceGenerators;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System;
using System.Diagnostics;
using System.Linq;

namespace B4U.Configuration
{
    /// <summary>
    /// Available theme modes for the application.
    /// </summary>
    public enum ThemeMode
    {
        Light,
        Dark,
        Aquatic,
        Desert,
        Dusk,
        NightSky
    }

    /// <summary>
    /// Shell locations that can host compact application bars.
    /// </summary>
    public enum ShellBarLocation
    {
        /// <summary>
        /// Do not display the category in any shell bar.
        /// </summary>
        None = 3,

        /// <summary>
        /// Display the bar in the left side rail.
        /// </summary>
        Left = 0,

        /// <summary>
        /// Display the bar in the right side rail.
        /// </summary>
        Right = 1,

        /// <summary>
        /// Display the bar in the header status area.
        /// </summary>
        HeaderStatus = 2
    }

    public partial class UserSettings : ViewModelBase
    {
        /// <summary>
        /// The selected theme mode for the application.
        /// </summary>
        [Reactive]
        private ThemeMode _theme = ThemeMode.Dark;

        /// <summary>
        /// Flag indicating whether to restore the window size/position
        /// on application load.
        /// </summary>
        [Reactive]
        private bool _restoreWindowLayout = false;

        /// <summary>
        /// The directory where this configuration is saved. Not stored within the
        /// json settings file.
        /// </summary>
        [JsonIgnore]
        public string FilePath { get; private set; }

        /// <summary>
        /// Local Change Groups persisted across sessions (scoped by connection key inside each group).
        /// </summary>
        public List<ChangeGroup> ChangeGroups { get; set; } = new();

        /// <summary>
        /// Saved Perforce connection configurations.
        /// </summary>
        public List<ConnectionInfo> Connections { get; set; } = new();

        /// <summary>
        /// Persisted active connection key used to restore the selected connection on startup.
        /// </summary>
        public string? ActiveConnectionKey { get; set; }

        /// <summary>
        /// Persisted settings for the History tool.
        /// </summary>
        public HistoryToolSettings HistoryTool { get; set; } = new();

        /// <summary>
        /// Persisted settings for the Search tool.
        /// </summary>
        public SearchToolSettings SearchTool { get; set; } = new();

        /// <summary>
        /// Auto-refresh settings for checking server updates.
        /// </summary>
        public AutoRefreshSettings AutoRefresh { get; set; } = new();

        /// <summary>
        /// User-created bookmarks for quick access to files, folders, and changelists.
        /// </summary>
        public List<Bookmark> Bookmarks { get; set; } = new();

        /// <summary>
        /// Settings for the external diff application.
        /// </summary>
        public ExternalDiffSettings ExternalDiff { get; set; } = new();

        /// <summary>
        /// Settings for the external merge application.
        /// </summary>
        public ExternalMergeSettings ExternalMerge { get; set; } = new();

        /// <summary>
        /// User overrides for app-owned semantic UI resources.
        /// </summary>
        public UiCustomizationSettings UiCustomization { get; set; } = new();

        /// <summary>
        /// User-scoped Swarm settings overrides persisted across sessions.
        /// </summary>
        public SwarmSettings SwarmSettings { get; set; } = new();

        /// <summary>
        /// Global settings for animated top-bar backgrounds.
        /// </summary>
        public TopBarAnimationSettings TopBarAnimation { get; set; } = new();

        /// <summary>
        /// Settings for system tray integration.
        /// </summary>
        public SystemTraySettings SystemTray { get; set; } = new();

        /// <summary>
        /// First-run onboarding and setup wizard state.
        /// </summary>
        public OnboardingSettings Onboarding { get; set; } = new();

        /// <summary>
        /// Settings for stream workspace switching behavior.
        /// </summary>
        public StreamWorkspaceSettings StreamWorkspaces { get; set; } = new();

        /// <summary>
        /// Settings for Dock.Avalonia shell behavior.
        /// </summary>
        public DockingSettings Docking { get; set; } = new();

        /// <summary>
        /// Diagnostics settings for native Perforce command execution.
        /// </summary>
        public NativeLoggingSettings NativeLogging { get; set; } = new();

        /// <summary>
        /// Settings for native operating-system notifications.
        /// </summary>
        public NativeNotificationSettings NativeNotifications { get; set; } = new();

        /// <summary>
        /// Settings for optional live app diagnostics export.
        /// </summary>
        public DiagnosticsSettings Diagnostics { get; set; } = new();

        /// <summary>
        /// Local access-key state for lightweight offline release gating.
        /// </summary>
        public AccessKeySettings AccessKey { get; set; } = new();

        /// <summary>
        /// Settings for visibility and ordering of context menu commands.
        /// </summary>
        public ContextMenuSettings ContextMenus { get; set; } = new();

        /// <summary>
        /// Opt-in persisted UI preferences keyed by stable tool identifier.
        /// </summary>
        public Dictionary<string, ToolPreferenceSet> ToolPreferences { get; set; } = new();

        /// <summary>
        /// Per-surface shell-bar ordering and visibility keyed by stable shell location name.
        /// </summary>
        public Dictionary<string, ShellBarCustomizationState> ShellBarCustomizations { get; set; } = new();

        /// <summary>
        /// Whether the application is in normal or compact mode.
        /// </summary>
        [Reactive] private bool _isCompactMode = false;

        /// <summary>
        /// Location used for the saved layout list.
        /// </summary>
        [Reactive] private ShellBarLocation _layoutListLocation = ShellBarLocation.Left;

        /// <summary>
        /// Location used for the dockable tool list.
        /// </summary>
        [Reactive] private ShellBarLocation _toolListLocation = ShellBarLocation.Right;

        /// <summary>
        /// Location used for user-configured external tool launchers.
        /// </summary>
        [Reactive] private ShellBarLocation _externalToolListLocation = ShellBarLocation.Right;

        /// <summary>
        /// Whether saved layout launchers are shown inline on their assigned shell bar.
        /// </summary>
        [Reactive] private bool _showLayoutListIcons = true;

        /// <summary>
        /// Whether dockable tool launchers are shown inline on their assigned shell bar.
        /// </summary>
        [Reactive] private bool _showToolListIcons = true;

        /// <summary>
        /// Whether external tool launchers are shown inline on their assigned shell bar.
        /// </summary>
        [Reactive] private bool _showExternalToolListIcons = true;

        /// <summary>
        /// Default page size for paginated file lists across all tools.
        /// Individual tools may override this value in their own settings (future).
        /// </summary>
        public int DefaultPageSize { get; set; } = DefaultPageSizeValue;

        /// <summary>
        /// Global UI font scale multiplier applied to Semi font-size tokens.
        /// 1.0 means default token sizes.
        /// </summary>
        [Reactive]
        private double _fontScale = DefaultFontScale;

        /// <summary>
        /// Default value for page size.
        /// </summary>
        public const int DefaultPageSizeValue = 50;

        /// <summary>
        /// Minimum allowed page size.
        /// </summary>
        public const int MinPageSize = 10;

        /// <summary>
        /// Maximum allowed page size.
        /// </summary>
        public const int MaxPageSize = 500;

        /// <summary>
        /// Default value for global font scale.
        /// </summary>
        public const double DefaultFontScale = 1.0;

        /// <summary>
        /// Minimum allowed global font scale.
        /// </summary>
        public const double MinFontScale = 0.8;

        /// <summary>
        /// Maximum allowed global font scale.
        /// </summary>
        public const double MaxFontScale = 1.6;

        public UserSettings(string filePath)
        {
            FilePath = filePath;
        }

        public UserSettings(UserSettings userSettings)
        {
            HistoryToolSettings historyTool = userSettings.HistoryTool ?? new HistoryToolSettings();
            SearchToolSettings searchTool = userSettings.SearchTool ?? new SearchToolSettings();
            AutoRefreshSettings autoRefresh = userSettings.AutoRefresh ?? new AutoRefreshSettings();

            Theme = userSettings.Theme;
            RestoreWindowLayout = userSettings.RestoreWindowLayout;
            FilePath = userSettings.FilePath;
            ChangeGroups = [.. userSettings.ChangeGroups];
            Connections = [.. userSettings.Connections.Select(c => new ConnectionInfo(c.Name, c.Port, c.User, c.Client, c.Password))];
            ActiveConnectionKey = userSettings.ActiveConnectionKey;
            HistoryTool = new HistoryToolSettings
            {
                BindToSubmittedInstance = historyTool.BindToSubmittedInstance,
                MaxResults = historyTool.MaxResults
            };
            SearchTool = new SearchToolSettings
            {
                DefaultResultLimit = searchTool.DefaultResultLimit,
                DefaultStatus = searchTool.DefaultStatus,
                RequireConfirmationForExpensiveSearch = searchTool.RequireConfirmationForExpensiveSearch
            };
            AutoRefresh = new AutoRefreshSettings
            {
                IsEnabled = autoRefresh.IsEnabled,
                IntervalMinutes = autoRefresh.IntervalMinutes
            };
            DefaultPageSize = userSettings.DefaultPageSize;
            FontScale = userSettings.FontScale;
            LayoutListLocation = userSettings.LayoutListLocation;
            ToolListLocation = userSettings.ToolListLocation;
            ExternalToolListLocation = userSettings.ExternalToolListLocation;
            ShowLayoutListIcons = userSettings.ShowLayoutListIcons;
            ShowToolListIcons = userSettings.ShowToolListIcons;
            ShowExternalToolListIcons = userSettings.ShowExternalToolListIcons;
            Bookmarks = [.. userSettings.Bookmarks];
            ExternalDiff = userSettings.ExternalDiff?.Clone() ?? new ExternalDiffSettings();
            ExternalMerge = userSettings.ExternalMerge?.Clone() ?? new ExternalMergeSettings();
            UiCustomization = new UiCustomizationSettings
            {
                Icons = new Dictionary<string, string>(userSettings.UiCustomization?.Icons ?? new Dictionary<string, string>())
            };
            SwarmSettings = new SwarmSettings
            {
                ServerUrl = userSettings.SwarmSettings?.ServerUrl,
                Username = userSettings.SwarmSettings?.Username,
                Ticket = userSettings.SwarmSettings?.Ticket,
                AutoFetchReviewStatus = userSettings.SwarmSettings?.AutoFetchReviewStatus ?? true,
                CacheDurationSeconds = userSettings.SwarmSettings?.CacheDurationSeconds ?? 120
            };
            TopBarAnimation = userSettings.TopBarAnimation?.Clone() ?? new TopBarAnimationSettings();
            SystemTray = userSettings.SystemTray?.Clone() ?? new SystemTraySettings();
            Onboarding = userSettings.Onboarding?.Clone() ?? new OnboardingSettings();
            StreamWorkspaces = userSettings.StreamWorkspaces ?? new StreamWorkspaceSettings();
            Docking = userSettings.Docking?.Clone() ?? new DockingSettings();
            NativeLogging = userSettings.NativeLogging?.Clone() ?? new NativeLoggingSettings();
            NativeNotifications = userSettings.NativeNotifications?.Clone() ?? new NativeNotificationSettings();
            Diagnostics = userSettings.Diagnostics?.Clone() ?? new DiagnosticsSettings();
            AccessKey = userSettings.AccessKey?.Clone() ?? new AccessKeySettings();
            ContextMenus = userSettings.ContextMenus?.Clone() ?? new ContextMenuSettings();
            ToolPreferences = new Dictionary<string, ToolPreferenceSet>(StringComparer.Ordinal);
            foreach ((string key, ToolPreferenceSet value) in userSettings.ToolPreferences ?? new Dictionary<string, ToolPreferenceSet>())
            {
                ToolPreferences[key] = value.Clone();
            }

            ShellBarCustomizations = new Dictionary<string, ShellBarCustomizationState>(StringComparer.Ordinal);
            foreach ((string key, ShellBarCustomizationState value) in
                     userSettings.ShellBarCustomizations ?? new Dictionary<string, ShellBarCustomizationState>())
            {
                ShellBarCustomizations[key] = value.Clone();
            }
        }

        /// <summary>
        /// Reloads JSON-backed settings that cannot be represented accurately by the configuration binder.
        /// </summary>
        public int LoadJsonBackedSettings()
        {
            if (string.IsNullOrWhiteSpace(FilePath) || !File.Exists(FilePath))
            {
                return 0;
            }

            try
            {
                using FileStream stream = File.OpenRead(FilePath);
                using JsonDocument document = JsonDocument.Parse(stream);
                if (!document.RootElement.TryGetProperty(nameof(ToolPreferences), out JsonElement toolPreferencesElement))
                {
                    return 0;
                }

                Dictionary<string, ToolPreferenceSet>? toolPreferences =
                    toolPreferencesElement.Deserialize<Dictionary<string, ToolPreferenceSet>>();
                if (toolPreferences == null)
                {
                    return 0;
                }

                ToolPreferences = toolPreferences;
                foreach (ToolPreferenceSet preferenceSet in ToolPreferences.Values)
                {
                    preferenceSet.Values ??= new Dictionary<string, JsonElement>();
                }

                return ToolPreferences.Count;
            }
            catch (JsonException)
            {
                ToolPreferences = new Dictionary<string, ToolPreferenceSet>();
                return 0;
            }
            catch (IOException)
            {
                ToolPreferences = new Dictionary<string, ToolPreferenceSet>();
                return 0;
            }
        }

        /// <summary>
        /// Saves the current instance's state to the userconfig file location.
        /// </summary>
        private object _saveLock = new();
        public void Save()
        {
            lock (_saveLock)
            {
                Debug.WriteLine($"Saving settings to {this.FilePath}");
                File.WriteAllText(this.FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
        }
    }
}
