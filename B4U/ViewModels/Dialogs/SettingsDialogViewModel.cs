using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Styling;
using B4U;
using B4U.Common;
using B4U.Configuration;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Semi.Avalonia;
using Serilog;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Known settings page identifiers.
/// </summary>
public enum SettingsPageId
{
    Appearance,
    Performance,
    Display,
    Animation,
    Diff,
    Merge,
    SystemTray
}

/// <summary>
/// Represents a selectable settings page in the settings dialog sidebar.
/// </summary>
public class SettingsPageOption
{
    public SettingsPageId Id { get; }
    public string Title { get; }
    public string Description { get; }
    public string IconKey { get; }

    public SettingsPageOption(SettingsPageId id, string title, string description, string iconKey)
    {
        Id = id;
        Title = title;
        Description = description;
        IconKey = iconKey;
    }
}

/// <summary>
/// Represents a selectable theme option in the settings dialog.
/// </summary>
public class ThemeOption
{
    public string Name { get; }
    public ThemeMode Mode { get; }
    public string Description { get; }

    public ThemeOption(string name, ThemeMode mode, string description)
    {
        Name = name;
        Mode = mode;
        Description = description;
    }
}

/// <summary>
/// ViewModel for the Settings dialog.
/// </summary>
public partial class SettingsDialogViewModel : DialogViewModelBase
{
    private readonly UserSettings _userSettings;
    private readonly IAutoRefreshService _autoRefreshService;
    private ThemeMode _originalTheme;
    private bool _originalIsCompactMode;
    private bool _originalAutoRefreshEnabled;
    private int _originalAutoRefreshInterval;
    private int _originalDefaultPageSize;
    private double _originalFontScale;
    private int _originalRibbonCount;
    private double _originalEdgeGlowStrength;
    private double _originalAnimationSpeed;
    private double _originalWaveAmplitude;
    private double _originalWaveFrequency;
    private double _originalWaveDetail;
    private double _originalRibbonThickness;
    private double _originalLayerSpacing;
    private double _originalShadowStrength;
    private double _originalEdgeFadeWidth;
    private double _originalEdgeFadeStrength;
    private double _originalParallaxStrength;
    private double _originalParallaxSpeed;
    private double _originalSheenStrength;
    private double _originalSheenWidth;
    private double _originalSheenSpeed;
    private double _originalSheenFrequency;
    private bool _originalTrayEnabled;
    private bool _originalStartMinimizedToTray;
    private TrayCloseBehavior _originalTrayCloseBehavior;
    private TrayMinimizeBehavior _originalTrayMinimizeBehavior;

    /// <summary>
    /// Available settings pages displayed in the left sidebar.
    /// </summary>
    public ObservableCollection<SettingsPageOption> SettingsPages { get; } =
    [
        new SettingsPageOption(SettingsPageId.Appearance, "Appearance", "Theme, compact mode, typography scale", AppIconKeys.SettingsPageAppearance),
        new SettingsPageOption(SettingsPageId.Performance, "Performance", "Auto-refresh and polling behavior", AppIconKeys.SettingsPagePerformance),
        new SettingsPageOption(SettingsPageId.Display, "Display", "Default list density and pagination", AppIconKeys.SettingsPageDisplay),
        new SettingsPageOption(SettingsPageId.Animation, "Animation", "Top bar animation tuning", AppIconKeys.SettingsPageAnimation),
        new SettingsPageOption(SettingsPageId.Diff, "Diff", "External diff application settings", AppIconKeys.SettingsPageDiff),
        new SettingsPageOption(SettingsPageId.Merge, "Merge", "External merge application settings", AppIconKeys.SettingsPageMerge),
        new SettingsPageOption(SettingsPageId.SystemTray, "System Tray", "Background behavior and tray controls", AppIconKeys.SettingsPageSystemTray),
    ];

    /// <summary>
    /// Currently selected settings page.
    /// </summary>
    [Reactive] private SettingsPageOption? _selectedPage;

    /// <summary>
    /// True when the appearance page is selected.
    /// </summary>
    public bool IsAppearancePageSelected => SelectedPage?.Id == SettingsPageId.Appearance;

    /// <summary>
    /// True when the performance page is selected.
    /// </summary>
    public bool IsPerformancePageSelected => SelectedPage?.Id == SettingsPageId.Performance;

    /// <summary>
    /// True when the display page is selected.
    /// </summary>
    public bool IsDisplayPageSelected => SelectedPage?.Id == SettingsPageId.Display;

    /// <summary>
    /// True when the animation page is selected.
    /// </summary>
    public bool IsAnimationPageSelected => SelectedPage?.Id == SettingsPageId.Animation;

    /// <summary>
    /// True when the diff page is selected.
    /// </summary>
    public bool IsDiffPageSelected => SelectedPage?.Id == SettingsPageId.Diff;

    /// <summary>
    /// True when the merge page is selected.
    /// </summary>
    public bool IsMergePageSelected => SelectedPage?.Id == SettingsPageId.Merge;
    public bool IsSystemTrayPageSelected => SelectedPage?.Id == SettingsPageId.SystemTray;

    /// <summary>
    /// Available theme options.
    /// </summary>
    public ObservableCollection<ThemeOption> ThemeOptions { get; } =
    [
        new ThemeOption("Light", ThemeMode.Light, "Standard light theme"),
        new ThemeOption("Dark", ThemeMode.Dark, "Standard dark theme"),
        new ThemeOption("Aquatic", ThemeMode.Aquatic, "Dark theme with blue accents"),
        new ThemeOption("Desert", ThemeMode.Desert, "Light theme with warm tones"),
        new ThemeOption("Dusk", ThemeMode.Dusk, "Dark theme with purple accents"),
        new ThemeOption("Night Sky", ThemeMode.NightSky, "Dark theme with deep blue tones"),
    ];

