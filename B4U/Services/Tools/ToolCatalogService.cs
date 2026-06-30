using System;
using System.Collections.Generic;
using B4U.Models;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.CodeReview;
using B4U.ViewModels.Tools.MergeCopy;
using B4U.ViewModels.Tools.Pending;
using B4U.ViewModels.Tools.Streams;

namespace B4U.Services.Tools;

/// <summary>
/// Central registry for native dockable tool definitions used by the shell.
/// </summary>
public sealed class ToolCatalogService : IToolCatalogService
{
    public const string PrimaryToolDockId = "PrimaryToolDock";
    public const string SecondaryToolDockId = "SecondaryToolDock";

    private readonly IReadOnlyList<DockableToolDefinition> _dockableTools;
    private readonly Dictionary<string, DockableToolDefinition> _definitionsById;

    /// <inheritdoc />
    public IReadOnlyList<DockableToolDefinition> DockableTools => _dockableTools;

    public ToolCatalogService(
        NavToolViewModel navToolViewModel,
        BookmarkToolViewModel bookmarkToolViewModel,
        PendingViewModel pendingViewModel,
        UsersToolViewModel usersToolViewModel,
        StreamsToolViewModel streamsToolViewModel,
        LabelsToolViewModel labelsToolViewModel,
        WorkspacesToolViewModel workspacesToolViewModel,
        SearchToolViewModel searchToolViewModel,
        HistoryToolViewModel historyToolViewModel,
        ResolveToolViewModel resolveToolViewModel,
        CommandLogViewModel commandLogViewModel,
        DiffToolViewModel diffToolViewModel,
        BlameToolViewModel blameToolViewModel,
        ChangeDetailsToolViewModel changeDetailsToolViewModel,
        CodeReviewToolViewModel codeReviewToolViewModel,
        MergeCopyToolViewModel mergeCopyToolViewModel,
        RevisionGraphToolViewModel revisionGraphToolViewModel,
        TimeLapseToolViewModel timeLapseToolViewModel)
        : this(
            (ToolViewModelBase)navToolViewModel,
            (ToolViewModelBase)bookmarkToolViewModel,
            (ToolViewModelBase)pendingViewModel,
            (ToolViewModelBase)usersToolViewModel,
            (ToolViewModelBase)streamsToolViewModel,
            (ToolViewModelBase)labelsToolViewModel,
            (ToolViewModelBase)workspacesToolViewModel,
            (ToolViewModelBase)searchToolViewModel,
            (ToolViewModelBase)historyToolViewModel,
            (ToolViewModelBase)resolveToolViewModel,
            (ToolViewModelBase)commandLogViewModel,
            (ToolViewModelBase)diffToolViewModel,
            (ToolViewModelBase)blameToolViewModel,
            (ToolViewModelBase)changeDetailsToolViewModel,
            (ToolViewModelBase)codeReviewToolViewModel,
            (ToolViewModelBase)mergeCopyToolViewModel,
            (ToolViewModelBase)revisionGraphToolViewModel,
            (ToolViewModelBase)timeLapseToolViewModel)
    {
    }

    /// <summary>
    /// Creates a tool catalog from already-materialized tool instances.
    /// </summary>
    public ToolCatalogService(
        ToolViewModelBase navToolViewModel,
        ToolViewModelBase bookmarkToolViewModel,
        ToolViewModelBase pendingViewModel,
        ToolViewModelBase usersToolViewModel,
        ToolViewModelBase streamsToolViewModel,
        ToolViewModelBase labelsToolViewModel,
        ToolViewModelBase workspacesToolViewModel,
        ToolViewModelBase searchToolViewModel,
        ToolViewModelBase historyToolViewModel,
        ToolViewModelBase resolveToolViewModel,
        ToolViewModelBase commandLogViewModel,
        ToolViewModelBase diffToolViewModel,
        ToolViewModelBase blameToolViewModel,
        ToolViewModelBase changeDetailsToolViewModel,
        ToolViewModelBase codeReviewToolViewModel,
        ToolViewModelBase mergeCopyToolViewModel,
        ToolViewModelBase revisionGraphToolViewModel,
        ToolViewModelBase timeLapseToolViewModel)
    {
        diffToolViewModel.Id = "Diff";
        blameToolViewModel.Id = "Blame";
        changeDetailsToolViewModel.Id = "ChangeDetails";
        codeReviewToolViewModel.Id = "CodeReview";
        mergeCopyToolViewModel.Id = "MergeCopy";
        revisionGraphToolViewModel.Id = "RevisionGraph";
        timeLapseToolViewModel.Id = "TimeLapse";

        _dockableTools =
        [
            new DockableToolDefinition(navToolViewModel,        showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(bookmarkToolViewModel,   showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(pendingViewModel,        showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(usersToolViewModel,      showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(streamsToolViewModel,    showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(labelsToolViewModel,     showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(workspacesToolViewModel, showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(searchToolViewModel,     showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(historyToolViewModel,    showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(resolveToolViewModel,    showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(commandLogViewModel,     showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(revisionGraphToolViewModel, showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(timeLapseToolViewModel,  showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
            new DockableToolDefinition(diffToolViewModel,       showInSidebar: true, includeInDefaultLayout: true, SecondaryToolDockId),
            new DockableToolDefinition(blameToolViewModel,      showInSidebar: true, includeInDefaultLayout: true, SecondaryToolDockId),
            new DockableToolDefinition(changeDetailsToolViewModel, showInSidebar: true, includeInDefaultLayout: true, SecondaryToolDockId),
            new DockableToolDefinition(codeReviewToolViewModel, showInSidebar: true, includeInDefaultLayout: true, SecondaryToolDockId),
            new DockableToolDefinition(mergeCopyToolViewModel,   showInSidebar: true, includeInDefaultLayout: true, PrimaryToolDockId),
        ];

        _definitionsById = new Dictionary<string, DockableToolDefinition>(StringComparer.Ordinal);
        foreach (DockableToolDefinition definition in _dockableTools)
        {
            _definitionsById[definition.Tool.Id] = definition;
        }
    }

    /// <inheritdoc />
    public DockableToolDefinition? FindById(string toolId)
    {
        if (string.IsNullOrWhiteSpace(toolId))
        {
            return null;
        }

        return _definitionsById.GetValueOrDefault(toolId);
    }

    /// <inheritdoc />
    public IReadOnlyList<ToolViewModelBase> GetSidebarTools()
    {
        List<ToolViewModelBase> tools = [];
        foreach (DockableToolDefinition definition in _dockableTools)
        {
            if (definition.ShowInSidebar)
            {
                tools.Add(definition.Tool);
            }
        }

        return tools;
    }

    /// <inheritdoc />
    public IReadOnlyList<ToolViewModelBase> GetDefaultLayoutTools(string defaultDockId)
    {
        List<ToolViewModelBase> tools = [];
        foreach (DockableToolDefinition definition in _dockableTools)
        {
            if (definition.IncludeInDefaultLayout
                && string.Equals(definition.DefaultDockId, defaultDockId, StringComparison.Ordinal))
            {
                tools.Add(definition.Tool);
            }
        }

        return tools;
    }

    /// <inheritdoc />
    public void ApplyStandardDockingCapabilities(bool allowFloatingWindows)
    {
        foreach (DockableToolDefinition definition in _dockableTools)
        {
            definition.Tool.CanPin = true;
            definition.Tool.CanFloat = allowFloatingWindows;
        }
    }
}
