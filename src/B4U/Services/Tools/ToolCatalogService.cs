using System;
using System.Collections.Generic;
using B4U.Models;
using B4U.Services.Base;
using B4U.ViewModels;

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

    /// <summary>
    /// Creates a tool catalog from lazy tool definitions.
    /// </summary>
    public ToolCatalogService(IReadOnlyList<DockableToolDefinition> dockableTools)
    {
        _dockableTools = dockableTools ?? throw new ArgumentNullException(nameof(dockableTools));
        _definitionsById = new Dictionary<string, DockableToolDefinition>(StringComparer.Ordinal);
        foreach (DockableToolDefinition definition in _dockableTools)
        {
            _definitionsById[definition.ToolId] = definition;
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
