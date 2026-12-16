using System.Collections.Generic;
using B4U.Models;
using B4U.ViewModels;

namespace B4U.Services.Base;

/// <summary>
/// Provides the central shell definitions for native dockable tools.
/// </summary>
public interface IToolCatalogService
{
    /// <summary>
    /// Gets every native dockable tool definition known to the shell.
    /// </summary>
    IReadOnlyList<DockableToolDefinition> DockableTools { get; }

    /// <summary>
    /// Gets a dockable tool definition by tool identifier.
    /// </summary>
    /// <param name="toolId">The tool identifier to look up.</param>
    /// <returns>The matching definition when found; otherwise <c>null</c>.</returns>
    DockableToolDefinition? FindById(string toolId);

    /// <summary>
    /// Gets the tools that should appear in the right-hand tool launcher.
    /// </summary>
    IReadOnlyList<ToolViewModelBase> GetSidebarTools();

    /// <summary>
    /// Gets the tools that should appear in a specific dock region in the default layout.
    /// </summary>
    /// <param name="defaultDockId">The dock region identifier.</param>
    IReadOnlyList<ToolViewModelBase> GetDefaultLayoutTools(string defaultDockId);

    /// <summary>
    /// Applies the standard shell docking capabilities to every native tool.
    /// </summary>
    /// <param name="allowFloatingWindows">Whether top-level tools can float into separate windows.</param>
    void ApplyStandardDockingCapabilities(bool allowFloatingWindows);
}
