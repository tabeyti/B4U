using System.Collections.Generic;
using B4U.ViewModels;

namespace B4U.Services.Base;

/// <summary>
/// Provides tool palette entries and activation behavior.
/// </summary>
public interface IToolPaletteService
{
    /// <summary>
    /// Gets the tools available from the palette.
    /// </summary>
    IReadOnlyList<ToolViewModelBase> Tools { get; }

    /// <summary>
    /// Activates a tool selected from the palette.
    /// </summary>
    /// <param name="tool">The tool to activate.</param>
    void ActivateTool(ToolViewModelBase tool);
}
