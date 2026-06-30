using Dock.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.ReactiveUI;
using Dock.Model.ReactiveUI.Controls;
using B4U.Configuration;
using B4U.Models;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.CodeReview;
using B4U.ViewModels.Tools.Pending;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using B4U.Services.Tools;

namespace B4U.ViewModels;

public class DockFactory : Factory, IDiffToolProvider
{
    private IRootDock? _rootDock;

    private readonly DiffToolViewModel _diffToolViewModel;
    private readonly BlameToolViewModel _blameToolViewModel;
    private readonly ChangeDetailsToolViewModel _changeDetailsToolViewModel;
    private readonly CodeReviewToolViewModel _codeReviewToolViewModel;
    private readonly IToolCatalogService _toolCatalogService;
    private readonly UserSettings _userSettings;

    private readonly ILogger _logger;
    private readonly ToolViewModelBase? _pendingViewModel;

    private bool AllowFloatingWindows => _userSettings.Docking?.AllowFloatingWindows ?? true;

    public DockFactory(
        ILogger logger,
        IToolCatalogService toolCatalogService,
        UserSettings userSettings,
        DiffToolViewModel diffToolViewModel,
        BlameToolViewModel blameToolViewModel,
        ChangeDetailsToolViewModel changeDetailsToolViewModel,
        CodeReviewToolViewModel codeReviewToolViewModel,
        PendingViewModel pendingViewModel)
    {
        _logger = logger;
        _toolCatalogService = toolCatalogService;
        _userSettings = userSettings;
        _pendingViewModel = pendingViewModel;

        _diffToolViewModel = diffToolViewModel;
        _diffToolViewModel.AttachDockFactory(this);
        _blameToolViewModel = blameToolViewModel;
        _blameToolViewModel.AttachDockFactory(this);
        _changeDetailsToolViewModel = changeDetailsToolViewModel;
        _changeDetailsToolViewModel.AttachDockFactory(this);
        _codeReviewToolViewModel = codeReviewToolViewModel;
        _codeReviewToolViewModel.AttachDockFactory(this);
    }

    public override IRootDock CreateLayout()
    {
        _logger.Debug("Creating default dock layout. AllowFloatingWindows={AllowFloatingWindows}", AllowFloatingWindows);
        _toolCatalogService.ApplyStandardDockingCapabilities(AllowFloatingWindows);

        IReadOnlyList<ToolViewModelBase> primaryTools =
            _toolCatalogService.GetDefaultLayoutTools(ToolCatalogService.PrimaryToolDockId);
        IReadOnlyList<ToolViewModelBase> secondaryTools =
            _toolCatalogService.GetDefaultLayoutTools(ToolCatalogService.SecondaryToolDockId);

        var mainLayout = new ProportionalDock
        {
            Orientation = Orientation.Horizontal,
            DockGroup = "Tools",
            VisibleDockables = CreateList<IDockable>
            (
                new ToolDock
                {
                    Id = ToolCatalogService.PrimaryToolDockId,
                    ActiveDockable = _pendingViewModel,
                    GripMode = GripMode.Visible,
                    Proportion = .50,
                    CanDrag = true,
                    DockGroup = "Tools",
                    VisibleDockables = CreateList<IDockable>(primaryTools.Cast<IDockable>().ToArray()),
                    Alignment = Alignment.Top
                },
                new ProportionalDockSplitter(),
                new ToolDock
                {
                    Id = ToolCatalogService.SecondaryToolDockId,
                    ActiveDockable = _diffToolViewModel,
                    GripMode = GripMode.Visible,
                    Proportion = .50,
                    CanDrag = true,
                    DockGroup = "Tools",
                    VisibleDockables = CreateList<IDockable>(secondaryTools.Cast<IDockable>().ToArray()),
                    Alignment = Alignment.Top
                }
            )
        };

        var rootDock = CreateRootDock();

        rootDock.IsCollapsable = false;
        rootDock.DockGroup = "Tools";
        rootDock.ActiveDockable = mainLayout;
        rootDock.DefaultDockable = mainLayout;
        rootDock.VisibleDockables = CreateList<IDockable>(mainLayout);

        _rootDock = rootDock;

        LogDockLayoutSnapshot("Created default dock layout", rootDock);
        return rootDock;
    }
    