    /// <summary>
    /// Currently selected theme option.
    /// </summary>
    [Reactive] private ThemeOption? _selectedTheme;

    /// <summary>
    /// Whether auto-refresh is enabled.
    /// </summary>
    [Reactive] private bool _autoRefreshEnabled;

    /// <summary>
    /// Auto-refresh interval in minutes.
    /// </summary>
    [Reactive] private int _autoRefreshIntervalMinutes = AutoRefreshSettings.DefaultIntervalMinutes;

    /// <summary>
    /// Minimum auto-refresh interval.
    /// </summary>
    public int MinAutoRefreshInterval => AutoRefreshSettings.MinIntervalMinutes;

    /// <summary>
    /// Maximum auto-refresh interval.
    /// </summary>
    public int MaxAutoRefreshInterval => AutoRefreshSettings.MaxIntervalMinutes;

    /// <summary>
    /// Default page size for paginated file lists.
    /// </summary>
    [Reactive] private int _defaultPageSize = UserSettings.DefaultPageSizeValue;

    /// <summary>
    /// Whether the UI is in compact mode.
    /// </summary>
    [Reactive] private bool _isCompactMode = false;

    /// <summary>
    /// Global UI font scale multiplier (1.0 = default size).
    /// </summary>
    [Reactive] private double _fontScale = UserSettings.DefaultFontScale;

    /// <summary>
    /// Minimum page size.
    /// </summary>
    public int MinPageSize => UserSettings.MinPageSize;

    /// <summary>
    /// Maximum page size.
    /// </summary>
    public int MaxPageSize => UserSettings.MaxPageSize;

    /// <summary>
    /// Minimum global font scale.
    /// </summary>
    public double MinFontScale => UserSettings.MinFontScale;

    /// <summary>
    /// Maximum global font scale.
    /// </summary>
    public double MaxFontScale => UserSettings.MaxFontScale;

    /// <summary>
    /// Number of ribbons rendered in the top-bar ribbon animation.
    /// </summary>
    [Reactive] private int _ribbonCount = TopBarAnimationSettings.DefaultRibbonCount;

    /// <summary>
    /// Minimum number of ribbons rendered by the ribbon animation.
    /// </summary>
    public int MinRibbonCount => TopBarAnimationSettings.MinRibbonCount;

    /// <summary>
    /// Maximum number of ribbons rendered by the ribbon animation.
    /// </summary>
    public int MaxRibbonCount => TopBarAnimationSettings.MaxRibbonCount;

    /// <summary>
    /// Strength of the ribbon edge highlight effect.
    /// </summary>
    [Reactive] private double _edgeGlowStrength = TopBarAnimationSettings.DefaultEdgeGlowStrength;

    /// <summary>
    /// Minimum ribbon edge highlight strength.
    /// </summary>
    public double MinEdgeGlowStrength => TopBarAnimationSettings.MinEdgeGlowStrength;

    /// <summary>
    /// Maximum ribbon edge highlight strength.
    /// </summary>
    public double MaxEdgeGlowStrength => TopBarAnimationSettings.MaxEdgeGlowStrength;

    /// <summary>
    /// Speed multiplier for the ribbon animation.
    /// </summary>
    [Reactive] private double _animationSpeed = TopBarAnimationSettings.DefaultAnimationSpeed;

    /// <summary>
    /// Minimum animation speed.
    /// </summary>
    public double MinAnimationSpeed => TopBarAnimationSettings.MinAnimationSpeed;

    /// <summary>
    /// Maximum animation speed.
    /// </summary>
    public double MaxAnimationSpeed => TopBarAnimationSettings.MaxAnimationSpeed;

    /// <summary>
    /// Vertical travel range for the ribbon waves.
    /// </summary>
    [Reactive] private double _waveAmplitude = TopBarAnimationSettings.DefaultWaveAmplitude;

    /// <summary>
    /// Minimum vertical wave height.
    /// </summary>
    public double MinWaveAmplitude => TopBarAnimationSettings.MinWaveAmplitude;

    /// <summary>
    /// Maximum vertical wave height.
    /// </summary>
    public double MaxWaveAmplitude => TopBarAnimationSettings.MaxWaveAmplitude;

    /// <summary>
    /// Horizontal wave repetition across the top bar.
    /// </summary>
    [Reactive] private double _waveFrequency = TopBarAnimationSettings.DefaultWaveFrequency;

    /// <summary>
    /// Minimum horizontal wave frequency.
    /// </summary>
    public double MinWaveFrequency => TopBarAnimationSettings.MinWaveFrequency;

    /// <summary>
    /// Maximum horizontal wave frequency.
    /// </summary>
    public double MaxWaveFrequency => TopBarAnimationSettings.MaxWaveFrequency;

    /// <summary>
    /// Secondary wave detail used to break up the ribbon motion.
    /// </summary>
    [Reactive] private double _waveDetail = TopBarAnimationSettings.DefaultWaveDetail;

    /// <summary>
    /// Minimum secondary wave detail.
    /// </summary>
    public double MinWaveDetail => TopBarAnimationSettings.MinWaveDetail;

    /// <summary>
    /// Maximum secondary wave detail.
    /// </summary>
    public double MaxWaveDetail => TopBarAnimationSettings.MaxWaveDetail;

    /// <summary>
    /// Base thickness for each ribbon band.
    /// </summary>
    [Reactive] private double _ribbonThickness = TopBarAnimationSettings.DefaultRibbonThickness;

