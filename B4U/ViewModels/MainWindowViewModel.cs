using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Serializer;
using Serilog;
using B4U.Configuration;
using B4U.Services;
using System.IO;
using System.Text;

namespace B4U.ViewModels;

internal sealed class MainWindowViewModel : ViewModelBase
{
    private readonly ILogger _logger;
    private readonly DockFactory _dockFactory;
    private readonly IDockSerializer _dockSerializer;

    public MainWindowViewModel(
        ILogger logger,
        LayoutSettings layoutSettings,
        HeaderStatusViewModel headerStatusViewModel,
        ConnectionManager connectionManager,
        DockFactory dockFactory,
        IDockSerializer dockSerializer)
    {
        _logger = logger;
        _dockFactory = dockFactory;
        _dockSerializer = dockSerializer;
        LayoutSettings = layoutSettings;
        HeaderStatusViewModel = headerStatusViewModel;
        ConnectionManager = connectionManager;

        Layout = LoadLayout();
    }

    public LayoutSettings LayoutSettings { get; }

    public HeaderStatusViewModel HeaderStatusViewModel { get; }

    public ConnectionManager ConnectionManager { get; }

    public IRootDock Layout { get; }

    public void SaveLayout()
    {
        try
        {
            LayoutSettings.DockLayoutJson = _dockSerializer.Serialize(Layout);
            LayoutSettings.Save();
            _logger.Information("Saved shell layout");
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to save shell layout");
        }
    }

    private IRootDock LoadLayout()
    {
        if (!string.IsNullOrWhiteSpace(LayoutSettings.DockLayoutJson))
        {
            try
            {
                using MemoryStream stream = new(Encoding.UTF8.GetBytes(LayoutSettings.DockLayoutJson));
                IRootDock? restoredLayout = _dockSerializer.Load<IRootDock?>(stream);
                if (restoredLayout is not null)
                {
                    _dockFactory.InitLayout(restoredLayout);
                    _logger.Information("Loaded persisted shell layout");
                    return restoredLayout;
                }
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Failed to restore persisted shell layout");
            }
        }

        IRootDock defaultLayout = _dockFactory.CreateLayout();
        _dockFactory.InitLayout(defaultLayout);
        _logger.Information("Loaded default shell layout");
        return defaultLayout;
    }
}