    public override IDockWindow? CreateWindowFrom(IDockable dockable)
    {
        LogDockableSnapshot("Creating floating dock window", dockable);
        if (!AllowFloatingWindows)
        {
            _logger.Warning("Floating dock windows are disabled; refusing to create window for {DockableId}", dockable.Id);
            return null;
        }

        try
        {
            IDockWindow? window = base.CreateWindowFrom(dockable);
            LogWindowSnapshot("Created floating dock window", window);
            LogDockLayoutSnapshot("Dock layout after floating window creation", _rootDock);
            return window;
        }
        catch (Exception ex)
        {
            _logger.Error(
                ex,
                "Failed to create floating dock window for {DockableId}. Owner={OwnerId}, OwnerType={OwnerType}, OwnerVisibleCount={OwnerVisibleCount}, RootWindowCount={RootWindowCount}",
                dockable.Id,
                dockable.Owner?.Id,
                dockable.Owner?.GetType().Name,
                dockable.Owner is IDock ownerDock ? ownerDock.VisibleDockables?.Count : null,
                _rootDock?.Windows?.Count);
            LogDockLayoutSnapshot("Dock layout after floating window creation failure", _rootDock);
            throw;
        }
    }

    public override void InitLayout(IDockable layout)
    {
        LogDockableSnapshot("Initializing dock layout", layout);
        if (layout is IRootDock rootDock)
        {
            _rootDock = rootDock;

            // Replace deserialized DiffToolViewModel shells with the properly initialized instance
            ReplaceDeserializedDiffTools(rootDock);
        }

        _diffToolViewModel.AttachDockFactory(this);
        _blameToolViewModel.AttachDockFactory(this);
        _changeDetailsToolViewModel.AttachDockFactory(this);
        _codeReviewToolViewModel.AttachDockFactory(this);
        _toolCatalogService.ApplyStandardDockingCapabilities(AllowFloatingWindows);

        Dictionary<string, Func<IDockable?>> dockableLocator = new()
        {
            ["Root"] = () => _rootDock,
        };

        foreach (DockableToolDefinition definition in _toolCatalogService.DockableTools)
        {
            ToolViewModelBase tool = definition.Tool;
            dockableLocator[tool.Id] = () => tool;
        }

        DockableLocator = dockableLocator;

        HostWindowLocator = new Dictionary<string, Func<IHostWindow?>>
        {
            [nameof(IDockWindow)] = () => new HostWindow()
        };

        base.InitLayout(layout);
        LogDockLayoutSnapshot("Initialized dock layout", _rootDock);
    }

    public override void InitDockable(IDockable dockable, IDockable? owner)
    {
        _logger.Debug(
            "Initializing dockable {DockableId} ({DockableType}) with owner {OwnerId} ({OwnerType})",
            dockable.Id,
            dockable.GetType().Name,
            owner?.Id,
            owner?.GetType().Name);
        base.InitDockable(dockable, owner);
        LogDockableSnapshot("Initialized dockable", dockable);
    }

    public override void InitDockWindow(IDockWindow window, IDockable? layout)
    {
        LogWindowSnapshot("Initializing dock window", window);
        LogDockableSnapshot("Dock window layout before init", layout);
        base.InitDockWindow(window, layout);
        LogWindowSnapshot("Initialized dock window", window);
    }

    public override void AddWindow(IRootDock root, IDockWindow window)
    {
        LogWindowSnapshot("Adding dock window", window);
        base.AddWindow(root, window);
        LogDockLayoutSnapshot("Dock layout after adding window", root);
    }

    public override void RemoveWindow(IDockWindow window)
    {
        LogWindowSnapshot("Removing dock window", window);
        base.RemoveWindow(window);
        LogDockLayoutSnapshot("Dock layout after removing window", _rootDock);
    }

    public override void CloseWindow(IDockWindow window)
    {
        LogWindowSnapshot("Closing dock window", window);
        base.CloseWindow(window);
        LogDockLayoutSnapshot("Dock layout after closing window", _rootDock);
    }

    public override void FloatDockable(IDockable dockable)
    {
        LogDockableSnapshot("Floating dockable", dockable);
        base.FloatDockable(dockable);
        LogDockableSnapshot("Floated dockable", dockable);
        LogDockLayoutSnapshot("Dock layout after floating dockable", _rootDock);
    }

    public override void AddDockable(IDock dock, IDockable dockable)
    {
        _logger.Debug(
            "Adding dockable {DockableId} ({DockableType}) to dock {DockId} ({DockType}); existing count={VisibleCount}",
            dockable.Id,
            dockable.GetType().Name,
            dock.Id,
            dock.GetType().Name,
            dock.VisibleDockables?.Count);
        base.AddDockable(dock, dockable);
        LogDockableSnapshot("Added dockable", dockable);
    }