    /// <summary>
    /// Minimum base ribbon width.
    /// </summary>
    public double MinRibbonThickness => TopBarAnimationSettings.MinRibbonThickness;

    /// <summary>
    /// Maximum base ribbon width.
    /// </summary>
    public double MaxRibbonThickness => TopBarAnimationSettings.MaxRibbonThickness;

    /// <summary>
    /// Separation strength between ribbon layers.
    /// </summary>
    [Reactive] private double _layerSpacing = TopBarAnimationSettings.DefaultLayerSpacing;

    /// <summary>
    /// Minimum spacing between ribbon layers.
    /// </summary>
    public double MinLayerSpacing => TopBarAnimationSettings.MinLayerSpacing;

    /// <summary>
    /// Maximum spacing between ribbon layers.
    /// </summary>
    public double MaxLayerSpacing => TopBarAnimationSettings.MaxLayerSpacing;

    /// <summary>
    /// Strength of the shadowing around ribbon edges.
    /// </summary>
    [Reactive] private double _shadowStrength = TopBarAnimationSettings.DefaultShadowStrength;

    /// <summary>
    /// Minimum shadow strength around ribbon edges.
    /// </summary>
    public double MinShadowStrength => TopBarAnimationSettings.MinShadowStrength;

    /// <summary>
    /// Maximum shadow strength around ribbon edges.
    /// </summary>
    public double MaxShadowStrength => TopBarAnimationSettings.MaxShadowStrength;

    /// <summary>
    /// Width of the cumulative ribbon edge fade band.
    /// </summary>
    [Reactive] private double _edgeFadeWidth = TopBarAnimationSettings.DefaultEdgeFadeWidth;

    /// <summary>
    /// Minimum cumulative ribbon edge fade width.
    /// </summary>
    public double MinEdgeFadeWidth => TopBarAnimationSettings.MinEdgeFadeWidth;

    /// <summary>
    /// Maximum cumulative ribbon edge fade width.
    /// </summary>
    public double MaxEdgeFadeWidth => TopBarAnimationSettings.MaxEdgeFadeWidth;

    /// <summary>
    /// Strength of the cumulative ribbon edge fade effect.
    /// </summary>
    [Reactive] private double _edgeFadeStrength = TopBarAnimationSettings.DefaultEdgeFadeStrength;

    /// <summary>
    /// Minimum cumulative ribbon edge fade strength.
    /// </summary>
    public double MinEdgeFadeStrength => TopBarAnimationSettings.MinEdgeFadeStrength;

    /// <summary>
    /// Maximum cumulative ribbon edge fade strength.
    /// </summary>
    public double MaxEdgeFadeStrength => TopBarAnimationSettings.MaxEdgeFadeStrength;

    /// <summary>
    /// Per-layer parallax offset strength.
    /// </summary>
    [Reactive] private double _parallaxStrength = TopBarAnimationSettings.DefaultParallaxStrength;

    /// <summary>
    /// Minimum per-layer parallax offset strength.
    /// </summary>
    public double MinParallaxStrength => TopBarAnimationSettings.MinParallaxStrength;

    /// <summary>
    /// Maximum per-layer parallax offset strength.
    /// </summary>
    public double MaxParallaxStrength => TopBarAnimationSettings.MaxParallaxStrength;

    /// <summary>
    /// Per-layer parallax drift speed.
    /// </summary>
    [Reactive] private double _parallaxSpeed = TopBarAnimationSettings.DefaultParallaxSpeed;

    /// <summary>
    /// Minimum per-layer parallax drift speed.
    /// </summary>
    public double MinParallaxSpeed => TopBarAnimationSettings.MinParallaxSpeed;

    /// <summary>
    /// Maximum per-layer parallax drift speed.
    /// </summary>
    public double MaxParallaxSpeed => TopBarAnimationSettings.MaxParallaxSpeed;

    /// <summary>
    /// Sweeping sheen strength.
    /// </summary>
    [Reactive] private double _sheenStrength = TopBarAnimationSettings.DefaultSheenStrength;

    /// <summary>
    /// Minimum sweeping sheen strength.
    /// </summary>
    public double MinSheenStrength => TopBarAnimationSettings.MinSheenStrength;

    /// <summary>
    /// Maximum sweeping sheen strength.
    /// </summary>
    public double MaxSheenStrength => TopBarAnimationSettings.MaxSheenStrength;

    /// <summary>
    /// Sweeping sheen band width.
    /// </summary>
    [Reactive] private double _sheenWidth = TopBarAnimationSettings.DefaultSheenWidth;

    /// <summary>
    /// Minimum sweeping sheen band width.
    /// </summary>
    public double MinSheenWidth => TopBarAnimationSettings.MinSheenWidth;

    /// <summary>
    /// Maximum sweeping sheen band width.
    /// </summary>
    public double MaxSheenWidth => TopBarAnimationSettings.MaxSheenWidth;

    /// <summary>
    /// Sweeping sheen speed.
    /// </summary>
    [Reactive] private double _sheenSpeed = TopBarAnimationSettings.DefaultSheenSpeed;

    /// <summary>
    /// Minimum sweeping sheen speed.
    /// </summary>
    public double MinSheenSpeed => TopBarAnimationSettings.MinSheenSpeed;

    /// <summary>
    /// Maximum sweeping sheen speed.
    /// </summary>
    public double MaxSheenSpeed => TopBarAnimationSettings.MaxSheenSpeed;

    /// <summary>
    /// Horizontal sheen repetition.
    /// </summary>
    [Reactive] private double _sheenFrequency = TopBarAnimationSettings.DefaultSheenFrequency;

