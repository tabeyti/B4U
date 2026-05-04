using System;
using System.Text.Json.Serialization;
using B4U.Common;

namespace B4U.Models;

/// <summary>
/// Represents a user-defined layout configuration that defines a specific
/// arrangement of tools in the dock system.
/// </summary>
public class LayoutDefinition
{
    /// <summary>
    /// Unique identifier for this layout.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// User-provided name for the layout.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description of the layout's purpose.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Material Design icon key (e.g., "mdi-view-dashboard").
    /// </summary>
    public string IconKey { get; set; } = AppIconKeys.EntityLayout;

    /// <summary>
    /// Icon color in hex format (e.g., "#4472C4").
    /// </summary>
    public string IconColor { get; set; } = "#4472C4";

    /// <summary>
    /// Whether this is the default layout loaded on startup.
    /// </summary>
    public bool IsDefault { get; set; } = false;

    /// <summary>
    /// File name for the dock layout JSON (stored in user data folder).
    /// </summary>
    public string DockLayoutFileName { get; set; } = string.Empty;

    /// <summary>
    /// When the layout was created.
    /// </summary>
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When the layout was last modified.
    /// </summary>
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Display order in the sidebar (lower = higher priority).
    /// </summary>
    public int SortOrder { get; set; } = 0;

    /// <summary>
    /// Creates a default layout definition with standard settings.
    /// </summary>
    public static LayoutDefinition CreateDefault()
    {
        return new LayoutDefinition
        {
            Id = "default",
            Name = "Default",
            Description = "Default tool layout",
            IconKey = AppIconKeys.EntityLayout,
            IconColor = "#4472C4",
            IsDefault = true,
            DockLayoutFileName = "layout-default.json",
            SortOrder = 0
        };
    }

    /// <summary>
    /// Generates a unique dock layout file name based on the layout ID.
    /// </summary>
    public void GenerateDockLayoutFileName()
    {
        DockLayoutFileName = $"layout-{Id}.json";
    }
}