    public override void InsertDockable(IDock dock, IDockable dockable, int index)
    {
        _logger.Debug(
            "Inserting dockable {DockableId} ({DockableType}) into dock {DockId} ({DockType}) at index {Index}; existing count={VisibleCount}",
            dockable.Id,
            dockable.GetType().Name,
            dock.Id,
            dock.GetType().Name,
            index,
            dock.VisibleDockables?.Count);
        base.InsertDockable(dock, dockable, index);
        LogDockableSnapshot("Inserted dockable", dockable);
    }

    public override void RemoveDockable(IDockable dockable, bool collapse)
    {
        LogDockableSnapshot("Removing dockable", dockable);
        base.RemoveDockable(dockable, collapse);
        LogDockableSnapshot("Removed dockable", dockable);
        LogDockLayoutSnapshot("Dock layout after removing dockable", _rootDock);
    }

    public override void CloseDockable(IDockable? dockable)
    {
        LogDockableSnapshot("Closing dockable", dockable);
        if (dockable == null)
        {
            _logger.Warning("Dock requested CloseDockable with a null dockable; ignoring close request");
            return;
        }

        base.CloseDockable(dockable);
        LogDockableSnapshot("Closed dockable", dockable);
    }

    public override void OnWindowOpened(IDockWindow? window)
    {
        LogWindowSnapshot("Dock window opened", window);
        base.OnWindowOpened(window);
    }

    public override bool OnWindowClosing(IDockWindow? window)
    {
        LogWindowSnapshot("Dock window closing", window);
        bool cancel = base.OnWindowClosing(window);
        _logger.Debug("Dock window closing decision: Cancel={Cancel}", cancel);
        LogDockLayoutSnapshot("Dock layout during window closing", _rootDock);
        return cancel;
    }

    public override void OnWindowClosed(IDockWindow? window)
    {
        LogWindowSnapshot("Dock window closed", window);
        base.OnWindowClosed(window);
        LogDockLayoutSnapshot("Dock layout after window closed event", _rootDock);
    }

    public override void OnWindowAdded(IDockWindow? window)
    {
        LogWindowSnapshot("Dock window added", window);
        base.OnWindowAdded(window);
    }

    public override void OnWindowRemoved(IDockWindow? window)
    {
        LogWindowSnapshot("Dock window removed", window);
        base.OnWindowRemoved(window);
        LogDockLayoutSnapshot("Dock layout after window removed event", _rootDock);
    }

    public override void OnDockableUndocked(IDockable? dockable, DockOperation operation)
    {
        _logger.Debug("Dockable undocked. Operation={Operation}", operation);
        LogDockableSnapshot("Dockable undocked", dockable);
        base.OnDockableUndocked(dockable, operation);
    }

    public override void OnDockableDocked(IDockable? dockable, DockOperation operation)
    {
        _logger.Debug("Dockable docked. Operation={Operation}", operation);
        LogDockableSnapshot("Dockable docked", dockable);
        base.OnDockableDocked(dockable, operation);
    }

    public override bool OnDockableClosing(IDockable? dockable)
    {
        LogDockableSnapshot("Dockable closing", dockable);
        bool cancel = base.OnDockableClosing(dockable);
        _logger.Debug("Dockable closing decision for {DockableId}: Cancel={Cancel}", dockable?.Id, cancel);
        return cancel;
    }

    public override void OnDockableClosed(IDockable? dockable)
    {
        LogDockableSnapshot("Dockable closed", dockable);
        base.OnDockableClosed(dockable);
    }

    public override void OnDockableRemoved(IDockable? dockable)
    {
        LogDockableSnapshot("Dockable removed event", dockable);
        base.OnDockableRemoved(dockable);
    }

    public override void OnDockableAdded(IDockable? dockable)
    {
        LogDockableSnapshot("Dockable added event", dockable);
        base.OnDockableAdded(dockable);
    }

    #region Diff Tool Management

    /// <summary>
    /// Gets the primary diff tool instance.
    /// </summary>
    public DiffToolViewModel DiffTool => _diffToolViewModel;

    /// <summary>
    /// Gets the diff tool and activates it.
    /// </summary>
    public DiffToolViewModel GetDiffTool()
    {
        return _diffToolViewModel;
    }

    /// <inheritdoc />
    public void EnsureDiffToolVisible()
    {
        ShowTool(_diffToolViewModel);
    }

