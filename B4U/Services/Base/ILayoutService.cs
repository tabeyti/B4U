using B4U.Models;
using B4U.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Service for managing user-defined layouts.
/// Handles creation, editing, deletion, and switching between layouts.
/// </summary>
public interface ILayoutService
{
    /// <summary>
    /// Gets all available layouts ordered by SortOrder.
    /// </summary>
    IReadOnlyList<LayoutDefinition> Layouts { get; }

    /// <summary>
    /// Gets the currently active layout.
    /// </summary>
    LayoutDefinition ActiveLayout { get; }

    /// <summary>
    /// Event raised when the active layout changes.
    /// </summary>
    event EventHandler<LayoutDefinition>? ActiveLayoutChanged;

    /// <summary>
    /// Event raised when the layouts collection changes (add/remove/edit).
    /// </summary>
    event EventHandler? LayoutsChanged;

    /// <summary>
    /// Creates a new layout with the specified properties.
    /// </summary>
    /// <param name="name">Layout name</param>
    /// <param name="description">Optional description</param>
    /// <param name="iconKey">Material Design icon key</param>
    /// <param name="iconColor">Icon color in hex format</param>
    /// <param name="isDefault">Whether this should be the default layout</param>
    /// <returns>The created layout definition</returns>
    LayoutDefinition CreateLayout(string name, string description, string iconKey, string iconColor, bool isDefault);

    /// <summary>
    /// Updates an existing layout's metadata.
    /// </summary>
    /// <param name="layoutId">ID of the layout to update</param>
    /// <param name="name">New name</param>
    /// <param name="description">New description</param>
    /// <param name="iconKey">New icon key</param>
    /// <param name="iconColor">New icon color</param>
    /// <param name="isDefault">Whether this should be the default layout</param>
    /// <returns>True if update succeeded</returns>
    bool UpdateLayout(string layoutId, string name, string description, string iconKey, string iconColor, bool isDefault);

    /// <summary>
    /// Deletes a layout and its associated dock layout file.
    /// </summary>
    /// <param name="layoutId">ID of the layout to delete</param>
    /// <returns>True if deletion succeeded</returns>
    bool DeleteLayout(string layoutId);

    /// <summary>
    /// Switches to the specified layout.
    /// </summary>
    /// <param name="layoutId">ID of the layout to switch to</param>
    /// <returns>True if switch succeeded</returns>
    Task<bool> SwitchToLayoutAsync(string layoutId);

    /// <summary>
    /// Saves the current dock state to the active layout's file.
    /// </summary>
    void SaveCurrentLayoutState();

    /// <summary>
    /// Saves the currently displayed dock state under the provided layout.
    /// </summary>
    /// <param name="def">The target layout definition to save into.</param>
    void SaveLayout(LayoutDefinition? def);

    /// <summary>
    /// Validates that a layout name is unique (excluding the specified layout ID for edits).
    /// </summary>
    /// <param name="name">Name to validate</param>
    /// <param name="excludeLayoutId">Layout ID to exclude from uniqueness check (for edits)</param>
    /// <returns>Tuple of (IsValid, ErrorMessage)</returns>
    (bool IsValid, string ErrorMessage) ValidateLayoutName(string name, string? excludeLayoutId = null);
}