    /// <summary>
    /// Minimum horizontal sheen repetition.
    /// </summary>
    public double MinSheenFrequency => TopBarAnimationSettings.MinSheenFrequency;

    /// <summary>
    /// Maximum horizontal sheen repetition.
    /// </summary>
    public double MaxSheenFrequency => TopBarAnimationSettings.MaxSheenFrequency;

    /// <summary>
    /// Whether there are unsaved changes.
    /// </summary>
    [Reactive] private bool _hasChanges;

    // External Diff settings
    /// <summary>
    /// Whether to use an external diff application.
    /// </summary>
    [Reactive] private bool _useExternalDiff;

    /// <summary>
    /// Path to the external diff application.
    /// </summary>
    [Reactive] private string _externalDiffApplication = string.Empty;

    /// <summary>
    /// Arguments for the external diff application.
    /// </summary>
    [Reactive] private string _externalDiffArguments = "%1 %2";

    // Original values for change tracking
    private bool _originalUseExternalDiff;
    private string _originalExternalDiffApplication = string.Empty;
    private string _originalExternalDiffArguments = string.Empty;

    // External Merge settings
    /// <summary>
    /// Whether to use P4Merge as the default merge application.
    /// </summary>
    [Reactive] private bool _useP4Merge = true;

    /// <summary>
    /// Path to the external merge application.
    /// </summary>
    [Reactive] private string _externalMergeApplication = string.Empty;

    /// <summary>
    /// Arguments for the external merge application.
    /// </summary>
    [Reactive] private string _externalMergeArguments = "%b %1 %2 %r";

    /// <summary>
    /// Whether tray support is enabled for next startup.
    /// </summary>
    [Reactive] private bool _trayEnabled;

    /// <summary>
    /// Whether the app should start hidden to tray.
    /// </summary>
    [Reactive] private bool _startMinimizedToTray;

    /// <summary>
    /// Close behavior when tray is enabled.
    /// </summary>
    [Reactive] private TrayCloseBehavior _trayCloseBehavior = TrayCloseBehavior.MinimizeToTray;

    /// <summary>
    /// Minimize behavior when tray is enabled.
    /// </summary>
    [Reactive] private TrayMinimizeBehavior _trayMinimizeBehavior = TrayMinimizeBehavior.MinimizeToTaskbar;

    // Original values for merge change tracking
    private bool _originalUseP4Merge;
    private string _originalExternalMergeApplication = string.Empty;
    private string _originalExternalMergeArguments = string.Empty;

    public ObservableCollection<TrayCloseBehavior> TrayCloseBehaviorOptions { get; } =
    [
        TrayCloseBehavior.MinimizeToTray,
        TrayCloseBehavior.ExitApplication
    ];

    public ObservableCollection<TrayMinimizeBehavior> TrayMinimizeBehaviorOptions { get; } =
    [
        TrayMinimizeBehavior.MinimizeToTaskbar,
        TrayMinimizeBehavior.MinimizeToTray
    ];