    /// <inheritdoc />
    public DiffDocumentViewModel? GetPreviewDocument() => 
        _diffToolViewModel.PreviewDocument;

    /// <summary>
    /// Gets the blame tool and activates it.
    /// </summary>
    public BlameToolViewModel GetBlameTool()
    {
        return _blameToolViewModel;
    }

    /// <summary>
    /// Gets the submitted change details tool and activates it.
    /// </summary>
    public ChangeDetailsToolViewModel GetChangeDetailsTool()
    {
        return _changeDetailsToolViewModel;
    }

    /// <summary>
    /// Gets the code review tool instance.
    /// </summary>
    public CodeReviewToolViewModel GetCodeReviewTool()
    {
        return _codeReviewToolViewModel;
    }

    #endregion

    public void ResetConnectionScopedTools()
    {
        _diffToolViewModel.Reset();
        _blameToolViewModel.Reset();
        _changeDetailsToolViewModel.Reset();
        _codeReviewToolViewModel.Reset();

        if (_toolCatalogService.FindById("Resolve")?.Tool is ResolveToolViewModel resolveToolViewModel)
        {
            resolveToolViewModel.ResetForConnectionChange();
        }

    }

    /// <summary>
    /// Ensures the given tool exists in the current layout and activates it with focus.
    /// Useful for reopening tools that are missing from older/specialized layouts.
    /// </summary>
    public void ShowTool(ToolViewModelBase tool)
    {
        if (tool == null)
        {
            return;
        }

        LogDockableSnapshot("Showing tool", tool);
        EnsureToolVisible(tool);
        SetActiveDockable(tool);

        if (tool.Owner is IDock ownerDock)
        {
            SetFocusedDockable(ownerDock, tool);
        }

        ActivateWindow(tool);
        LogDockableSnapshot("Shown tool", tool);
    }

    private void EnsureToolVisible(ToolViewModelBase tool)
    {
        if (tool.Owner is IDock ownerDock && ownerDock.VisibleDockables != null && ownerDock.VisibleDockables.Contains(tool))
        {
            if (IsDockInCurrentLayout(ownerDock))
            {
                _logger.Debug("Tool {ToolId} is already visible in dock {DockId}", tool.Id, ownerDock.Id);
                return;
            }

            _logger.Debug(
                "Tool {ToolId} has owner {OwnerId} but owner is not in current root layout; re-adding",
                tool.Id,
                ownerDock.Id);
        }

        IDock? targetDock = FindPreferredToolDock(tool);
        if (targetDock == null)
        {
            _logger.Warning("Unable to re-add tool {ToolId} ({ToolTitle}); no target dock available", tool.Id, tool.Title);
            return;
        }

        AddDockable(targetDock, tool);
        _logger.Debug("Re-added tool {ToolId} to dock {DockId}", tool.Id, targetDock.Id);
    }

    private IDock? FindPreferredToolDock(ToolViewModelBase tool)
    {
        List<ToolDock> toolDocks = _rootDock == null
            ? Find(d => d is ToolDock).OfType<ToolDock>().ToList()
            : Find(_rootDock, d => d is ToolDock).OfType<ToolDock>().ToList();

        DockableToolDefinition? definition = _toolCatalogService.FindById(tool.Id);
        if (toolDocks.Count == 0)
        {
            _logger.Warning("No ToolDock found in current layout while locating preferred dock for {ToolId}; creating fallback", tool.Id);
            return CreateFallbackToolDock(definition);
        }

        if (!string.IsNullOrWhiteSpace(definition?.DefaultDockId))
        {
            ToolDock? defaultDock = toolDocks.FirstOrDefault(
                dock => string.Equals(dock.Id, definition.DefaultDockId, StringComparison.Ordinal));
            if (defaultDock != null)
            {
                _logger.Debug("Selected default dock {DockId} for tool {ToolId}", defaultDock.Id, tool.Id);
                return defaultDock;
            }
        }

        ToolDock? pendingDock = _pendingViewModel == null
            ? null
            : toolDocks.FirstOrDefault(
                dock => dock.VisibleDockables != null && dock.VisibleDockables.Contains(_pendingViewModel));

        IDock selectedDock = pendingDock ?? toolDocks[0];
        _logger.Debug("Selected fallback dock {DockId} for tool {ToolId}", selectedDock.Id, tool.Id);
        return selectedDock;
    }

