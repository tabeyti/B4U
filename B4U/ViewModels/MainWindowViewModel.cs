using Dock.Model.Controls;
using Dock.Model.Core;
using Serilog;
using B4U.Configuration;
using B4U.Services;

namespace B4U.ViewModels;

internal sealed class MainWindowViewModel : ViewModelBase
{
    private readonly ILogger _logger;
    private readonly DockFactory _dockFactory;

    public MainWindowViewModel(
        ILogger logger,
        LayoutSettings layoutSettings,
        HeaderStatusViewModel headerStatusViewModel,
        ConnectionManager connectionManager,
        DockFactory dockFactory)
    {
        _logger = logger;
        _dockFactory = dockFactory;
        LayoutSettings = layoutSettings;
        HeaderStatusViewModel = headerStatusViewModel;
        ConnectionManager = connectionManager;

        Layout = _dockFactory.CreateLayout();
        _dockFactory.InitLayout(Layout);
        _logger.Information("Loaded default shell layout");
    }

    public LayoutSettings LayoutSettings { get; }

    public HeaderStatusViewModel HeaderStatusViewModel { get; }

    public ConnectionManager ConnectionManager { get; }

    public IRootDock Layout { get; }
}
