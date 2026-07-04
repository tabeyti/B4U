using B4U.ViewModels;
using System;

namespace B4U.Models;

/// <summary>
/// Defines how a native dockable tool participates in the shell.
/// </summary>
public sealed class DockableToolDefinition
{
    /// <summary>
    /// Creates a new dockable tool definition.
    /// </summary>
    /// <param name="tool">The singleton tool ViewModel instance.</param>
    /// <param name="showInSidebar">Whether the tool should appear in the right-hand tool launcher.</param>
    /// <param name="includeInDefaultLayout">Whether the tool should be included in the default dock layout.</param>
    /// <param name="defaultDockId">The dock region this tool belongs to in the default layout.</param>
    public DockableToolDefinition(
        ToolViewModelBase tool,
        bool showInSidebar,
        bool includeInDefaultLayout,
        string defaultDockId)
        : this(tool.Id, () => tool, showInSidebar, includeInDefaultLayout, defaultDockId)
    {
    }

    /// <summary>
    /// Creates a new dockable tool definition whose tool instance is resolved on first use.
    /// </summary>
    /// <param name="toolId">The stable tool identifier.</param>
    /// <param name="toolFactory">Factory for the singleton tool ViewModel instance.</param>
    /// <param name="showInSidebar">Whether the tool should appear in the right-hand tool launcher.</param>
    /// <param name="includeInDefaultLayout">Whether the tool should be included in the default dock layout.</param>
    /// <param name="defaultDockId">The dock region this tool belongs to in the default layout.</param>
    public DockableToolDefinition(
        string toolId,
        Func<ToolViewModelBase> toolFactory,
        bool showInSidebar,
        bool includeInDefaultLayout,
        string defaultDockId)
    {
        ToolId = string.IsNullOrWhiteSpace(toolId) ? throw new ArgumentException("Tool id is required.", nameof(toolId)) : toolId;
        _tool = new Lazy<ToolViewModelBase>(toolFactory ?? throw new ArgumentNullException(nameof(toolFactory)));
        ShowInSidebar = showInSidebar;
        IncludeInDefaultLayout = includeInDefaultLayout;
        DefaultDockId = defaultDockId;
    }

    private readonly Lazy<ToolViewModelBase> _tool;

    /// <summary>
    /// The stable tool identifier.
    /// </summary>
    public string ToolId { get; }

    /// <summary>
    /// The singleton tool ViewModel instance.
    /// </summary>
    public ToolViewModelBase Tool => _tool.Value;

    /// <summary>
    /// Whether the tool should appear in the right-hand tool launcher.
    /// </summary>
    public bool ShowInSidebar { get; }

    /// <summary>
    /// Whether the tool should be part of the default dock layout.
    /// </summary>
    public bool IncludeInDefaultLayout { get; }

    /// <summary>
    /// The default dock region identifier used by the shell layout.
    /// </summary>
    public string DefaultDockId { get; }
}