    private IDock? CreateFallbackToolDock(DockableToolDefinition? definition)
    {
        if (_rootDock == null)
        {
            _logger.Warning("Cannot create fallback tool dock because root dock is null");
            return null;
        }

        IDock? parentDock = Find(_rootDock, dock => dock is ProportionalDock)
            .OfType<IDock>()
            .FirstOrDefault(dock => dock.VisibleDockables != null)
            ?? _rootDock;

        parentDock.VisibleDockables ??= CreateList<IDockable>();

        var toolDock = new ToolDock
        {
            Id = definition?.DefaultDockId ?? "RestoredToolDock",
            GripMode = GripMode.Visible,
            Proportion = .50,
            CanDrag = true,
            DockGroup = "Tools",
            VisibleDockables = CreateList<IDockable>(),
            Alignment = Alignment.Top
        };

        AddDockable(parentDock, toolDock);
        parentDock.ActiveDockable = toolDock;
        _logger.Debug("Created fallback tool dock {DockId} under parent {ParentDockId}", toolDock.Id, parentDock.Id);
        return toolDock;
    }

    private bool IsDockInCurrentLayout(IDock dock)
    {
        if (_rootDock == null)
        {
            return false;
        }

        return Find(_rootDock, candidate => ReferenceEquals(candidate, dock)).Any();
    }

    private void LogDockableSnapshot(string message, IDockable? dockable)
    {
        if (!_logger.IsEnabled(Serilog.Events.LogEventLevel.Debug))
        {
            return;
        }

        if (dockable == null)
        {
            _logger.Debug("{Message}: dockable is null", message);
            return;
        }

        IDock? ownerDock = dockable.Owner as IDock;
        _logger.Debug(
            "{Message}: DockableId={DockableId}, Title={DockableTitle}, Type={DockableType}, OwnerId={OwnerId}, OwnerType={OwnerType}, OwnerVisibleCount={OwnerVisibleCount}, CanClose={CanClose}, CanFloat={CanFloat}, CanDrag={CanDrag}, DockGroup={DockGroup}",
            message,
            dockable.Id,
            dockable.Title,
            dockable.GetType().Name,
            dockable.Owner?.Id,
            dockable.Owner?.GetType().Name,
            ownerDock?.VisibleDockables?.Count,
            dockable.CanClose,
            dockable.CanFloat,
            dockable.CanDrag,
            dockable.DockGroup);
    }

    private void LogWindowSnapshot(string message, IDockWindow? window)
    {
        if (!_logger.IsEnabled(Serilog.Events.LogEventLevel.Debug))
        {
            return;
        }

        if (window == null)
        {
            _logger.Debug("{Message}: dock window is null", message);
            return;
        }

        _logger.Debug(
            "{Message}: WindowId={WindowId}, Title={WindowTitle}, LayoutId={LayoutId}, LayoutType={LayoutType}, OwnerId={OwnerId}, HostWindowType={HostWindowType}",
            message,
            window.Id,
            window.Title,
            window.Layout?.Id,
            window.Layout?.GetType().Name,
            window.Owner?.Id,
            window.Host?.GetType().Name);
    }

    private void LogDockLayoutSnapshot(string message, IRootDock? rootDock)
    {
        if (!_logger.IsEnabled(Serilog.Events.LogEventLevel.Debug))
        {
            return;
        }

        if (rootDock == null)
        {
            _logger.Debug("{Message}: root dock is null", message);
            return;
        }

        int toolDockCount = Find(rootDock, dockable => dockable is ToolDock).Count();
        int visibleDockableCount = Find(rootDock, _ => true).Count();
        _logger.Debug(
            "{Message}: RootId={RootId}, ActiveId={ActiveId}, VisibleCount={VisibleCount}, HiddenCount={HiddenCount}, WindowCount={WindowCount}, ToolDockCount={ToolDockCount}, TotalDockableCount={TotalDockableCount}",
            message,
            rootDock.Id,
            rootDock.ActiveDockable?.Id,
            rootDock.VisibleDockables?.Count,
            rootDock.HiddenDockables?.Count,
            rootDock.Windows?.Count,
            toolDockCount,
            visibleDockableCount);
    }

