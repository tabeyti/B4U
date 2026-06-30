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

        return rootDock;
    }
    
    public override IDockWindow? CreateWindowFrom(IDockable dockable)
    {
        if (!AllowFloatingWindows)
        {
            _logger.Warning("Floating dock windows are disabled; refusing to create window for {DockableId}", dockable.Id);
            return null;
        }

        return base.CreateWindowFrom(dockable);
    }

    public override void InitLayout(IDockable layout)
    {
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

        EnsureToolVisible(tool);
        SetActiveDockable(tool);

        if (tool.Owner is IDock ownerDock)
        {
            SetFocusedDockable(ownerDock, tool);
        }

        ActivateWindow(tool);
    }

    private void EnsureToolVisible(ToolViewModelBase tool)
    {
        if (tool.Owner is IDock ownerDock && ownerDock.VisibleDockables != null && ownerDock.VisibleDockables.Contains(tool))
        {
            if (IsDockInCurrentLayout(ownerDock))
            {
                return;
            }
        }

        IDock? targetDock = FindPreferredToolDock(tool);
        if (targetDock == null)
        {
            _logger.Warning("Unable to re-add tool {ToolId} ({ToolTitle}); no target dock available", tool.Id, tool.Title);
            return;
        }

        AddDockable(targetDock, tool);
    }

    private IDock? FindPreferredToolDock(ToolViewModelBase tool)
    {
        List<ToolDock> toolDocks = _rootDock == null
            ? Find(d => d is ToolDock).OfType<ToolDock>().ToList()
            : Find(_rootDock, d => d is ToolDock).OfType<ToolDock>().ToList();

        DockableToolDefinition? definition = _toolCatalogService.FindById(tool.Id);
        if (toolDocks.Count == 0)
        {
            return CreateFallbackToolDock(definition);
        }

        if (!string.IsNullOrWhiteSpace(definition?.DefaultDockId))
        {
            ToolDock? defaultDock = toolDocks.FirstOrDefault(
                dock => string.Equals(dock.Id, definition.DefaultDockId, StringComparison.Ordinal));
            if (defaultDock != null)
            {
                return defaultDock;
            }
        }

        ToolDock? pendingDock = _pendingViewModel == null
            ? null
            : toolDocks.FirstOrDefault(
                dock => dock.VisibleDockables != null && dock.VisibleDockables.Contains(_pendingViewModel));

        return pendingDock ?? toolDocks[0];
    }

    private IDock? CreateFallbackToolDock(DockableToolDefinition? definition)
    {
        if (_rootDock == null)
        {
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
