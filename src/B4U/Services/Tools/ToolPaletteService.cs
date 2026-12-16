using System.Collections.Generic;
using B4U.Services.Base;
using B4U.ViewModels;

namespace B4U.Services.Tools;

/// <summary>
/// Default implementation of tool palette tool discovery and activation.
/// </summary>
public sealed class ToolPaletteService : IToolPaletteService
{
    private readonly DockFactory _dockFactory;
    private readonly List<ToolViewModelBase> _tools = [];

    /// <summary>
    /// Creates a new tool palette service.
    /// </summary>
    public ToolPaletteService(IToolCatalogService toolCatalogService, DockFactory dockFactory)
    {
        _dockFactory = dockFactory;
        foreach (B4U.Models.DockableToolDefinition definition in toolCatalogService.DockableTools)
        {
            _tools.Add(definition.Tool);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<ToolViewModelBase> Tools => _tools;

    /// <inheritdoc />
    public void ActivateTool(ToolViewModelBase tool)
    {
        _dockFactory.ShowTool(tool);
    }
}