    /// <summary>
    /// Replaces deserialized DiffToolViewModel shells with the properly initialized instance.
    /// When layouts are restored from JSON, the deserialized ViewModels have no dependencies
    /// (logger, services, etc.) - they're just empty shells. This method finds them and
    /// replaces them with the fully functional DI-created instance.
    /// </summary>
    private void ReplaceDeserializedDiffTools(IRootDock rootDock)
    {
        var deserializedDiffs = Find(rootDock, d => d is DiffToolViewModel)
            .OfType<DiffToolViewModel>()
            .ToList();

        foreach (var deserializedDiff in deserializedDiffs)
        {
            // Skip if this is already our properly initialized instance
            if (ReferenceEquals(deserializedDiff, _diffToolViewModel))
                continue;

            if (deserializedDiff.Owner is not IDock ownerDock || ownerDock.VisibleDockables == null)
                continue;

            int index = ownerDock.VisibleDockables.IndexOf(deserializedDiff);
            if (index < 0) continue;

            bool wasActive = ReferenceEquals(ownerDock.ActiveDockable, deserializedDiff);

            // Remove the deserialized placeholder
            RemoveDockable(deserializedDiff, collapse: false);

            // Insert the properly initialized instance at the same position
            InsertDockable(ownerDock, _diffToolViewModel, index);

            if (wasActive)
            {
                ownerDock.ActiveDockable = _diffToolViewModel;
            }

            _logger.Debug("Replaced deserialized DiffToolViewModel with initialized instance");
        }

        var deserializedBlames = Find(rootDock, d => d is BlameToolViewModel)
            .OfType<BlameToolViewModel>()
            .ToList();

        foreach (BlameToolViewModel deserializedBlame in deserializedBlames)
        {
            if (ReferenceEquals(deserializedBlame, _blameToolViewModel))
            {
                continue;
            }

            if (deserializedBlame.Owner is not IDock ownerDock || ownerDock.VisibleDockables == null)
            {
                continue;
            }

            int index = ownerDock.VisibleDockables.IndexOf(deserializedBlame);
            if (index < 0)
            {
                continue;
            }

            bool wasActive = ReferenceEquals(ownerDock.ActiveDockable, deserializedBlame);
            RemoveDockable(deserializedBlame, collapse: false);
            InsertDockable(ownerDock, _blameToolViewModel, index);
            if (wasActive)
            {
                ownerDock.ActiveDockable = _blameToolViewModel;
            }

            _logger.Debug("Replaced deserialized BlameToolViewModel with initialized instance");
        }

        var deserializedChangeDetailsTools = Find(rootDock, d => d is ChangeDetailsToolViewModel)
            .OfType<ChangeDetailsToolViewModel>()
            .ToList();

        foreach (ChangeDetailsToolViewModel deserializedChangeDetailsTool in deserializedChangeDetailsTools)
        {
            if (ReferenceEquals(deserializedChangeDetailsTool, _changeDetailsToolViewModel))
            {
                continue;
            }

            if (deserializedChangeDetailsTool.Owner is not IDock ownerDock || ownerDock.VisibleDockables == null)
            {
                continue;
            }

            int index = ownerDock.VisibleDockables.IndexOf(deserializedChangeDetailsTool);
            if (index < 0)
            {
                continue;
            }

            bool wasActive = ReferenceEquals(ownerDock.ActiveDockable, deserializedChangeDetailsTool);
            RemoveDockable(deserializedChangeDetailsTool, collapse: false);
            InsertDockable(ownerDock, _changeDetailsToolViewModel, index);
            if (wasActive)
            {
                ownerDock.ActiveDockable = _changeDetailsToolViewModel;
            }

            _logger.Debug("Replaced deserialized ChangeDetailsToolViewModel with initialized instance");
        }

        var deserializedCodeReviewTools = Find(rootDock, d => d is CodeReviewToolViewModel)
            .OfType<CodeReviewToolViewModel>()
            .ToList();

        foreach (CodeReviewToolViewModel deserializedCodeReviewTool in deserializedCodeReviewTools)
        {
            if (ReferenceEquals(deserializedCodeReviewTool, _codeReviewToolViewModel))
            {
                continue;
            }

            if (deserializedCodeReviewTool.Owner is not IDock ownerDock || ownerDock.VisibleDockables == null)
            {
                continue;
            }

            int index = ownerDock.VisibleDockables.IndexOf(deserializedCodeReviewTool);
            if (index < 0)
            {
                continue;
            }

            bool wasActive = ReferenceEquals(ownerDock.ActiveDockable, deserializedCodeReviewTool);
            RemoveDockable(deserializedCodeReviewTool, collapse: false);
            InsertDockable(ownerDock, _codeReviewToolViewModel, index);
            if (wasActive)
            {
                ownerDock.ActiveDockable = _codeReviewToolViewModel;
            }

            _logger.Debug("Replaced deserialized CodeReviewToolViewModel with initialized instance");
        }
    }
}
