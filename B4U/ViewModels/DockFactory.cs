using Dock.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.ReactiveUI;
using Dock.Model.ReactiveUI.Controls;
using B4U.ViewModels.Tools;

namespace B4U.ViewModels;

internal sealed class DockFactory : Factory
{
    private readonly ConnectionsToolViewModel _connectionsToolViewModel;
    private readonly PendingToolViewModel _pendingToolViewModel;
    private readonly DiffToolViewModel _diffToolViewModel;
    private IRootDock? _rootDock;

    public DockFactory(
        ConnectionsToolViewModel connectionsToolViewModel,
        PendingToolViewModel pendingToolViewModel,
        DiffToolViewModel diffToolViewModel)
    {
        _connectionsToolViewModel = connectionsToolViewModel;
        _pendingToolViewModel = pendingToolViewModel;
        _diffToolViewModel = diffToolViewModel;
    }

    public override IRootDock CreateLayout()
    {
        ToolDock primaryDock = new()
        {
            Id = "PrimaryTools",
            ActiveDockable = _connectionsToolViewModel,
            VisibleDockables = CreateList<IDockable>(_connectionsToolViewModel, _pendingToolViewModel)
        };

        ToolDock secondaryDock = new()
        {
            Id = "SecondaryTools",
            ActiveDockable = _diffToolViewModel,
            VisibleDockables = CreateList<IDockable>(_diffToolViewModel)
        };

        ProportionalDock workspaceDock = new()
        {
            Orientation = Orientation.Horizontal,
            VisibleDockables = CreateList<IDockable>(
                primaryDock,
                new ProportionalDockSplitter(),
                secondaryDock)
        };

        IRootDock rootDock = CreateRootDock();
        rootDock.DefaultDockable = workspaceDock;
        rootDock.ActiveDockable = workspaceDock;
        rootDock.VisibleDockables = CreateList<IDockable>(workspaceDock);

        _rootDock = rootDock;
        return rootDock;
    }

    public override void InitLayout(IDockable layout)
    {
        if (layout is IRootDock rootDock)
        {
            _rootDock = rootDock;
        }

        DockableLocator = new Dictionary<string, Func<IDockable?>>
        {
            ["Root"] = () => _rootDock,
            [_connectionsToolViewModel.Id] = () => _connectionsToolViewModel,
            [_pendingToolViewModel.Id] = () => _pendingToolViewModel,
            [_diffToolViewModel.Id] = () => _diffToolViewModel,
        };

        HostWindowLocator = new Dictionary<string, Func<IHostWindow?>>
        {
            [nameof(IDockWindow)] = static () => new HostWindow()
        };

        base.InitLayout(layout);
    }
}