    /// <summary>
    /// Command to browse for external diff application.
    /// </summary>
    [ReactiveCommand]
    private async Task BrowseExternalDiffApplication()
    {
        var topLevel = Avalonia.Application.Current?.ApplicationLifetime is 
            Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;

        if (topLevel == null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = "Select External Diff Application",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new Avalonia.Platform.Storage.FilePickerFileType("Executable Files")
                {
                    Patterns = new[] { "*.exe", "*.bat", "*.cmd", "*.sh" }
                },
                new Avalonia.Platform.Storage.FilePickerFileType("All Files")
                {
                    Patterns = new[] { "*" }
                }
            }
        });

        if (files.Count > 0)
        {
            ExternalDiffApplication = files[0].Path.LocalPath;
        }
    }

    /// <summary>
    /// Command to browse for external merge application.
    /// </summary>
    /// TODO: This is not cross platform friendly I don't think (very windows)
    [ReactiveCommand]
    private async Task BrowseExternalMergeApplication()
    {
        var topLevel = Avalonia.Application.Current?.ApplicationLifetime is 
            Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;

        if (topLevel == null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = "Select External Merge Application",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new Avalonia.Platform.Storage.FilePickerFileType("Executable Files")
                {
                    Patterns = new[] { "*.exe", "*.bat", "*.cmd", "*.sh" }
                },
                new Avalonia.Platform.Storage.FilePickerFileType("All Files")
                {
                    Patterns = new[] { "*" }
                }
            }
        });

        if (files.Count > 0)
        {
            ExternalMergeApplication = files[0].Path.LocalPath;
        }
    }

    /// <summary>
    /// Opens the Icon Editor dialog for customizing AppIcon.* overrides.
    /// </summary>
    [ReactiveCommand]
    private async Task OpenIconEditor()
    {
        var dialogService = global::Splat.Locator.Current.GetService(typeof(IDialogService)) as IDialogService;
        if (dialogService != null)
        {
            await dialogService.ShowIconEditorDialogAsync();
        }
    }

    public SettingsDialogViewModel(
        UserSettings userSettings, 
        IAutoRefreshService autoRefreshService,
        INotificationService notificationService, 
        ILogger logger) : 
        base(logger, notificationService)
    {
        _userSettings = userSettings;
        _autoRefreshService = autoRefreshService;
        _originalTheme = userSettings.Theme;
        _originalAutoRefreshEnabled = autoRefreshService.IsEnabled;
        _originalAutoRefreshInterval = autoRefreshService.IntervalMinutes;
        _originalDefaultPageSize = userSettings.DefaultPageSize;
        _originalIsCompactMode = userSettings.IsCompactMode;
        _originalFontScale = userSettings.FontScale;
        _originalRibbonCount = userSettings.TopBarAnimation.RibbonCount;
        _originalEdgeGlowStrength = userSettings.TopBarAnimation.EdgeGlowStrength;
        _originalAnimationSpeed = userSettings.TopBarAnimation.AnimationSpeed;
        _originalWaveAmplitude = userSettings.TopBarAnimation.WaveAmplitude;
        _originalWaveFrequency = userSettings.TopBarAnimation.WaveFrequency;
        _originalWaveDetail = userSettings.TopBarAnimation.WaveDetail;
        _originalRibbonThickness = userSettings.TopBarAnimation.RibbonThickness;
        _originalLayerSpacing = userSettings.TopBarAnimation.LayerSpacing;
        _originalShadowStrength = userSettings.TopBarAnimation.ShadowStrength;
        _originalEdgeFadeWidth = userSettings.TopBarAnimation.EdgeFadeWidth;
        _originalEdgeFadeStrength = userSettings.TopBarAnimation.EdgeFadeStrength;
        _originalParallaxStrength = userSettings.TopBarAnimation.ParallaxStrength;
        _originalParallaxSpeed = userSettings.TopBarAnimation.ParallaxSpeed;
        _originalSheenStrength = userSettings.TopBarAnimation.SheenStrength;
        _originalSheenWidth = userSettings.TopBarAnimation.SheenWidth;
        _originalSheenSpeed = userSettings.TopBarAnimation.SheenSpeed;
        _originalSheenFrequency = userSettings.TopBarAnimation.SheenFrequency;
        _originalTrayEnabled = userSettings.SystemTray?.IsEnabled ?? false;
        _originalStartMinimizedToTray = userSettings.SystemTray?.StartMinimizedToTray ?? false;
        _originalTrayCloseBehavior = userSettings.SystemTray?.CloseBehavior ?? TrayCloseBehavior.MinimizeToTray;
        _originalTrayMinimizeBehavior = userSettings.SystemTray?.MinimizeBehavior ?? TrayMinimizeBehavior.MinimizeToTaskbar;
        _originalUseExternalDiff = userSettings.ExternalDiff.UseExternalDiff;
        _originalExternalDiffApplication = userSettings.ExternalDiff.Application;
        _originalExternalDiffArguments = userSettings.ExternalDiff.Arguments;
        _originalUseP4Merge = userSettings.ExternalMerge.UseP4Merge;
        _originalExternalMergeApplication = userSettings.ExternalMerge.Application;
        _originalExternalMergeArguments = userSettings.ExternalMerge.Arguments;

        // Set initial selection based on current settings
        SelectedTheme = ThemeOptions.FirstOrDefault(t => t.Mode == userSettings.Theme)
                        ?? ThemeOptions[1]; // Default to Dark
        SelectedPage = SettingsPages[0];
        IsCompactMode = userSettings.IsCompactMode;
        AutoRefreshEnabled = autoRefreshService.IsEnabled;
        AutoRefreshIntervalMinutes = autoRefreshService.IntervalMinutes;
        DefaultPageSize = userSettings.DefaultPageSize;
        FontScale = userSettings.FontScale;
        RibbonCount = userSettings.TopBarAnimation.RibbonCount;
        EdgeGlowStrength = userSettings.TopBarAnimation.EdgeGlowStrength;
        AnimationSpeed = userSettings.TopBarAnimation.AnimationSpeed;
        WaveAmplitude = userSettings.TopBarAnimation.WaveAmplitude;
        WaveFrequency = userSettings.TopBarAnimation.WaveFrequency;
        WaveDetail = userSettings.TopBarAnimation.WaveDetail;
        RibbonThickness = userSettings.TopBarAnimation.RibbonThickness;
        LayerSpacing = userSettings.TopBarAnimation.LayerSpacing;
        ShadowStrength = userSettings.TopBarAnimation.ShadowStrength;
        EdgeFadeWidth = userSettings.TopBarAnimation.EdgeFadeWidth;
        EdgeFadeStrength = userSettings.TopBarAnimation.EdgeFadeStrength;
        ParallaxStrength = userSettings.TopBarAnimation.ParallaxStrength;
        ParallaxSpeed = userSettings.TopBarAnimation.ParallaxSpeed;
        SheenStrength = userSettings.TopBarAnimation.SheenStrength;
        SheenWidth = userSettings.TopBarAnimation.SheenWidth;
        SheenSpeed = userSettings.TopBarAnimation.SheenSpeed;
        SheenFrequency = userSettings.TopBarAnimation.SheenFrequency;
        TrayEnabled = userSettings.SystemTray?.IsEnabled ?? false;
        StartMinimizedToTray = userSettings.SystemTray?.StartMinimizedToTray ?? false;
        TrayCloseBehavior = userSettings.SystemTray?.CloseBehavior ?? TrayCloseBehavior.MinimizeToTray;
        TrayMinimizeBehavior = userSettings.SystemTray?.MinimizeBehavior ?? TrayMinimizeBehavior.MinimizeToTaskbar;
        UseExternalDiff = userSettings.ExternalDiff.UseExternalDiff;
        ExternalDiffApplication = userSettings.ExternalDiff.Application;
        ExternalDiffArguments = userSettings.ExternalDiff.Arguments;
        UseP4Merge = userSettings.ExternalMerge.UseP4Merge;
        ExternalMergeApplication = userSettings.ExternalMerge.Application;
        ExternalMergeArguments = userSettings.ExternalMerge.Arguments;

        // Track theme changes
        this.WhenAnyValue(x => x.SelectedPage)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(IsAppearancePageSelected));
                this.RaisePropertyChanged(nameof(IsPerformancePageSelected));
                this.RaisePropertyChanged(nameof(IsDisplayPageSelected));
                this.RaisePropertyChanged(nameof(IsAnimationPageSelected));
                this.RaisePropertyChanged(nameof(IsDiffPageSelected));
                this.RaisePropertyChanged(nameof(IsMergePageSelected));
                this.RaisePropertyChanged(nameof(IsSystemTrayPageSelected));
            });

        this.WhenAnyValue(x => x.SelectedTheme)
            .Skip(1)
            .Subscribe(theme =>
            {
                if (theme != null)
                {
                    // Apply theme in real-time for preview
                    ApplyTheme(theme.Mode);
                    UpdateHasChanges();
                }
            });

        // Track compact mode changes
        this.WhenAnyValue(x => x.IsCompactMode)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        this.WhenAnyValue(x => x.FontScale)
            .Skip(1)
            .Subscribe(scale =>
            {
                ApplyFontScale(scale);
                UpdateHasChanges();
            });

        // Track auto-refresh and page size changes
        this.WhenAnyValue(x => x.AutoRefreshEnabled, x => x.AutoRefreshIntervalMinutes, x => x.DefaultPageSize)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        Observable.Merge(
                this.WhenAnyValue(x => x.RibbonCount).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EdgeGlowStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.AnimationSpeed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.WaveAmplitude).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.WaveFrequency).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.WaveDetail).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.RibbonThickness).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.LayerSpacing).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.ShadowStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EdgeFadeWidth).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.EdgeFadeStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.ParallaxStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.ParallaxSpeed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.SheenStrength).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.SheenWidth).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.SheenSpeed).Select(_ => Unit.Default),
                this.WhenAnyValue(x => x.SheenFrequency).Select(_ => Unit.Default))
            .Subscribe(_ =>
            {
                ApplyTopBarAnimation();
                UpdateHasChanges();
            });

        // Track external diff changes
        this.WhenAnyValue(x => x.UseExternalDiff, x => x.ExternalDiffApplication, x => x.ExternalDiffArguments)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        // Track external merge changes
        this.WhenAnyValue(x => x.UseP4Merge, x => x.ExternalMergeApplication, x => x.ExternalMergeArguments)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());

        this.WhenAnyValue(x => x.TrayEnabled, x => x.StartMinimizedToTray, x => x.TrayCloseBehavior, x => x.TrayMinimizeBehavior)
            .Skip(1)
            .Subscribe(_ => UpdateHasChanges());
    }

    private void UpdateHasChanges()
    {
        HasChanges = (SelectedTheme?.Mode != _originalTheme) ||
                     (IsCompactMode != _originalIsCompactMode) ||
                     (AutoRefreshEnabled != _originalAutoRefreshEnabled) ||
                     (AutoRefreshIntervalMinutes != _originalAutoRefreshInterval) ||
                     (DefaultPageSize != _originalDefaultPageSize) ||
                     Math.Abs(FontScale - _originalFontScale) > 0.0001 ||
                     (RibbonCount != _originalRibbonCount) ||
                     Math.Abs(EdgeGlowStrength - _originalEdgeGlowStrength) > 0.0001 ||
                     Math.Abs(AnimationSpeed - _originalAnimationSpeed) > 0.0001 ||
                     Math.Abs(WaveAmplitude - _originalWaveAmplitude) > 0.0001 ||
                     Math.Abs(WaveFrequency - _originalWaveFrequency) > 0.0001 ||
                     Math.Abs(WaveDetail - _originalWaveDetail) > 0.0001 ||
                     Math.Abs(RibbonThickness - _originalRibbonThickness) > 0.0001 ||
                     Math.Abs(LayerSpacing - _originalLayerSpacing) > 0.0001 ||
                     Math.Abs(ShadowStrength - _originalShadowStrength) > 0.0001 ||
                     Math.Abs(EdgeFadeWidth - _originalEdgeFadeWidth) > 0.0001 ||
                     Math.Abs(EdgeFadeStrength - _originalEdgeFadeStrength) > 0.0001 ||
                     Math.Abs(ParallaxStrength - _originalParallaxStrength) > 0.0001 ||
                     Math.Abs(ParallaxSpeed - _originalParallaxSpeed) > 0.0001 ||
                     Math.Abs(SheenStrength - _originalSheenStrength) > 0.0001 ||
                     Math.Abs(SheenWidth - _originalSheenWidth) > 0.0001 ||
                     Math.Abs(SheenSpeed - _originalSheenSpeed) > 0.0001 ||
                     Math.Abs(SheenFrequency - _originalSheenFrequency) > 0.0001 ||
                     (UseExternalDiff != _originalUseExternalDiff) ||
                     (ExternalDiffApplication != _originalExternalDiffApplication) ||
                     (ExternalDiffArguments != _originalExternalDiffArguments) ||
                     (UseP4Merge != _originalUseP4Merge) ||
                     (ExternalMergeApplication != _originalExternalMergeApplication) ||
                     (ExternalMergeArguments != _originalExternalMergeArguments) ||
                     (TrayEnabled != _originalTrayEnabled) ||
                     (StartMinimizedToTray != _originalStartMinimizedToTray) ||
                     (TrayCloseBehavior != _originalTrayCloseBehavior) ||
                     (TrayMinimizeBehavior != _originalTrayMinimizeBehavior);
    }

    /// <summary>
    /// Applies the specified theme to the application in real-time.
    /// </summary>
    private void ApplyTheme(ThemeMode mode)
    {
        var app = Application.Current;
        if (app == null) return;

        ThemeVariant? themeVariant = mode switch
        {
            ThemeMode.Light => ThemeVariant.Light,
            ThemeMode.Dark => ThemeVariant.Dark,
            ThemeMode.Aquatic => SemiTheme.Aquatic,
            ThemeMode.Desert => SemiTheme.Desert,
            ThemeMode.Dusk => SemiTheme.Dusk,
            ThemeMode.NightSky => SemiTheme.NightSky,
            _ => ThemeVariant.Dark
        };

        app.RequestedThemeVariant = themeVariant;
        ApplyFontScale(FontScale);
        _logger.Debug("Applied theme preview: {Theme}", mode);
    }

    private void ApplyFontScale(double scale)
    {
        if (Application.Current is App app)
        {
            app.ApplyFontScale(scale);
        }
    }

    private void ApplyTopBarAnimation()
    {
        _userSettings.TopBarAnimation.RibbonCount = Math.Clamp(
            RibbonCount,
            TopBarAnimationSettings.MinRibbonCount,
            TopBarAnimationSettings.MaxRibbonCount);
        _userSettings.TopBarAnimation.EdgeGlowStrength = Math.Clamp(
            EdgeGlowStrength,
            TopBarAnimationSettings.MinEdgeGlowStrength,
            TopBarAnimationSettings.MaxEdgeGlowStrength);
        _userSettings.TopBarAnimation.AnimationSpeed = Math.Clamp(AnimationSpeed, TopBarAnimationSettings.MinAnimationSpeed, TopBarAnimationSettings.MaxAnimationSpeed);
        _userSettings.TopBarAnimation.WaveAmplitude = Math.Clamp(WaveAmplitude, TopBarAnimationSettings.MinWaveAmplitude, TopBarAnimationSettings.MaxWaveAmplitude);
        _userSettings.TopBarAnimation.WaveFrequency = Math.Clamp(WaveFrequency, TopBarAnimationSettings.MinWaveFrequency, TopBarAnimationSettings.MaxWaveFrequency);
        _userSettings.TopBarAnimation.WaveDetail = Math.Clamp(WaveDetail, TopBarAnimationSettings.MinWaveDetail, TopBarAnimationSettings.MaxWaveDetail);
        _userSettings.TopBarAnimation.RibbonThickness = Math.Clamp(RibbonThickness, TopBarAnimationSettings.MinRibbonThickness, TopBarAnimationSettings.MaxRibbonThickness);
        _userSettings.TopBarAnimation.LayerSpacing = Math.Clamp(LayerSpacing, TopBarAnimationSettings.MinLayerSpacing, TopBarAnimationSettings.MaxLayerSpacing);
        _userSettings.TopBarAnimation.ShadowStrength = Math.Clamp(ShadowStrength, TopBarAnimationSettings.MinShadowStrength, TopBarAnimationSettings.MaxShadowStrength);
        _userSettings.TopBarAnimation.EdgeFadeWidth = Math.Clamp(EdgeFadeWidth, TopBarAnimationSettings.MinEdgeFadeWidth, TopBarAnimationSettings.MaxEdgeFadeWidth);
        _userSettings.TopBarAnimation.EdgeFadeStrength = Math.Clamp(EdgeFadeStrength, TopBarAnimationSettings.MinEdgeFadeStrength, TopBarAnimationSettings.MaxEdgeFadeStrength);
        _userSettings.TopBarAnimation.ParallaxStrength = Math.Clamp(ParallaxStrength, TopBarAnimationSettings.MinParallaxStrength, TopBarAnimationSettings.MaxParallaxStrength);
        _userSettings.TopBarAnimation.ParallaxSpeed = Math.Clamp(ParallaxSpeed, TopBarAnimationSettings.MinParallaxSpeed, TopBarAnimationSettings.MaxParallaxSpeed);
        _userSettings.TopBarAnimation.SheenStrength = Math.Clamp(SheenStrength, TopBarAnimationSettings.MinSheenStrength, TopBarAnimationSettings.MaxSheenStrength);
        _userSettings.TopBarAnimation.SheenWidth = Math.Clamp(SheenWidth, TopBarAnimationSettings.MinSheenWidth, TopBarAnimationSettings.MaxSheenWidth);
        _userSettings.TopBarAnimation.SheenSpeed = Math.Clamp(SheenSpeed, TopBarAnimationSettings.MinSheenSpeed, TopBarAnimationSettings.MaxSheenSpeed);
        _userSettings.TopBarAnimation.SheenFrequency = Math.Clamp(SheenFrequency, TopBarAnimationSettings.MinSheenFrequency, TopBarAnimationSettings.MaxSheenFrequency);
    }

    private void ApplyTopBarAnimation(
        int ribbonCount,
        double edgeGlowStrength,
        double animationSpeed,
        double waveAmplitude,
        double waveFrequency,
        double waveDetail,
        double ribbonThickness,
        double layerSpacing,
        double shadowStrength,
        double edgeFadeWidth,
        double edgeFadeStrength,
        double parallaxStrength,
        double parallaxSpeed,
        double sheenStrength,
        double sheenWidth,
        double sheenSpeed,
        double sheenFrequency)
    {
        RibbonCount = ribbonCount;
        EdgeGlowStrength = edgeGlowStrength;
        AnimationSpeed = animationSpeed;
        WaveAmplitude = waveAmplitude;
        WaveFrequency = waveFrequency;
        WaveDetail = waveDetail;
        RibbonThickness = ribbonThickness;
        LayerSpacing = layerSpacing;
        ShadowStrength = shadowStrength;
        EdgeFadeWidth = edgeFadeWidth;
        EdgeFadeStrength = edgeFadeStrength;
        ParallaxStrength = parallaxStrength;
        ParallaxSpeed = parallaxSpeed;
        SheenStrength = sheenStrength;
        SheenWidth = sheenWidth;
        SheenSpeed = sheenSpeed;
        SheenFrequency = sheenFrequency;
        ApplyTopBarAnimation();
    }

    /// <summary>
    /// Override to save settings before closing.
    /// </summary>
    protected override Task<bool> OnOKAsync()
    {
        // Save theme
        if (SelectedTheme != null)
        {
            _userSettings.Theme = SelectedTheme.Mode;
            _originalTheme = SelectedTheme.Mode;
        }

        // Save UI mode
        if (_userSettings.IsCompactMode != IsCompactMode)
        {
            _userSettings.IsCompactMode = IsCompactMode;
            _originalIsCompactMode = IsCompactMode;
        }

        // Save auto-refresh settings
        _autoRefreshService.UpdateSettings(AutoRefreshEnabled, AutoRefreshIntervalMinutes);
        _originalAutoRefreshEnabled = AutoRefreshEnabled;
        _originalAutoRefreshInterval = AutoRefreshIntervalMinutes;

        // Save page size setting
        _userSettings.DefaultPageSize = DefaultPageSize;
        _originalDefaultPageSize = DefaultPageSize;

        _userSettings.FontScale = FontScale;
        _originalFontScale = FontScale;

        ApplyTopBarAnimation();
        _originalRibbonCount = RibbonCount;
        _originalEdgeGlowStrength = EdgeGlowStrength;
        _originalAnimationSpeed = AnimationSpeed;
        _originalWaveAmplitude = WaveAmplitude;
        _originalWaveFrequency = WaveFrequency;
        _originalWaveDetail = WaveDetail;
        _originalRibbonThickness = RibbonThickness;
        _originalLayerSpacing = LayerSpacing;
        _originalShadowStrength = ShadowStrength;
        _originalEdgeFadeWidth = EdgeFadeWidth;
        _originalEdgeFadeStrength = EdgeFadeStrength;
        _originalParallaxStrength = ParallaxStrength;
        _originalParallaxSpeed = ParallaxSpeed;
        _originalSheenStrength = SheenStrength;
        _originalSheenWidth = SheenWidth;
        _originalSheenSpeed = SheenSpeed;
        _originalSheenFrequency = SheenFrequency;

        // Save external diff settings
        _userSettings.ExternalDiff.UseExternalDiff = UseExternalDiff;
        _userSettings.ExternalDiff.Application = ExternalDiffApplication;
        _userSettings.ExternalDiff.Arguments = ExternalDiffArguments;
        _originalUseExternalDiff = UseExternalDiff;
        _originalExternalDiffApplication = ExternalDiffApplication;
        _originalExternalDiffArguments = ExternalDiffArguments;

        // Save external merge settings
        _userSettings.ExternalMerge.UseP4Merge = UseP4Merge;
        _userSettings.ExternalMerge.Application = ExternalMergeApplication;
        _userSettings.ExternalMerge.Arguments = ExternalMergeArguments;
        _originalUseP4Merge = UseP4Merge;
        _originalExternalMergeApplication = ExternalMergeApplication;
        _originalExternalMergeArguments = ExternalMergeArguments;

        _userSettings.SystemTray.IsEnabled = TrayEnabled;
        _userSettings.SystemTray.StartMinimizedToTray = StartMinimizedToTray;
        _userSettings.SystemTray.CloseBehavior = TrayCloseBehavior;
        _userSettings.SystemTray.MinimizeBehavior = TrayMinimizeBehavior;
        _originalTrayEnabled = TrayEnabled;
        _originalStartMinimizedToTray = StartMinimizedToTray;
        _originalTrayCloseBehavior = TrayCloseBehavior;
        _originalTrayMinimizeBehavior = TrayMinimizeBehavior;

        _userSettings.Save();
        HasChanges = false;
        _logger.Information("Settings saved. Theme: {Theme}, AutoRefresh: {Enabled} ({Interval} min), PageSize: {PageSize}, FontScale: {FontScale}, ExternalDiff: {UseExternal}, UseP4Merge: {UseP4Merge}", 
            SelectedTheme?.Mode, AutoRefreshEnabled, AutoRefreshIntervalMinutes, DefaultPageSize, FontScale, UseExternalDiff, UseP4Merge);
        
        return base.OnOKAsync();
    }

    /// <summary>
    /// Override to revert theme changes before closing.
    /// </summary>
    protected override Task<bool> OnCancelAsync()
    {
        // Revert to original theme
        ApplyTheme(_originalTheme);
        ApplyFontScale(_originalFontScale);
        ApplyTopBarAnimation(
            _originalRibbonCount,
            _originalEdgeGlowStrength,
            _originalAnimationSpeed,
            _originalWaveAmplitude,
            _originalWaveFrequency,
            _originalWaveDetail,
            _originalRibbonThickness,
            _originalLayerSpacing,
            _originalShadowStrength,
            _originalEdgeFadeWidth,
            _originalEdgeFadeStrength,
            _originalParallaxStrength,
            _originalParallaxSpeed,
            _originalSheenStrength,
            _originalSheenWidth,
            _originalSheenSpeed,
            _originalSheenFrequency);
        _logger.Debug("Settings cancelled, reverted to original theme: {Theme}", _originalTheme);
        return base.OnCancelAsync();
    }
}
