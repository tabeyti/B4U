using Avalonia.Media;
using Avalonia.Media.Imaging;
using B4U.Models;
using B4U.Configuration;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Avalonia.Svg.Skia;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels;

/// <summary>
/// ViewModel for the right sidebar tool launcher.
/// </summary>
public partial class ToolSidebarViewModel : ViewModelBase
{
    private readonly DockFactory _dockFactory;
    private readonly ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly IExternalToolService _externalToolService;
    private readonly IRefreshCoordinator _refreshCoordinator;

    public IReadOnlyList<ToolViewModelBase> Tools { get; }
    public ObservableCollection<ToolSidebarExternalToolItemViewModel> ExternalTools { get; } = new();

    [Reactive] private bool _isCompactMode = false;

    public ToolSidebarViewModel(
        ILogger logger,
        DockFactory dockFactory,
        IToolCatalogService toolCatalogService,
        INotificationService notificationService,
        IExternalToolService externalToolService,
        IRefreshCoordinator refreshCoordinator,
        UserSettings userSettings)
    {
        _logger = logger;
        _dockFactory = dockFactory;
        _notificationService = notificationService;
        _externalToolService = externalToolService;
        _refreshCoordinator = refreshCoordinator;
        Tools = toolCatalogService.GetSidebarTools();

        userSettings.WhenAnyValue(us => us.IsCompactMode).Subscribe(new Action<bool>(isCompact =>
        {
            IsCompactMode = isCompact;
        }));

        ReloadExternalTools();
        _externalToolService.ToolsChanged
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(new Action<System.Reactive.Unit>(_ => ReloadExternalTools()));
    }

    [ReactiveCommand]
    private void ActivateTool(ToolViewModelBase tool)
    {
        _dockFactory.ShowTool(tool);
    }

    [ReactiveCommand]
    private async Task ActivateExternalTool(ToolSidebarExternalToolItemViewModel? tool)
    {
        if (tool == null)
        {
            return;
        }

        try
        {
            ExternalToolResult result = await _externalToolService.ExecuteAsync(
                tool.Definition,
                ExternalToolExecutionContext.Empty);

            if (!result.Success)
            {
                await _notificationService.NotifyError(
                    result.ErrorMessage ?? result.StandardError ?? "Unknown error",
                    $"External tool '{tool.Title}' failed");
                return;
            }

            if (tool.Definition.RefreshAfterExecution)
            {
                await _refreshCoordinator.RefreshVisibleToolsAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to execute sidebar external tool '{ToolName}'", tool.Title);
            await _notificationService.NotifyError(ex, $"External tool '{tool.Title}' failed");
        }
    }

    private void ReloadExternalTools()
    {
        ExternalTools.Clear();

        foreach (ExternalToolDefinition tool in _externalToolService.GetToolsMenuItems())
        {
            ExternalTools.Add(new ToolSidebarExternalToolItemViewModel(tool));
        }
    }
}

/// <summary>
/// Sidebar launcher item for an external tool definition.
/// </summary>
public sealed class ToolSidebarExternalToolItemViewModel : ViewModelBase
{
    /// <summary>
    /// The external tool definition to launch.
    /// </summary>
    public ExternalToolDefinition Definition { get; }

    /// <summary>
    /// Display title for the launcher.
    /// </summary>
    public string Title => Definition.Name;

    /// <summary>
    /// Optional icon image loaded from a custom file path.
    /// </summary>
    public IImage? IconSource { get; }

    /// <summary>
    /// Material icon fallback used when no custom icon is available.
    /// </summary>
    public string IconKey => Definition.IconKey;

    /// <summary>
    /// Whether a custom icon was loaded successfully.
    /// </summary>
    public bool HasCustomIcon => IconSource != null;

    public ToolSidebarExternalToolItemViewModel(ExternalToolDefinition definition)
    {
        Definition = definition.Clone();
        IconSource = TryLoadIcon(Definition.IconPath);
    }

    private static IImage? TryLoadIcon(string? iconPath)
    {
        if (string.IsNullOrWhiteSpace(iconPath) || !File.Exists(iconPath))
        {
            return null;
        }

        try
        {
            string extension = Path.GetExtension(iconPath);
            if (string.Equals(extension, ".svg", System.StringComparison.OrdinalIgnoreCase))
            {
                return new SvgImage
                {
                    Source = SvgSource.Load(iconPath, baseUri: null)
                };
            }

            return new Bitmap(iconPath);
        }
        catch
        {
            return null;
        }
    }
}
